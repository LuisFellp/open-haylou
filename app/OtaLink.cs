using System.Buffers.Binary;

namespace S40;

// Autenticação pedida pelo chip JieLi antes de aceitar comandos: E1 do Bluetooth (SAFER+), com chave e endereço fixos.
static class OtaAuth
{
    static readonly byte[] Key = Convert.FromHexString("06775F87918DD423005DF1D8CF0C142B"), Address = Convert.FromHexString("112233332211");
    static readonly byte[] Exp = new byte[256], Log = new byte[256];
    static readonly int[] Shuffle = [8, 11, 12, 15, 2, 1, 6, 5, 10, 9, 14, 13, 0, 7, 4, 3];
    static readonly byte[] KeyOffset = [233, 229, 223, 193, 179, 167, 149, 131, 233, 229, 223, 193, 179, 167, 149, 131];

    static OtaAuth()
    {
        for (int i = 0, x = 1; i < 256; i++, x = x * 45 % 257)
        {
            Exp[i] = (byte)x;
            Log[(byte)x] = (byte)i;
        }
    }

    public static byte[] Answer(ReadOnlySpan<byte> random)
    {
        var mixed = Cipher(random.ToArray(), Key, false);
        for (var i = 0; i < 16; i++) mixed[i] = (byte)((mixed[i] ^ random[i]) + Address[i % 6]);
        var key = new byte[16];
        for (var i = 0; i < 16; i++) key[i] = (byte)((i % 2 == 0) == (i < 8) ? Key[i] + KeyOffset[i] : Key[i] ^ KeyOffset[i]);
        return Cipher(mixed, key, true);
    }

    static bool XorAt(int i) => i % 4 is 0 or 3;

    static byte[] Cipher(byte[] input, byte[] key, bool feedInput)
    {
        var keys = Expand(key);
        var x = (byte[])input.Clone();
        for (var round = 0; round < 8; round++)
        {
            if (feedInput && round == 2) Mix(x, input, true);
            Mix(x, keys[2 * round], true);
            for (var i = 0; i < 16; i++) x[i] = XorAt(i) ? Exp[x[i]] : Log[x[i]];
            Mix(x, keys[2 * round + 1], false);
            for (var layer = 0; layer < 4; layer++)
            {
                if (layer > 0) x = [.. Shuffle.Select(from => x[from])];
                for (var i = 0; i < 16; i += 2) (x[i], x[i + 1]) = ((byte)(2 * x[i] + x[i + 1]), (byte)(x[i] + x[i + 1]));
            }
        }
        Mix(x, keys[16], true);
        return x;
    }

    static void Mix(byte[] x, byte[] key, bool xorOuter)
    {
        for (var i = 0; i < 16; i++) x[i] = (byte)(XorAt(i) == xorOuter ? x[i] ^ key[i] : x[i] + key[i]);
    }

    static byte[][] Expand(byte[] key)
    {
        byte[] register = [.. key, key.Aggregate((a, b) => (byte)(a ^ b))];
        var keys = new byte[17][];
        keys[0] = key;
        for (var r = 1; r < 17; r++)
        {
            for (var i = 0; i < 17; i++) register[i] = (byte)(register[i] << 3 | register[i] >> 5);
            keys[r] = new byte[16];
            for (var i = 0; i < 16; i++) keys[r][i] = (byte)(register[(r + i) % 17] + Exp[Exp[(17 * (r + 1) + i + 1) % 256]]);
        }
        return keys;
    }
}

record OtaPacket(bool Request, bool WantsReply, byte Command, byte Status, byte Sequence, byte[] Data);

// O que o headset conta sobre a própria atualização. Backup duplo: ele grava na cópia parada e só troca depois de conferir.
record OtaInfo(int Battery, int MinBattery, string Version, bool DoubleBackup, bool Mandatory);

class OtaException(string message, int code = 0) : Exception(message)
{
    public int Code { get; } = code;
}

// Conversa com o chip JieLi pela porta serial do Bluetooth. Quadro: FE DC BA, tipo, comando, tamanho (2), [situação], número, dados, EF.
sealed class OtaLink(Stream input, Stream output)
{
    static readonly byte[] Start = [0xFE, 0xDC, 0xBA];
    readonly List<byte> _buffer = [];
    readonly Queue<OtaPacket> _waiting = new();
    readonly byte[] _chunk = new byte[4096];
    byte _sequence;
    Task<int>? _reading;

    public TimeSpan ReplyTime { get; init; } = TimeSpan.FromSeconds(3);

    public async Task AuthenticateAsync(CancellationToken cancel)
    {
        var random = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
        await WriteAsync(Convert.FromHexString("FEDCBAC00600020001EF"), cancel);
        await Task.Delay(50, cancel);
        await WriteAsync([0, .. random], cancel);
        for (var proved = false; ;)
        {
            var frame = await AuthFrameAsync(cancel);
            if (!proved)
            {
                if (frame[0] != 1) continue;
                if (!frame.AsSpan(1).SequenceEqual(OtaAuth.Answer(random))) throw new OtaException("autenticação: resposta do headset não confere");
                proved = true;
                await WriteAsync([2, .. "pass"u8], cancel);
            }
            else if (frame[0] == 0) await WriteAsync([1, .. OtaAuth.Answer(frame.AsSpan(1))], cancel);
            else if (frame[0] == 2)
            {
                await Task.Delay(500, cancel); // O chip ignora comandos logo depois de liberar a conversa.
                return;
            }
        }
    }

