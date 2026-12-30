using System.Runtime.InteropServices;

namespace S40;

// Ao trocar de codec a taxa muda (AAC em 48 kHz, SBC em 44,1), mas o Windows continua com a antiga e nada mais toca no headset.
// Aqui a saída Bluetooth que recusa o próprio formato passa para um que ela aceite, como no painel de Som.
public static unsafe class OutputFormat
{
    const int Unsupported = unchecked((int)0x88890008);
    static readonly Guid Client = new("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2");

    // Verdadeiro quando existe uma saída Bluetooth e ela abre, com ou sem conserto.
    public static bool Repair()
    {
        nint all = 0, list = 0;
        var works = false;
        try
        {
            all = Create(new("BCDE0395-E52F-467C-8E3D-C4579291692E"), new("A95664D2-9614-4F35-A746-DE8DB63617E6"));
            const int playback = 0, active = 1;
            if (all == 0 || ((delegate* unmanaged<nint, int, int, nint*, int>)Slot(all, 3))(all, playback, active, &list) < 0) return false;
            int count;
            ((delegate* unmanaged<nint, int*, int>)Slot(list, 3))(list, &count);
            for (var i = 0; i < count; i++)
            {
                nint device;
                if (((delegate* unmanaged<nint, int, nint*, int>)Slot(list, 4))(list, i, &device) < 0) continue;
                if (IsBluetooth(device)) works |= Repair(device);
                Marshal.Release(device);
            }
            return works;
        }
        finally { Free(list); Free(all); }
    }

    static bool Repair(nint device)
    {
        var result = Open(device);
        if (result != Unsupported) return result >= 0;
        foreach (var rate in new[] { 48000, 44100 })
        {
            if (!Accepts(device, rate)) continue;
            nint id;
            if (((delegate* unmanaged<nint, nint*, int>)Slot(device, 5))(device, &id) < 0) return false;
            var policy = Create(new("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9"), new("F8679F50-850A-41CF-9C72-430F290290C8"));
            var set = -1;
            if (policy != 0)
            {
                byte* hardware = stackalloc byte[40], mix = stackalloc byte[40];
                Describe(hardware, rate, 16);
                Describe(mix, rate, 32);
                set = ((delegate* unmanaged<nint, nint, byte*, byte*, int>)Slot(policy, 6))(policy, id, hardware, mix);
                Marshal.Release(policy);
            }
            Marshal.FreeCoTaskMem(id);
            result = Open(device);
            Log.Write($"saída do headset: não abria no formato antigo, mudada para {rate} Hz (0x{set:X}), agora 0x{result:X}");
            if (result >= 0) return true;
        }
        Log.Write("saída do headset: nenhum formato aceito");
        return false;
    }

    static nint Activate(nint device)
    {
        nint client;
        var id = Client;
        return ((delegate* unmanaged<nint, Guid*, int, nint, nint*, int>)Slot(device, 3))(device, &id, 23, 0, &client) >= 0 ? client : 0;
    }

    static int Open(nint device)
    {
        var client = Activate(device);
        if (client == 0) return -1;
        nint format;
        var result = ((delegate* unmanaged<nint, nint*, int>)Slot(client, 8))(client, &format);
        if (result >= 0)
        {
            result = ((delegate* unmanaged<nint, int, int, long, long, nint, nint, int>)Slot(client, 3))(client, 0, 0, 1_000_000, 0, format, 0);
            Marshal.FreeCoTaskMem(format);
        }
        Marshal.Release(client);
        return result;
    }

    static bool Accepts(nint device, int rate)
    {
        var client = Activate(device);
        if (client == 0) return false;
        var format = stackalloc byte[40];
        Describe(format, rate, 16);
        var result = ((delegate* unmanaged<nint, int, byte*, nint, int>)Slot(client, 7))(client, 1, format, 0);
        Marshal.Release(client);
        return result == 0;
    }

    // WAVEFORMATEXTENSIBLE em estéreo: 16 bits inteiros para o aparelho, 32 em ponto flutuante para a mistura do Windows.
    static void Describe(byte* f, int rate, int bits)
    {
        *(ushort*)f = 0xFFFE;
        *(ushort*)(f + 2) = 2;
        *(int*)(f + 4) = rate;
        *(int*)(f + 8) = rate * bits / 4;
        *(ushort*)(f + 12) = (ushort)(bits / 4);
        *(ushort*)(f + 14) = (ushort)bits;
        *(ushort*)(f + 16) = 22;
        *(ushort*)(f + 18) = (ushort)bits;
        *(int*)(f + 20) = 3;
        *(Guid*)(f + 24) = bits == 32 ? new("00000003-0000-0010-8000-00AA00389B71") : new("00000001-0000-0010-8000-00AA00389B71");
    }

    static bool IsBluetooth(nint device)
    {
        nint store;
        if (((delegate* unmanaged<nint, int, nint*, int>)Slot(device, 4))(device, 0, &store) < 0) return false;
        var key = stackalloc byte[20];
        *(Guid*)key = new("A45C254E-DF1C-4EFD-8020-67D146A850E0");
        *(int*)(key + 16) = 24; // Barramento do aparelho.
        var value = stackalloc byte[24];
        const ushort text = 31;
        var found = ((delegate* unmanaged<nint, byte*, byte*, int>)Slot(store, 5))(store, key, value) >= 0 && *(ushort*)value == text
            && Marshal.PtrToStringUni(*(nint*)(value + 8)) == "BTHENUM";
        PropVariantClear(value);
        Marshal.Release(store);
        return found;
    }

    static nint Create(Guid type, Guid face)
    {
        nint made;
        return CoCreateInstance(&type, 0, 23, &face, &made) >= 0 ? made : 0;
    }

    static nint Slot(nint o, int index) => (*(nint**)o)[index];

    static void Free(nint o) { if (o != 0) Marshal.Release(o); }

    [DllImport("ole32.dll")] static extern int CoCreateInstance(Guid* type, nint outer, int context, Guid* face, nint* made);
    [DllImport("ole32.dll")] static extern int PropVariantClear(byte* value);
}
