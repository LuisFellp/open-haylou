using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Devices.Radios;

namespace S40;

// O Windows usa AAC sempre que o fone aceita. Sem o AAC, cai para o SBC. Vale para todos os fones do PC.
public static class CodecSwitch
{
    const string Key = @"SYSTEM\CurrentControlSet\Services\BthA2dp\Parameters", AacEnable = "BluetoothAacEnable";

    public static bool SbcOnly
    {
        get
        {
            using var key = Registry.LocalMachine.OpenSubKey(Key);
            return key?.GetValue(AacEnable) is 0;
        }
    }

    public static Task<ElevatedResult> ChangeAsync(bool sbc) => Elevated.RunAsync(Program.SwitchArgument, sbc ? "sbc" : "aac");

    // Processo de administrador, separado do app: se o app fechar no meio, o Bluetooth volta a ligar mesmo assim.
    public static int Run(string codec)
    {
        if (codec is not ("sbc" or "aac")) return 2;
        var before = SbcOnly;
        try
        {
            Write(codec == "sbc");
            if (RestartBluetooth().GetAwaiter().GetResult()) return 0;
            Log.Write("troca de codec: o Windows não deixou reiniciar o Bluetooth");
        }
        catch (Exception e) { Log.Write("troca de codec: " + e.Message); }
        Write(before);
        return 1;
    }

    static void Write(bool sbc)
    {
        using var key = Registry.LocalMachine.CreateSubKey(Key);
        if (sbc) key.SetValue(AacEnable, 0, RegistryValueKind.DWord);
        else key.DeleteValue(AacEnable, throwOnMissingValue: false);
    }

    // O driver só lê a opção quando é carregado. Reconectar o fone não basta.
    static async Task<bool> RestartBluetooth()
    {
        var radio = (await Radio.GetRadiosAsync()).FirstOrDefault(r => r.Kind == RadioKind.Bluetooth);
        if (radio is not { State: RadioState.On }) return false;
        try
        {
            var clock = Stopwatch.StartNew();
            if (await radio.SetStateAsync(RadioState.Off) != RadioAccessStatus.Allowed) return false;
            Log.Write($"troca de codec: Bluetooth desligado em {clock.ElapsedMilliseconds} ms");
            clock.Restart();
            // Religar antes de o driver sair da memória manteria o codec antigo.
            while (clock.ElapsedMilliseconds < 4000 && DriverLoaded()) await Task.Delay(100);
            await Task.Delay(300);
            Log.Write($"troca de codec: driver {(DriverLoaded() ? "não descarregou" : "descarregado")} em {clock.ElapsedMilliseconds} ms");
        }
        finally
        {
            for (var i = 0; i < 5 && await radio.SetStateAsync(RadioState.On) != RadioAccessStatus.Allowed; i++) await Task.Delay(1000);
            Log.Write("troca de codec: Bluetooth religado");
        }
        return true;
    }

    // Na dúvida responde que sim, e a troca espera o tempo máximo.
    static unsafe bool DriverLoaded()
    {
        var manager = OpenSCManager(0, 0, 1);
        if (manager == 0) return true;
        var service = OpenService(manager, "BthA2dp", 4);
        var status = stackalloc uint[7];
        const uint stopped = 1;
        var loaded = service == 0 || !QueryServiceStatus(service, status) || status[1] != stopped;
        if (service != 0) CloseServiceHandle(service);
        CloseServiceHandle(manager);
        return loaded;
    }

    [DllImport("advapi32.dll", EntryPoint = "OpenSCManagerW")] static extern nint OpenSCManager(nint machine, nint database, uint access);
    [DllImport("advapi32.dll", EntryPoint = "OpenServiceW", CharSet = CharSet.Unicode)] static extern nint OpenService(nint manager, string name, uint access);
    [DllImport("advapi32.dll")] static extern unsafe bool QueryServiceStatus(nint service, uint* status);
    [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(nint handle);
}
