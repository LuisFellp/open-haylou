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
}

public sealed record BeforeGame(byte? Gaming, byte? Ldac, byte? Spatial, string? Curve);

public sealed class Settings
{
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HaylouS40");
    static readonly string File_ = Path.Combine(Folder, "ajustes.json");

    // Vazio segue o idioma do Windows.
    public string Language { get; set; } = "";
    // Vazio é o cobre, "windows" segue o Windows, ou #RRGGBB.
    public string Accent { get; set; } = "";
    public string LastCurve { get; set; } = "";
    public double[] CustomGains { get; set; } = new double[10];

    public List<SavedCurve> Curves { get; set; } = [];
    public List<Game> Games { get; set; } = [];

    // Fica gravado para os ajustes voltarem mesmo se o app fechar com o jogo aberto.
    public BeforeGame? BeforeGame { get; set; }

    // Em %; 0 desliga o aviso.
    public int LowBattery { get; set; } = 20;
    public int NoiseKey { get; set; }
    public bool CheckUpdates { get; set; } = true;
    public DateTime LastUpdateCheck { get; set; }

    // Valor que cada opção oculta tinha antes da primeira mudança.
    public Dictionary<string, int> HiddenBefore { get; set; } = [];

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

public static class Log
{
    static readonly string File_ = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HaylouS40", "log.txt");
    static readonly Lock Gate = new();

    public static void Write(string text)
    {
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(File_)!);
                if (File.Exists(File_) && new FileInfo(File_).Length > 500_000) File.Delete(File_);
                File.AppendAllText(File_, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {text}{Environment.NewLine}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}