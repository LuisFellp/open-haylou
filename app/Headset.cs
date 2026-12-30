using System.Net;
using System.Net.Sockets;
using System.Text;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Rfcomm;
using Windows.Devices.Enumeration;

namespace S40;

public enum LinkState { Searching, NotFound, Busy, Connected, Updating }

// Tipos lidos pelo comando 09.
public enum Status : byte { Noise = 0x09, Gaming = 0x0B, Ldac = 0x10, Multipoint = 0x11, Spatial = 0x12, Scene = 0x13, Wind = 0x14 }

// Opções gravadas pelo comando 08.
public enum Option : byte { Noise = 0x04, Gaming = 0x05, Ldac = 0x08, Multipoint = 0x09, Spatial = 0x0A, Scene = 0x0B, Wind = 0x0C }

public sealed class Headset
{
    static readonly Guid Service = new("0000fd3d-0000-1000-8000-00805f9b34fb");

    readonly Dictionary<Status, byte> _status = [];
    readonly Dictionary<byte, TaskCompletionSource<byte[]?>> _pending = [];
    readonly SemaphoreSlim _sendGate = new(1, 1);
    readonly CancellationTokenSource _stop = new();
    readonly SemaphoreSlim _wake = new(0, 1);
    Socket? _socket;
    byte _seq;
    volatile bool _paused;
    long _since = System.Diagnostics.Stopwatch.GetTimestamp();

    public LinkState State { get; private set; } = LinkState.Searching;
    public string Name { get; private set; } = "";
    public int Battery { get; private set; } = -1;
    public int AncLevel { get; private set; }
    public ulong Address { get; private set; }
    public Version? Version { get; private set; }

    // Predefinição numérica do headset, ou null quando ele está usando uma curva enviada.
    public byte? EqPreset { get; private set; }

    public event Action? Changed;

    public byte? Get(Status s) { lock (_status) return _status.TryGetValue(s, out var v) ? v : null; }

    public void Start() => _ = Task.Run(RunAsync);

    public void Stop()
    {
        _stop.Cancel();
        _socket?.Dispose();
    }

    public void RetryNow() { if (_wake.CurrentCount == 0) _wake.Release(); }

    // Solta o canal para a atualização de firmware falar sozinha com o headset.
    public async Task PauseAsync()
    {
        _paused = true;
        Version = null;
        _socket?.Dispose();
        RetryNow();
        for (var i = 0; i < 50 && State != LinkState.Updating; i++) await Task.Delay(100);
        if (State != LinkState.Updating) throw new IOException("a conexão não foi liberada");
    }

    public void Resume()
    {
        _paused = false;
        RetryNow();
    }

