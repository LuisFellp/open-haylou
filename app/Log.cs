using System.Diagnostics;

namespace S40;

// Registro do que o app fez, só neste PC. Não anotar aqui o nome nem o endereço do headset.
public static class Log
{
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HaylouS40");
    static readonly Lock Gate = new();

    public static string File { get; } = Path.Combine(Folder, "log.txt");

    public static void Start()
    {
        Write($"---- app {typeof(Log).Assembly.GetName().Version?.ToString(3)}, Windows {Environment.OSVersion.Version}, codec {(CodecSwitch.SbcOnly ? "SBC" : "AAC")}");
    }

    public static void Write(string text)
    {
        lock (Gate)
        {
            // O processo de administrador escreve no mesmo arquivo: se os dois baterem, tenta de novo.
            for (var attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    Directory.CreateDirectory(Folder);
                    // Guarda também o arquivo anterior, para o começo de um problema não sumir.
                    if (System.IO.File.Exists(File) && new FileInfo(File).Length > 1_000_000) System.IO.File.Move(File, Path.Combine(Folder, "log-anterior.txt"), true);
                    using var stream = new FileStream(File, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                    using var writer = new StreamWriter(stream);
                    writer.Write($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {text}{Environment.NewLine}");
                    return;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(5); }
            }
        }
    }

    public static void Show()
    {
        Write("registro aberto");
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{File}\"") { UseShellExecute = true })?.Dispose();
    }
}
