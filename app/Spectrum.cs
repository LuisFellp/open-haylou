using System.Runtime.InteropServices;

namespace S40;

// Desenho do espectro: linha com cada nota, um morro por ponto do equalizador, ou as mesmas bandas em colunas.
public enum Waves { Detailed, Bands, Bars }

// Ouve o que o Windows está tocando (captura da própria saída, sem microfone) e devolve a altura de cada ponto do gráfico.
public sealed unsafe class Spectrum
{
    // Guarda pouco mais de um segundo, para analisar o som no instante em que ele chega ao ouvido.
    const int Kept = 65536, MaxDelay = 600;
    public const int Bands = 10;
    static readonly double[] Falls = [0.07, 0.16, 0.4];

    readonly float[] _ring = new float[Kept];
    readonly Lock _gate = new();
    // Grave precisa de uma janela longa para separar as notas; quanto mais agudo, mais curta, para acertar o instante da batida.
    readonly Analysis _long = new(4096), _middle = new(2048), _short = new(1024);
    readonly double[] _levels, _bands = new double[Bands];
    // Contas que só dependem da posição do ponto: onde a faixa dele começa e acaba, e quanto cada janela de análise pesa.
    readonly double[] _from, _to, _part;
    static readonly double[] Near = [.. Enumerable.Range(-5, 11).Select(d => Math.Exp(-d * d / 3.0))];
    CancellationTokenSource? _stop;
    long _heard, _end;
    int _at, _rate = 48000;
    double _ceiling = -30;

    public Spectrum(int points)
    {
        (_levels, _from, _to, _part) = (new double[points], new double[points], new double[points], new double[points]);
        for (var i = 0; i < points; i++)
        {
            (_from[i], _to[i]) = (Eq.FrequencyAt((i - 1.5) / (points - 1.0)), Eq.FrequencyAt((i + 1.5) / (points - 1.0)));
            // 0 é só a longa (até 200 Hz), 1 a do meio (600 Hz), 2 só a curta (de 1,8 kHz em diante).
            _part[i] = Math.Clamp(Math.Log(Eq.FrequencyAt(i / (points - 1.0)) / 200, 3), 0, 2);
        }
    }

    public bool Playing => _stop is not null && Environment.TickCount64 - Interlocked.Read(ref _heard) < 2500;

    public void Start()
    {
        if (_stop is not null) return;
        _stop = new();
        var cancel = _stop.Token;
        new Thread(() => Run(cancel)) { IsBackground = true, Name = "espectro" }.Start();
    }

    public void Stop()
    {
        _stop?.Cancel();
        _stop = null;
        Interlocked.Exchange(ref _heard, 0);
        Array.Clear(_levels);
        Array.Clear(_bands);
    }

    void Run(CancellationToken cancel)
    {
        while (!cancel.IsCancellationRequested)
        {
            try { Listen(cancel); }
            catch (Exception e) when (e is COMException or InvalidCastException or NotSupportedException) { Log.Write(e.HResult == unchecked((int)0x88890004) ? "espectro: a saída de som sumiu ou mudou" : "espectro: " + e.Message); }
            cancel.WaitHandle.WaitOne(2000);
        }
    }