    async Task RunAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                if (_paused)
                {
                    SetState(LinkState.Updating);
                    await _wake.WaitAsync(_stop.Token);
                    continue;
                }
                var address = await FindAsync();
                if (address is null) SetState(LinkState.NotFound);
                else await SessionAsync(address.Value);
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.AddressAlreadyInUse) { SetState(LinkState.Busy); }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested) { return; }
            catch (Exception e)
            {
                Log.Write($"conexão: {e.GetType().Name} {(e as SocketException)?.SocketErrorCode.ToString() ?? $"0x{e.HResult:X8}"} {e.Message}".TrimEnd());
                SetState(LinkState.NotFound);
            }
            try { await _wake.WaitAsync(TimeSpan.FromSeconds(4), _stop.Token); } catch (OperationCanceledException) { return; }
        }
    }

    // Só considera aparelhos já conectados ao Windows: tentar um desligado roubaria o headset do celular.
    static async Task<ulong?> FindAsync()
    {
        foreach (var info in await DeviceInformation.FindAllAsync(BluetoothDevice.GetDeviceSelectorFromPairingState(true)))
        {
            using var device = await BluetoothDevice.FromIdAsync(info.Id);
            if (device is null || device.ConnectionStatus != BluetoothConnectionStatus.Connected) continue;
            var found = await device.GetRfcommServicesForIdAsync(RfcommServiceId.FromUuid(Service), BluetoothCacheMode.Cached);
            var has = found.Services.Count > 0;
            foreach (var s in found.Services) s.Dispose();
            if (has) return device.BluetoothAddress;
        }
        return null;
    }

    async Task SessionAsync(ulong address)
    {
        using var socket = new Socket((AddressFamily)32, SocketType.Stream, (ProtocolType)3) { SendTimeout = 2000 };
        socket.Connect(new BluetoothEndPoint(address, Service));
        _socket = socket;
        Address = address;
        var reader = Task.Factory.StartNew(() => ReadLoop(socket), TaskCreationOptions.LongRunning);
        try
        {
            await RefreshAsync();
            SetState(LinkState.Connected);
            while (!reader.IsCompleted)
            {
                var tick = Task.Delay(TimeSpan.FromSeconds(60), _stop.Token);
                if (await Task.WhenAny(reader, tick) == reader) break;
                _stop.Token.ThrowIfCancellationRequested();
                await RefreshAsync();
                Changed?.Invoke();
            }
        }
        finally
        {
            _socket = null;
            socket.Dispose();
            lock (_pending) { foreach (var p in _pending.Values) p.TrySetResult(null); _pending.Clear(); }
        }
        SetState(LinkState.Searching);
    }

    async Task RefreshAsync()
    {
        var info = await RequestAsync(0x02, [0, 0, 0, 0x05]) ?? throw new IOException("o headset não respondeu");
        for (var i = 0; i + 1 < info.Length && info[i] > 0; i += info[i] + 1)
        {
            var value = info.AsSpan(i + 2, Math.Min(info[i] - 1, info.Length - i - 2));
            if (info[i + 1] == 0x00) Name = Encoding.UTF8.GetString(value).TrimEnd('\0');
            if (info[i + 1] == 0x02 && value.Length > 0) Battery = value[0];
        }
        if (Version is null) await ReadVersionAsync();
        foreach (var s in Enum.GetValues<Status>()) await ReadStatusAsync(s);
        await ReadAncLevelAsync();
        await ReadEqAsync();
    }

    // Um byte de hardware e dois de firmware, cada meio byte é um número: 10 30 = 1.0.3.0.
    async Task ReadVersionAsync()
    {
        if (await RequestAsync(0x02, [0, 0, 0, 0x02]) is not [>= 3, 0x01, .. var v]) return;
        Log.Write("versão do headset: " + Convert.ToHexString(v));
        if (v is [_, var a, var b, ..]) Version = new(a >> 4, a & 15, b >> 4, b & 15);
    }

    async Task ReadStatusAsync(Status s)
    {
        if (await ReadRawStatusAsync((byte)s) is { } value) lock (_status) _status[s] = value;
    }

    public async Task<byte?> ReadRawStatusAsync(byte type)
    {
        var mask = 1u << type;
        var r = await RequestAsync(0x09, [(byte)(mask >> 24), (byte)(mask >> 16), (byte)(mask >> 8), (byte)mask]);
        return r is [>= 2, var got, var value, ..] && got == type ? value : null;
    }

    public async Task<byte[]?> ReadConfigAsync(byte id) => await RequestAsync(0xF3, [0, id]) is [_, _, var got, .. var data] && got == id ? data : null;

    public async Task<bool> WriteOptionAsync(byte id, byte value) => await RequestAsync(0x08, [2, id, value]) is not null;

    public async Task<bool> WriteConfigAsync(byte id, params byte[] data) => await RequestAsync(0xF2, [(byte)(data.Length + 2), 0, id, .. data]) is not null;

    public async Task ReloadAsync()
    {
        try { await RefreshAsync(); } catch (IOException) { }
    }

    async Task ReadAncLevelAsync()
    {
        if (await RequestAsync(0xF3, [0, 0x0B]) is [_, _, 0x0B, _, var v, ..]) AncLevel = 3 - v;
    }

    async Task ReadEqAsync()
    {
        if (await RequestAsync(0xF3, [0, 0x07]) is [_, _, 0x07, var v, ..]) EqPreset = v == 0xF0 ? null : v;
    }

    public async Task<bool> SetAsync(Option option, Status readBack, byte value)
    {
        var ok = await RequestAsync(0x08, [2, (byte)option, value]) is not null;
        if (ok) await ReadStatusAsync(readBack);
        Changed?.Invoke();
        return ok;
    }

    // Com o LDAC ligado, o primeiro pedido só desliga o LDAC e reinicia a conexão. O áudio espacial precisa ser pedido de novo.
    public async Task<bool> SetSpatialAsync(byte value)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var sent = await SetAsync(Option.Spatial, Status.Spatial, value);
            if (Get(Status.Ldac) != 1 || value == 2) return sent;
            await Task.Delay(1200);
            for (var i = 0; i < 20 && await ReadRawStatusAsync((byte)Status.Ldac) is null; i++)
            {
                RetryNow();
                await Task.Delay(500);
            }
            await ReloadAsync();
            Changed?.Invoke();
            if (Get(Status.Spatial) == value) return true;
        }
        return false;
    }

    // A tela mostra 1 a 3; o headset guarda ao contrário, 2 a 0.
    public async Task<bool> SetAncLevelAsync(int level)
    {
        var ok = await RequestAsync(0xF2, [4, 0, 0x0B, 1, (byte)(3 - level)]) is not null;
        if (ok) await ReadAncLevelAsync();
        Changed?.Invoke();
        return ok;
    }

    public async Task<bool> SetEqPresetAsync(byte preset)
    {
        var ok = await RequestAsync(0xF2, [3, 0, 0x07, preset]) is not null;
        if (ok) await ReadEqAsync();
        Changed?.Invoke();
        return ok;
    }

    public async Task<bool> SendCurveAsync(string text)
    {
        var body = Encoding.ASCII.GetBytes(text);
        var ok = await RequestAsync(0x12, [(byte)(body.Length >> 8), (byte)body.Length, 1, .. body]) is not null;
        if (ok) await ReadEqAsync();
        Changed?.Invoke();
        return ok;
    }

    public async Task<bool> FindAsync(bool play) => await RequestAsync(0xF2, [4, 0, 0x09, (byte)(play ? 1 : 0), 3]) is not null;

    public async Task<bool> RenameAsync(string name)
    {
        var body = Encoding.UTF8.GetBytes(name);
        return await RequestAsync(0xF2, [(byte)(body.Length + 2), 0, 0x08, .. body]) is not null;
    }

    // Devolve os dados da resposta, ou null se falhou ou o headset recusou.
    async Task<byte[]?> RequestAsync(byte command, byte[] data)
    {
        await _sendGate.WaitAsync();
        byte seq = 0;
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var result = "sem resposta";
        try
        {
            if (_socket is not { } socket) return null;
            seq = _seq++;
            var reply = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_pending) _pending[seq] = reply;
            socket.Send(Frame(0xC0, command, [seq, .. data]));
            var answer = await reply.Task.WaitAsync(TimeSpan.FromSeconds(2));
            result = answer is null ? "recusado" : "ok";
            return answer;
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException or TimeoutException)
        {
            result = e is TimeoutException ? "sem resposta em 2 s" : e.Message;
            return null;
        }
        finally
        {
            lock (_pending) _pending.Remove(seq);
            _sendGate.Release();
            // Leituras que deram certo são rotina. O que muda o headset, falha ou demora fica anotado.
            var ms = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            if (result != "ok" || ms > 500 || command is 0x08 or 0xF2 or 0x12) Log.Write($"comando {Describe(command, data)}: {result}, {ms:0} ms");
        }
    }

    // O comando de renomear leva o nome do headset, e o de curva é longo: deles vai só o começo.
    static string Describe(byte command, byte[] data) => command switch
    {
        0x12 => $"12 curva, {data.Length} bytes",
        0xF2 when data is [_, _, 0x08, ..] => "F2 renomear",
        _ => $"{command:X2} {Convert.ToHexString(data)}",
    };

    static byte[] Frame(byte kind, byte command, byte[] body) =>
        [0xAA, 0xBB, 0xCC, kind, command, (byte)(body.Length >> 8), (byte)body.Length, .. body, 0xDD, 0xEE, 0xFF];

    void ReadLoop(Socket socket)
    {
        var buffer = new List<byte>();
        var chunk = new byte[2048];
        try
        {
            while (true)
            {
                var n = socket.Receive(chunk);
                if (n == 0) return;
                buffer.AddRange(chunk.AsSpan(0, n));
                while (TakeFrame(buffer) is { } frame) Handle(socket, frame);
            }
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException) { Log.Write("leitura: " + e.Message); }
    }

    static byte[]? TakeFrame(List<byte> b)
    {
        while (b.Count >= 10)
        {
            if (b[0] != 0xAA || b[1] != 0xBB || b[2] != 0xCC) { b.RemoveAt(0); continue; }
            var total = (b[5] << 8 | b[6]) + 10;
            if (total > 4096) { b.RemoveAt(0); continue; }
            if (b.Count < total) return null;
            if (b[total - 3] != 0xDD || b[total - 2] != 0xEE || b[total - 1] != 0xFF) { b.RemoveAt(0); continue; }
            var frame = b.GetRange(3, total - 6).ToArray();
            b.RemoveRange(0, total);
            return frame;
        }
        return null;
    }

    void Handle(Socket socket, byte[] f)
    {
        var fromHeadset = (f[0] & 0x80) != 0;
        if (!fromHeadset)
        {
            if (f.Length < 6) return;
            lock (_pending)
                if (_pending.TryGetValue(f[5], out var p)) p.TrySetResult(f[4] == 0 ? f[6..] : null);
            return;
        }
        if (f.Length < 5) return;
        Log.Write("aviso do headset: " + Convert.ToHexString(f));
        if ((f[0] & 0x40) != 0) socket.Send(Frame(0x00, f[1], [0, f[4]]));
        _ = Task.Run(async () =>
        {
            try { await RefreshAsync(); Changed?.Invoke(); } catch (IOException) { }
        });
    }

    void SetState(LinkState s)
    {
        if (State == s) return;
        var seconds = System.Diagnostics.Stopwatch.GetElapsedTime(_since).TotalSeconds;
        Log.Write($"estado: {State} -> {s}, depois de {seconds:0.0} s");
        _since = System.Diagnostics.Stopwatch.GetTimestamp();
        State = s;
        Changed?.Invoke();
    }

    sealed class BluetoothEndPoint(ulong address, Guid service) : EndPoint
    {
        public override AddressFamily AddressFamily => (AddressFamily)32;
        public override SocketAddress Serialize()
        {
            var raw = new byte[30];
            raw[0] = 32;
            BitConverter.GetBytes(address).CopyTo(raw, 2);
            service.ToByteArray().CopyTo(raw, 10);
            var s = new SocketAddress(AddressFamily, 30);
            for (var i = 0; i < 30; i++) s[i] = raw[i];
            return s;
        }
        public override EndPoint Create(SocketAddress socketAddress) => this;
    }
}