using System.Buffers.Binary;
using System.IO.Pipes;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace S40;

// Roda num processo à parte, como administrador: ouve o tráfego Bluetooth do Windows (ETW) e manda uma linha por segundo ao app.
// Só olha o áudio que sai do PC. Comandos e eventos do rádio, que podem levar chaves, são descartados.
public static unsafe class CodecMeter
{
    const string Session = "HaylouS40.Codec";
    const int HciPacket = 402, AclOut = 4;
    static readonly Guid BthPort = new("8a1f9517-3a8c-4a9e-a018-4f17a200f277");
    // O Windows entrega os pacotes em blocos, 1 a 2 s depois: um limite menor acusaria silêncio com som tocando.
    static readonly TimeSpan Window = TimeSpan.FromSeconds(3), Silence = TimeSpan.FromSeconds(4);

    sealed class Stream
    {
        public AudioFormat? Format;
        public readonly Queue<(long Time, int Bits)> Packets = [];
        public long Last;
        public long Bits;

        // O primeiro pacote só marca o começo do intervalo.
        public int Rate()
        {
            if (Packets.Count < 2) return 0;
            var first = Packets.Peek();
            var seconds = (Last - first.Time) / (double)TimeSpan.TicksPerSecond;
            return seconds < 0.5 ? 0 : (int)((Bits - first.Bits) / seconds);
        }
    }

    static readonly Dictionary<int, Stream> Streams = [];

    public static int Run(string pipeName)
    {
        if (!Guid.TryParseExact(pipeName, "N", out _)) return 2;
        using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.Out);
        try
        {
            pipe.Connect(5000);
            using var writer = new StreamWriter(pipe) { AutoFlush = true };
            var error = Start();
            if (error != 0)
            {
                writer.WriteLine($"erro\t{error}");
                return 1;
            }
            try
            {
                var trace = new Thread(Listen) { IsBackground = true };
                trace.Start();
                while (trace.IsAlive)
                {
                    Thread.Sleep(1000);
                    writer.WriteLine(Report());
                }
            }
            finally { StopSession(); }
        }
        // O app fechou ou parou a medição: a escrita falha e o medidor termina.
        catch (Exception e) when (e is IOException or TimeoutException) { }
        return 0;
    }

    static string Report()
    {
        lock (Streams)
        {
            var oldest = DateTime.UtcNow.ToFileTimeUtc() - Silence.Ticks;
            foreach (var key in Streams.Where(s => s.Value.Last < oldest).Select(s => s.Key).ToList()) Streams.Remove(key);
            var best = Streams.Values.Where(s => s.Format is not null).MaxBy(s => s.Rate());
            if (best?.Format is { } f) return $"som\t{f.Codec}\t{f.Hz}\t{f.Channels}\t{best.Rate()}";
            // aptX comum, por exemplo, não traz nada que o identifique.
            var unknown = Streams.Values.Select(s => s.Rate()).DefaultIfEmpty().Max();
            return unknown > 100_000 ? $"som\t\t0\t0\t{unknown}" : "silencio";
        }
    }

    [UnmanagedCallersOnly]
    static void OnEvent(byte* record)
    {
        if (*(ushort*)(record + 40) != HciPacket || *(Guid*)(record + 24) != BthPort) return;
        var data = new ReadOnlySpan<byte>(*(byte**)(record + 96), *(ushort*)(record + 86));
        // Créditos (3 bytes), tipo (1), tamanho (4) e o pacote HCI.
        if (data.Length > 16 && data[3] == AclOut) Packet(*(long*)(record + 16), data[8..]);
    }

    static void Packet(long time, ReadOnlySpan<byte> acl)
    {
        var handle = BinaryPrimitives.ReadUInt16LittleEndian(acl);
        // Continuação de um pacote já contado: o tamanho total vem no primeiro pedaço.
        if ((handle >> 12 & 3) == 1) return;
        var length = BinaryPrimitives.ReadUInt16LittleEndian(acl[4..]);
        var channel = BinaryPrimitives.ReadUInt16LittleEndian(acl[6..]);
        if (channel < 0x40) return;
        var packet = acl[8..];
        var format = CodecParser.Parse(packet);
        lock (Streams)
        {
            var key = (handle & 0xFFF) << 16 | channel;
            if (!Streams.TryGetValue(key, out var s) || (format is not null && s.Format != format)) Streams[key] = s = new Stream { Format = format };
            var bits = (length - (CodecParser.IsRtp(packet) ? 12 : 0)) * 8;
            s.Packets.Enqueue((time, bits));
            s.Bits += bits;
            s.Last = time;
            while (time - s.Packets.Peek().Time > Window.Ticks) s.Bits -= s.Packets.Dequeue().Bits;
        }
    }

    const int PropertiesSize = 120;

    // EVENT_TRACE_PROPERTIES de 64 bits, seguido do espaço para o nome da sessão.
    static byte[] Properties()
    {
        var p = new byte[PropertiesSize + 256];
        void Put(int at, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(p.AsSpan(at), v);
        Put(0, (uint)p.Length);
        Put(40, 1);        // relógio: QPC
        Put(44, 0x20000);  // WNODE_FLAG_TRACED_GUID
        Put(48, 64);       // KB por buffer
        Put(64, 0x100);    // EVENT_TRACE_REAL_TIME_MODE
        Put(68, 1);        // entrega a cada segundo
        Put(116, PropertiesSize);
        return p;
    }

    static uint Start()
    {
        // Uma sessão sobrevive ao processo que a criou, se ele for morto.
        StopSession();
        ulong session;
        fixed (byte* p = Properties())
        {
            var error = StartTraceW(out session, Session, p);
            if (error != 0) return error;
        }
        var enabled = EnableTraceEx2(session, BthPort, 1, 4, 0, 0, 0, null);
        if (enabled != 0) StopSession();
        return enabled;
    }

    static void StopSession()
    {
        fixed (byte* p = Properties()) ControlTraceW(0, Session, p, 1);
    }

    static void Listen()
    {
        fixed (char* name = Session)
        {
            // EVENT_TRACE_LOGFILEW de 64 bits.
            var log = stackalloc byte[448];
            Unsafe.InitBlock(log, 0, 448);
            *(char**)(log + 8) = name;
            *(uint*)(log + 28) = 0x10000100; // tempo real, com EVENT_RECORD
            *(delegate* unmanaged<byte*, void>*)(log + 424) = &OnEvent;
            var trace = OpenTraceW(log);
            if (trace == ulong.MaxValue) return;
            ProcessTrace(&trace, 1, null, null);
            CloseTrace(trace);
        }
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint StartTraceW(out ulong session, string name, byte* properties);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint ControlTraceW(ulong session, string name, byte* properties, uint control);
    [DllImport("advapi32.dll")] static extern uint EnableTraceEx2(ulong session, in Guid provider, uint control, byte level, ulong any, ulong all, uint timeout, void* parameters);
    [DllImport("advapi32.dll")] static extern ulong OpenTraceW(byte* log);
    [DllImport("advapi32.dll")] static extern uint ProcessTrace(ulong* traces, uint count, void* start, void* end);
    [DllImport("advapi32.dll")] static extern uint CloseTrace(ulong trace);
}