    void Listen(CancellationToken cancel)
    {
        var devices = (IDevices)new DeviceEnumerator();
        devices.GetDefault(0, 1, out var device);
        device.GetId(out var id);
        var (meterId, clientId, captureId) = (typeof(IMeter).GUID, typeof(IAudioClient).GUID, typeof(ICapture).GUID);
        device.Activate(meterId, 23, 0, out var o);
        var meter = (IMeter)o;
        var checkedAt = Environment.TickCount64;
        while (!cancel.IsCancellationRequested)
        {
            // Sem som, só o medidor de volume fica aberto: abrir a captura à toa manteria o Bluetooth ocupado.
            meter.GetPeak(out var peak);
            if (peak <= 0)
            {
                cancel.WaitHandle.WaitOne(250);
                if (Environment.TickCount64 - checkedAt < 2000) continue;
                checkedAt = Environment.TickCount64;
                devices.GetDefault(0, 1, out var now);
                now.GetId(out var other);
                if (other != id) return;
                continue;
            }
            device.Activate(clientId, 23, 0, out o);
            var client = (IAudioClient)o;
            client.GetMixFormat(out var format);
            int channels, bits;
            try
            {
                channels = *(ushort*)(format + 2);
                bits = *(ushort*)(format + 14);
                _rate = *(int*)(format + 4);
                if (bits != 32) throw new NotSupportedException("formato de " + bits + " bits");
                Log.Write($"espectro: ouvindo a saída, {_rate} Hz, {channels} canais");
                client.Initialize(0, 0x20000, 2_000_000, 0, format, 0);
            }
            finally { Marshal.FreeCoTaskMem(format); }
            client.GetService(captureId, out o);
            var capture = (ICapture)o;
            client.Start();
            try { Capture(capture, channels, id, devices, cancel); }
            finally { client.Stop(); Marshal.FinalReleaseComObject(capture); Marshal.FinalReleaseComObject(client); }
        }
    }

    // Volta quando fica em silêncio por alguns segundos ou a saída padrão muda.
    void Capture(ICapture capture, int channels, string id, IDevices devices, CancellationToken cancel)
    {
        long sound = Environment.TickCount64, checkedAt = sound;
        while (!cancel.IsCancellationRequested && Environment.TickCount64 - sound < 3000)
        {
            cancel.WaitHandle.WaitOne(10);
            while (true)
            {
                capture.GetNextPacketSize(out var frames);
                if (frames == 0) break;
                capture.GetBuffer(out var data, out frames, out var flags, out _, out var time);
                var loud = false;
                lock (_gate)
                {
                    // Sem som o Windows não entrega nada: o buraco vira silêncio, para o tempo continuar certo.
                    if ((flags & 4) != 0) time = _end;
                    var gap = _end == 0 ? 0 : (time - _end) * _rate / 10_000_000;
                    if (gap > _rate / 50)
                        for (var i = 0; i < Math.Min(gap, Kept); i++) { _ring[_at] = 0; _at = (_at + 1) % Kept; }
                    _end = time + frames * 10_000_000L / _rate;
                    for (var i = 0; i < frames; i++)
                    {
                        float sum = 0;
                        if ((flags & 2) == 0) for (var c = 0; c < channels; c++) sum += ((float*)data)[i * channels + c];
                        loud |= Math.Abs(sum) > 1e-5f;
                        _ring[_at] = sum / channels;
                        _at = (_at + 1) % Kept;
                    }
                }
                capture.ReleaseBuffer(frames);
                if (loud) { sound = Environment.TickCount64; Interlocked.Exchange(ref _heard, sound); }
            }
            if (Environment.TickCount64 - checkedAt < 2000) continue;
            checkedAt = Environment.TickCount64;
            devices.GetDefault(0, 1, out var now);
            now.GetId(out var other);
            if (other != id) return;
        }
    }

    static long Now => (long)(System.Diagnostics.Stopwatch.GetTimestamp() * (1e7 / System.Diagnostics.Stopwatch.Frequency));

    // Copia o trecho centrado no que está sendo ouvido agora. Fora do que foi capturado é silêncio.
    void Take(Analysis a, int delay)
    {
        lock (_gate)
        {
            var center = (Now - Math.Min(delay, MaxDelay) * 10_000L - _end) * _rate / 10_000_000;
            // A janela enxerga metade dela à frente, e a batida apareceria antes de soar: recuar um terço faz as duas baterem.
            center -= a.Size / 3;
            // Com atraso pequeno o futuro ainda não chegou: usa o trecho mais recente.
            if (center + a.Size / 2 > 0 && center < _rate / 10) center = -a.Size / 2;
            for (var i = 0; i < a.Size; i++)
            {
                var from = center - a.Size / 2 + i;
                a.Re[i] = from is < 0 and >= -Kept ? _ring[(int)((_at + from + Kept) % Kept)] * a.Window[i] : 0;
                a.Im[i] = 0;
            }
        }
    }

