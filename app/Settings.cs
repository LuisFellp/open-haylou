using System.Text.Json;

namespace S40;

// O headset não informa qual curva está tocando, então a última enviada fica guardada aqui.
public sealed class SavedCurve
{
    public string Name { get; set; } = "";
    public double[] Gains { get; set; } = new double[10];

    // Largura dos filtros. Vem do arquivo importado.
    public double Q { get; set; } = Eq.DefaultQ;
}

public sealed class Game
{
    // Nome do processo, sem .exe.
    public string Process { get; set; } = "";
    public string? Curve { get; set; }

    // Perfis antigos só ligavam o modo jogo, por isso ele começa ligado. Nulo mantém o que estiver no headset.
    public bool Gaming { get; set; } = true;
    public byte? Noise { get; set; }
    public byte? Spatial { get; set; }
    public byte? Scene { get; set; }
}

public sealed record BeforeGame(byte? Gaming, byte? Ldac, byte? Spatial, string? Curve, byte? Noise = null, byte? Scene = null);

public sealed class Settings
{
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HaylouS40");
    static readonly string File_ = Path.Combine(Folder, "ajustes.json");

    // Vazio segue o idioma do Windows.
    public string Language { get; set; } = "";
    // Vazio é o cobre, "windows" segue o Windows, ou #RRGGBB.
    public string Accent { get; set; } = "";
    // Enquanto há capa, a cor dela vale no lugar da escolhida.
    public bool CoverAccent { get; set; }
    public Theme Theme { get; set; }
    public string LastCurve { get; set; } = "";
    public double[] CustomGains { get; set; } = new double[10];

    public List<SavedCurve> Curves { get; set; } = [];
    public List<Game> Games { get; set; } = [];

    // Fica gravado para os ajustes voltarem mesmo se o app fechar com o jogo aberto.
    public BeforeGame? BeforeGame { get; set; }

    // Em %; 0 desliga o aviso.
    public int LowBattery { get; set; } = 20;
    public int NoiseKey { get; set; }
    public int CurveKey { get; set; }
    public int SpatialKey { get; set; }
    public int GamingKey { get; set; }
    public byte LastSpatial { get; set; }

    // Curva do botão Comparar. Vazio é o som sem equalização.
    public string CompareWith { get; set; } = "";
    // Quanto o som demora para sair no headset, em ms. Estimativa até a pessoa ajustar: o Windows não informa.
    public bool OnTop { get; set; }
    public Waves Waves { get; set; } = Waves.Bands;
    // 0 rápida, 1 normal, 2 lenta.
    public int WaveFall { get; set; } = 1;
    // 0 segue o monitor.
    public int WaveFrames { get; set; } = 60;
    public int SpectrumDelay { get; set; } = 200;
    public int GamingDelay { get; set; } = 100;
    public bool LiveSpectrum { get; set; } = true;

    public bool CallTransparency { get; set; }
    // Modo de ruído de antes da chamada, gravado pelo mesmo motivo do BeforeGame.
    public byte? BeforeCall { get; set; }

    public bool ShowUsage { get; set; } = true;
    // -1 até o app ver uma carga.
    public int UsageMinutes { get; set; } = -1;
    public int LastBattery { get; set; } = -1;
    public bool CheckUpdates { get; set; } = true;
    public DateTime LastUpdateCheck { get; set; }

    // Valor que cada opção oculta tinha antes da primeira mudança.
    public Dictionary<string, int> HiddenBefore { get; set; } = [];

    public int Delay(bool gaming) => gaming ? GamingDelay : SpectrumDelay;

    public void SetDelay(bool gaming, int ms)
    {
        if (gaming) GamingDelay = ms;
        else SpectrumDelay = ms;
    }

    public int GetKey(int action) => action switch { 0 => NoiseKey, 1 => CurveKey, 2 => SpatialKey, _ => GamingKey };

    public void SetKey(int action, int index)
    {
        if (action == 0) NoiseKey = index;
        else if (action == 1) CurveKey = index;
        else if (action == 2) SpatialKey = index;
        else GamingKey = index;
        Save();
    }

    public static Settings Load()
    {
        try
        {
            var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(File_)) ?? new();
            if (s.CustomGains is not { Length: 10 }) s.CustomGains = new double[10];
            s.Curves.RemoveAll(c => c.Gains is not { Length: 10 });
            return s;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(File_, JsonSerializer.Serialize(this));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write("ajustes: " + e.Message); }
    }
}
