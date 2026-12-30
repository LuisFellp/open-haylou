using Microsoft.Win32;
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
            if (await radio.SetStateAsync(RadioState.Off) != RadioAccessStatus.Allowed) return false;
            await Task.Delay(4000);
        }
        finally
        {
            for (var i = 0; i < 5 && await radio.SetStateAsync(RadioState.On) != RadioAccessStatus.Allowed; i++) await Task.Delay(1000);
        }
        return true;
    }
}