    // Pico em volta do instante ouvido, para o ajuste de sincronia.
    public double Peak(int delay)
    {
        var peak = 0f;
        lock (_gate)
        {
            var center = (Now - Math.Min(delay, MaxDelay) * 10_000L - _end) * _rate / 10_000_000;
            for (var i = center - _rate / 250; i < center + _rate / 250; i++)
                if (i is < 0 and >= -Kept) peak = Math.Max(peak, Math.Abs(_ring[(int)((_at + i + Kept) % Kept)]));
        }
        return peak;
    }

    // De 0 a 1 em cada ponto. Sobe na hora e desce devagar, como a pessoa espera de um medidor.
    public double[] Read(double seconds, int delay, Waves waves = Waves.Detailed, int fall = 1)
    {
        Take(_long, delay);
        Take(_middle, delay);
        Take(_short, delay);
        _long.Run();
        _middle.Run();
        _short.Run();
        var n = _levels.Length;
        var raw = new double[n];
        for (var i = 0; i < n; i++)
        {
            var (from, to, part) = (_from[i], _to[i], _part[i]);
            var power = part < 1
                ? _long.Between(from, to, _rate) * (1 - part) + _middle.Between(from, to, _rate) * part
                : _middle.Between(from, to, _rate) * (2 - part) + _short.Between(from, to, _rate) * (part - 1);
            // A música tem menos energia no agudo; 3 dB por oitava deixam o desenho equilibrado.
            raw[i] = 10 * Math.Log10(power + 1e-14) + 3 * 10.0 * i / (n - 1);
        }
        // A altura acompanha a música: volume baixo também enche o gráfico.
        var peak = raw.Max();
        _ceiling = Math.Max(peak, Math.Max(_ceiling - 6 * seconds, -70));
        // Fundo suave: onde não há som a linha encosta embaixo em curva, sem quina.
        for (var i = 0; i < n; i++)
        {
            var v = (raw[i] - _ceiling + 48) / 48;
            raw[i] = v > 0.12 ? v : 0.12 * Math.Exp(Math.Max(v, -1) / 0.12 - 1);
        }
        var down = 1 - Math.Exp(-seconds / Falls[Math.Clamp(fall, 0, 2)]);
        if (waves != Waves.Detailed)
        {
            Group(raw, down, waves);
            return _levels;
        }
        for (var i = 0; i < n; i++)
        {
            double sum = 0, weight = 0;
            for (var d = -5; d <= 5; d++)
            {
                if (i + d < 0 || i + d >= n) continue;
                var w = Near[d + 5];
                sum += raw[i + d] * w;
                weight += w;
            }
            var level = Math.Min(sum / weight, 1) * 0.94;
            _levels[i] = level > _levels[i] ? level : _levels[i] + (level - _levels[i]) * down;
        }
        return _levels;
    }

    // Cada banda do equalizador ocupa um décimo da largura, uma oitava. A altura é o som mais forte dela.
    void Group(double[] raw, double down, Waves waves)
    {
        var n = raw.Length;
        for (var b = 0; b < Bands; b++)
        {
            var level = 0.0;
            for (var i = b * (n - 1) / Bands; i <= (b + 1) * (n - 1) / Bands; i++) level = Math.Max(level, raw[i]);
            level = Math.Min(level, 1) * 0.94;
            _bands[b] = level > _bands[b] ? level : _bands[b] + (level - _bands[b]) * down;
        }
        for (var i = 0; i < n; i++)
        {
            var at = i * Bands / (n - 1.0);
            var b = Math.Min((int)at, Bands - 1);
            if (waves == Waves.Bars) { _levels[i] = _bands[b]; continue; }
            // Do vale entre dois morros até o topo, que fica em cima do ponto do equalizador.
            var side = at - b < 0.5 ? b - 1 : b + 1;
            var valley = 0.55 * Math.Min(_bands[b], side is < 0 or >= Bands ? 1 : _bands[side]);
            var t = 0.5 + 0.5 * Math.Cos(2 * Math.PI * (at - b - 0.5));
            _levels[i] = valley + (_bands[b] - valley) * t;
        }
    }