    // Os quadros da autenticação não têm cabeçalho: o primeiro byte diz o tamanho.
    async Task<byte[]> AuthFrameAsync(CancellationToken cancel)
    {
        while (true)
        {
            if (TakePacket() is { } packet) _waiting.Enqueue(packet);
            else if (_buffer.Count > 0 && _buffer[0] != Start[0])
            {
                var size = _buffer[0] switch { 0 or 1 => 17, 2 => 5, _ => 0 };
                if (size == 0) { _buffer.RemoveAt(0); continue; }
                if (_buffer.Count >= size)
                {
                    byte[] frame = [.. _buffer.Take(size)];
                    _buffer.RemoveRange(0, size);
                    return frame;
                }
                await FillAsync(cancel);
            }
            else await FillAsync(cancel);
        }
    }

    public async Task<OtaPacket> ReadAsync(CancellationToken cancel)
    {
        if (_waiting.TryDequeue(out var waiting)) return waiting;
        while (true)
        {
            if (TakePacket() is { } packet) return packet;
            if (_buffer.Count > 0 && _buffer[0] != Start[0]) _buffer.RemoveAt(0);
            else await FillAsync(cancel);
        }
    }

    // O headset às vezes ignora um pedido, principalmente o primeiro: sem resposta, o mesmo quadro vai de novo, como no app original.
    public async Task<byte[]> AskAsync(byte command, byte[] data, CancellationToken cancel)
    {
        var sequence = ++_sequence;
        var frame = Pack(true, true, command, 0, sequence, data);
        List<OtaPacket> later = [];
        try
        {
            for (var attempt = 0; attempt < 4; attempt++)
            {
                await WriteAsync(frame, cancel);
                using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                wait.CancelAfter(ReplyTime);
                try
                {
                    while (true)
                    {
                        var packet = await ReadAsync(wait.Token);
                        if (packet.Request || packet.Command != command || packet.Sequence != sequence) later.Add(packet);
                        else if (packet.Status != 0) throw new OtaException($"comando {command:X2} recusado", packet.Status);
                        else return packet.Data;
                    }
                }
                catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { }
            }
            throw new TimeoutException($"comando {command:X2} sem resposta");
        }
        finally { foreach (var packet in later) _waiting.Enqueue(packet); }
    }

    public Task ReplyAsync(OtaPacket request, byte status, byte[] data, CancellationToken cancel) =>
        WriteAsync(Pack(false, false, request.Command, status, request.Sequence, data), cancel);

    public async Task<OtaInfo> InfoAsync(CancellationToken cancel)
    {
        var data = await AskAsync(0x03, [0xFF, 0xFF, 0xFF, 0xFF, 0], cancel);
        int battery = 0, minimum = 30;
        var (version, twice, mandatory) = ("", false, false);
        for (var at = 0; at + 1 < data.Length && data[at] > 0; at += data[at] + 1)
        {
            if (at + 1 + data[at] > data.Length) break;
            var value = data.AsSpan(at + 2, data[at] - 1);
            switch (data[at + 1])
            {
                case 1 when value.Length > 0: battery = value[0]; if (value.Length > 4) minimum = value[4]; break;
                case 5 when value.Length >= 2: version = $"{value[0] >> 4}.{value[0] & 15}.{value[1] >> 4}.{value[1] & 15}"; break;
                case 8 when value.Length > 0: twice = value[0] == 1; break;
                case 9 when value.Length > 0: mandatory = value[0] == 1; break;
            }
        }
        return new(battery, minimum, version, twice, mandatory);
    }

    public static byte[] Pack(bool request, bool wantsReply, byte command, byte status, byte sequence, byte[] data)
    {
        byte[] body = request ? [sequence, .. data] : [status, sequence, .. data];
        var size = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(size, (ushort)body.Length);
        return [.. Start, (byte)((request ? 0x80 : 0) | (wantsReply ? 0x40 : 0)), command, .. size, .. body, 0xEF];
    }

    OtaPacket? TakePacket()
    {
        while (_buffer.Count >= 8 && _buffer[0] == Start[0])
        {
            var size = _buffer[5] << 8 | _buffer[6];
            var request = (_buffer[3] & 0x80) != 0;
            var valid = _buffer[1] == Start[1] && _buffer[2] == Start[2] && size >= (request ? 1 : 2) && size <= 4096;
            if (valid && _buffer.Count < size + 8) return null;
            if (!valid || _buffer[size + 7] != 0xEF) { _buffer.RemoveAt(0); continue; }
            byte[] body = [.. _buffer.Skip(7).Take(size)];
            var packet = new OtaPacket(request, (_buffer[3] & 0x40) != 0, _buffer[4], request ? (byte)0 : body[0], body[request ? 0 : 1], body[(request ? 1 : 2)..]);
            _buffer.RemoveRange(0, size + 8);
            return packet;
        }
        return null;
    }

    async Task FillAsync(CancellationToken cancel)
    {
        // Cancelar a leitura fecharia a conexão: ela fica pendente e a próxima espera a aproveita.
        _reading ??= input.ReadAsync(_chunk).AsTask();
        var read = await _reading.WaitAsync(cancel);
        _reading = null;
        if (read == 0) throw new IOException("o headset fechou a conexão");
        _buffer.AddRange(_chunk.AsSpan(0, read));
    }

    async Task WriteAsync(byte[] data, CancellationToken cancel)
    {
        await output.WriteAsync(data, cancel);
        await output.FlushAsync(cancel);
    }
}
