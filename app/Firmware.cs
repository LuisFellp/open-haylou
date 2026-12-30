using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Rfcomm;
using Windows.Networking.Sockets;

namespace S40;

public sealed record FirmwareOffer(Version Version, Uri File, string Md5, string Note);

public enum FirmwareResult { Updated, Canceled, Failed, Unverified }

public static class Firmware
{
    public const int MinBattery = 50;
    const string Api = "https://morefitapphk.haylou.com/app/device/getDeviceVersion", Project = "S4001";
    // O arquivo oficial tem uns 2 MB.
    const int MaxSize = 16_000_000;

    // Pergunta ao servidor da Haylou. O identificador vai vazio de propósito: nada do headset nem do PC sai daqui, só a versão.
    public static async Task<FirmwareOffer?> CheckAsync(Version current)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        using var reply = await http.PostAsJsonAsync(Api, new { deviceId = "", projectNo = Project, versionNo = "V" + current, originVersionNo = "V" + current });
        reply.EnsureSuccessStatusCode();
        return Read(await reply.Content.ReadAsStringAsync(), current);
    }

    public static FirmwareOffer? Read(string text, Version current)
    {
        using var json = JsonDocument.Parse(text);
        const int latest = 800001004;
        var code = json.RootElement.GetProperty("code").GetInt32();
        if (code == latest) return null;
        if (code != 0) throw new InvalidDataException("servidor respondeu " + code);
        var data = json.RootElement.GetProperty("data");
        string Text(string name) => data.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        if (Text("projectNo") != Project || !Version.TryParse(Text("versionNo").TrimStart('v', 'V'), out var version)) throw new InvalidDataException("resposta de outro modelo");
        if (version <= current) return null;
        if (!Uri.TryCreate(Text("packageFile"), UriKind.Absolute, out var file) || file.Scheme != "https" || !file.Host.EndsWith(".haylou.com", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("endereço inesperado");
        if (Text("packageMd5") is not { Length: 32 } md5) throw new InvalidDataException("sem soma de verificação");
        return new(version, file, md5, Text("otaNote").Trim(' ', ';', '\n'));
    }

    public static async Task<byte[]> DownloadAsync(FirmwareOffer offer, CancellationToken cancel)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3), MaxResponseContentBufferSize = MaxSize };
        var file = await http.GetByteArrayAsync(offer.File, cancel);
        if (!Convert.ToHexString(MD5.HashData(file)).Equals(offer.Md5, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("o arquivo baixado não confere");
        return file;
    }

    // Grava no headset. Só é chamado depois da confirmação na tela.
    public static async Task<(FirmwareResult Result, int Code)> InstallAsync(FirmwareOffer offer, Action<OtaStep, double> report, CancellationToken cancel)
    {
        var h = App.Headset;
        var address = h.Address;
        try
        {
            report(OtaStep.Downloading, 0);
            var file = await DownloadAsync(offer, cancel);
            Log.Write($"firmware: {offer.Version}, {file.Length} bytes conferidos");
            await h.PauseAsync();
            SetThreadExecutionState(0x80000001); // O PC não dorme no meio.
            using (var device = await BluetoothDevice.FromBluetoothAddressAsync(address))
            {
                var services = (await device.GetRfcommServicesForIdAsync(RfcommServiceId.SerialPort, BluetoothCacheMode.Uncached)).Services;
                if (services.Count == 0) throw new IOException("sem porta serial");
                using var socket = new StreamSocket();
                await socket.ConnectAsync(services[0].ConnectionHostName, services[0].ConnectionServiceName, SocketProtectionLevel.BluetoothEncryptionAllowNullAuthentication);
                using var input = socket.InputStream.AsStreamForRead(0);
                using var output = socket.OutputStream.AsStreamForWrite(0);
                var update = new OtaUpdate(new OtaLink(input, output), file, report);
                await Task.Run(() => update.RunAsync(cancel), CancellationToken.None);
            }
            report(OtaStep.Restarting, 1);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { Log.Write("firmware: cancelado"); return (FirmwareResult.Canceled, 0); }
        catch (Exception e)
        {
            Log.Write("firmware: " + e);
            return (FirmwareResult.Failed, (e as OtaException)?.Code ?? 0);
        }
        finally
        {
            SetThreadExecutionState(0x80000000);
            h.Resume();
        }
        // Só dá para dizer que atualizou depois de ler a versão nova.
        for (var i = 0; i < 60; i++)
        {
            await Task.Delay(2000, CancellationToken.None);
            if (h.State == LinkState.Connected && h.Version is { } now) return (now >= offer.Version ? FirmwareResult.Updated : FirmwareResult.Failed, 0);
        }
        return (FirmwareResult.Unverified, 0);
    }

    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
}
