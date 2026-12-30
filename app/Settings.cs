using System.Text.Json;

namespace S40;

// O headset não informa qual curva está tocando, então a última enviada fica guardada aqui.
public sealed class Settings
{
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HaylouS40");
    static readonly string File_ = Path.Combine(Folder, "ajustes.json");

    public string LastCurve { get; set; } = "";
    public double[] CustomGains { get; set; } = new double[10];

    public static Settings Load()
    {
        try
        {
            var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(File_)) ?? new();
            if (s.CustomGains is not { Length: 10 }) s.CustomGains = new double[10];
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