    sealed class Analysis
    {
        public readonly int Size;
        public readonly double[] Re, Im, Window;
        readonly double[] _cos, _sin;

        public Analysis(int size)
        {
            (Size, Re, Im, Window) = (size, new double[size], new double[size], new double[size]);
            for (var i = 0; i < size; i++) Window[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (size - 1));
            _cos = [.. Enumerable.Range(0, size / 2).Select(i => Math.Cos(-2 * Math.PI * i / size))];
            _sin = [.. Enumerable.Range(0, size / 2).Select(i => Math.Sin(-2 * Math.PI * i / size))];
        }

        public void Run() => Transform(Re, Im, _cos, _sin);

        // Maior energia entre duas frequências. No grave cada ponto é mais estreito que uma linha da análise: interpolar evita degraus.
        public double Between(double from, double to, int rate)
        {
            from *= Size / (double)rate;
            to *= Size / (double)rate;
            if (to - from < 2)
            {
                double at = (from + to) / 2;
                var k = Math.Clamp((int)at, 0, Size / 2 - 2);
                var t = Math.Clamp(at - k, 0, 1);
                return Power(k) * (1 - t) + Power(k + 1) * t;
            }
            var power = 0.0;
            for (var k = (int)from; k <= Math.Min((int)to, Size / 2 - 1); k++) power = Math.Max(power, Power(k));
            return power;
        }

        double Power(int k) => (Re[k] * Re[k] + Im[k] * Im[k]) * 16 / ((double)Size * Size);
    }

    static void Transform(double[] re, double[] im, double[] cos, double[] sin)
    {
        var n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
        }
        for (var len = 2; len <= n; len <<= 1)
        {
            int half = len / 2, step = n / len;
            // Bloco a bloco, a memória é lida em sequência.
            for (var start = 0; start < n; start += len)
            {
                for (var k = 0; k < half; k++)
                {
                    int i = start + k, m = i + half;
                    double c = cos[k * step], s = sin[k * step];
                    double x = re[m] * c - im[m] * s, y = re[m] * s + im[m] * c;
                    (re[m], im[m]) = (re[i] - x, im[i] - y);
                    (re[i], im[i]) = (re[i] + x, im[i] + y);
                }
            }
        }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices
    {
        void EnumAudioEndpoints(int flow, int state, out nint list);
        void GetDefault(int flow, int role, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice
    {
        void Activate(in Guid id, int context, nint options, [MarshalAs(UnmanagedType.IUnknown)] out object made);
        void OpenPropertyStore(int access, out nint store);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMeter
    {
        void GetPeak(out float peak);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        void Initialize(int mode, int flags, long buffer, long period, nint format, nint session);
        void GetBufferSize(out int frames);
        void GetStreamLatency(out long latency);
        void GetCurrentPadding(out int frames);
        void IsFormatSupported(int mode, nint format, nint closest);
        void GetMixFormat(out nint format);
        void GetDevicePeriod(out long normal, out long minimum);
        void Start();
        void Stop();
        void Reset();
        void SetEventHandle(nint handle);
        void GetService(in Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICapture
    {
        void GetBuffer(out nint data, out int frames, out int flags, out long position, out long time);
        void ReleaseBuffer(int frames);
        void GetNextPacketSize(out int frames);
    }
}
