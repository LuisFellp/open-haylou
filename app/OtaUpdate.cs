using System.Buffers.Binary;

namespace S40;

public enum OtaStep { Downloading, Preparing, Sending, Checking, Restarting }

// Somados ao código que o headset devolve, para a tela saber em que passo foi.
static class Ota { public const int Refused = 100, Failed = 200, NoBackup = 300; }

// Sequência de atualização do app original, só no modo de backup duplo: até o último passo o headset continua com o firmware antigo.
sealed class OtaUpdate(OtaLink link, byte[] file, Action<OtaStep, double> report)
{
    public TimeSpan BlockTime { get; init; } = TimeSpan.FromSeconds(20);

    int _size, _done;

    public async Task RunAsync(CancellationToken cancel)
    {
        report(OtaStep.Preparing, 0);
        using (var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel))
        {
            limit.CancelAfter(BlockTime);
            try { await link.AuthenticateAsync(limit.Token); }
            catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { throw new TimeoutException("autenticação sem resposta"); }
        }
        if (!(await link.InfoAsync(cancel)).DoubleBackup) throw new OtaException("sem backup duplo", Ota.NoBackup);

        // O headset pode querer ver um pedaço do arquivo antes de aceitar.
        var place = await link.AskAsync(0xE1, [], cancel);
        if (place.Length < 6) throw new OtaException("E1 incompleto");
        var (offset, length) = Place(place);
        var allowed = await link.AskAsync(0xE2, offset == 0 && length == 0 ? [1] : Slice(offset, length), cancel);
        if (allowed is not [0, ..]) throw new OtaException("atualização recusada", allowed.Length > 0 ? Ota.Refused + allowed[0] : 0);

        cancel.ThrowIfCancellationRequested();
        try
        {
            await EnterAsync(cancel);
            while (await SendAsync(cancel)) await EnterAsync(cancel);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await link.AskAsync(0xE4, [], limit.Token); }
            catch (Exception e) when (e is OperationCanceledException or TimeoutException or IOException or OtaException) { Log.Write("firmware: cancelar: " + e.Message); }
            throw;
        }
    }

    async Task EnterAsync(CancellationToken cancel)
    {
        (_size, _done) = (0, 0);
        if (await link.AskAsync(0xE3, [], cancel) is not [0, ..]) throw new OtaException("não entrou no modo de atualização");
    }

    // Quem conduz é o headset: ele pede os blocos que quer. Verdadeiro quando falta uma segunda etapa.
    async Task<bool> SendAsync(CancellationToken cancel)
    {
        while (true)
        {
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            wait.CancelAfter(BlockTime);
            OtaPacket packet;
            try { packet = await link.ReadAsync(wait.Token); }
            catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { throw new TimeoutException("o headset parou de pedir o arquivo"); }
            if (!packet.Request) continue;
            switch (packet.Command)
            {
                case 0xE8 when packet.Data.Length >= 4:
                    _size = BinaryPrimitives.ReadInt32BigEndian(packet.Data);
                    _done = packet.Data.Length >= 8 ? BinaryPrimitives.ReadInt32BigEndian(packet.Data.AsSpan(4)) : 0;
                    await link.ReplyAsync(packet, 0, [], cancel);
                    Report();
                    break;
                case 0xE5 when packet.Data.Length >= 6:
                    var (offset, length) = Place(packet.Data);
                    if (offset == 0 && length == 0)
                    {
                        await link.ReplyAsync(packet, 0, [], cancel);
                        return await FinishAsync();
                    }
                    byte[] block;
                    try { block = Slice(offset, length); }
                    catch (OtaException) { await link.ReplyAsync(packet, 1, [], cancel); throw; }
                    await link.ReplyAsync(packet, 0, block, cancel);
                    _done += length;
                    Report();
                    break;
                case 0xE4:
                    await link.ReplyAsync(packet, 0, [], cancel);
                    throw new OtaException("o headset cancelou", Ota.Failed);
                case 0xD1 when packet.WantsReply:
                    await link.ReplyAsync(packet, 0, packet.Data, cancel);
                    break;
            }
        }
    }

    // Daqui em diante não dá para cancelar: o headset está conferindo o arquivo e trocando de cópia.
    async Task<bool> FinishAsync()
    {
        report(OtaStep.Checking, 1);
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        var result = await link.AskAsync(0xE6, [], limit.Token);
        if (result.Length == 0) throw new OtaException("E6 vazio", Ota.Failed);
        if (result[0] == 128) return true;
        if (result[0] is not (0 or 254)) throw new OtaException("o headset não aprovou o arquivo", Ota.Failed + result[0]);
        // Ele reinicia ao receber este pedido, então a resposta pode não chegar.
        try { await link.AskAsync(0xE7, [0], limit.Token); }
        catch (Exception e) when (e is IOException or TimeoutException or OperationCanceledException) { Log.Write("firmware: reinício sem resposta"); }
        return false;
    }

    void Report() => report(OtaStep.Sending, _size > 0 ? Math.Clamp((double)_done / _size, 0, 1) : 0);

    static (int, int) Place(byte[] data) => (BinaryPrimitives.ReadInt32BigEndian(data), BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4)));

    byte[] Slice(int offset, int length) => offset >= 0 && length > 0 && offset <= file.Length - length
        ? file[offset..(offset + length)]
        : throw new OtaException($"pedido fora do arquivo: {offset}+{length}", Ota.Failed);
}
