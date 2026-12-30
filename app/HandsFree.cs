using System.Globalization;
using System.Runtime.InteropServices;

namespace S40;

// Microfone do headset no Windows. Ligado, um programa que use o microfone derruba o som para a qualidade de chamada.
public static unsafe class HandsFree
{
    static readonly Guid Service = new("0000111e-0000-1000-8000-00805f9b34fb");

    public static bool? IsOn(ulong address)
    {
        if (address == 0) return null;
        var info = Info(address);
        uint count = 32;
        var guids = stackalloc Guid[32];
        fixed (byte* p = info)
            if (BluetoothEnumerateInstalledServices(0, p, ref count, guids) != 0) return null;
        for (var i = 0; i < count; i++) if (guids[i] == Service) return true;
        return false;
    }

    public static Task<ElevatedResult> ChangeAsync(ulong address, bool on) => Elevated.RunAsync(Program.MicArgument, on ? "ligar" : "desligar", address.ToString("X12"));

    // Processo de administrador.
    public static int Run(string action, string address)
    {
        if (action is not ("ligar" or "desligar") || !ulong.TryParse(address, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var a)) return 2;
        uint error;
        fixed (byte* p = Info(a)) error = BluetoothSetServiceState(0, p, Service, action == "ligar" ? 1u : 0u);
        if (error != 0) Log.Write("microfone: erro " + error);
        return error == 0 ? 0 : 1;
    }

    // BLUETOOTH_DEVICE_INFO: só o tamanho e o endereço importam para estas chamadas.
    static byte[] Info(ulong address)
    {
        var info = new byte[560];
        BitConverter.GetBytes(560).CopyTo(info, 0);
        BitConverter.GetBytes(address).CopyTo(info, 8);
        return info;
    }

    [DllImport("bthprops.cpl")] static extern uint BluetoothSetServiceState(nint radio, byte* info, in Guid service, uint flags);
    [DllImport("bthprops.cpl")] static extern uint BluetoothEnumerateInstalledServices(nint radio, byte* info, ref uint count, Guid* services);
}
