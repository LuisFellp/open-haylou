using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace S40;

public partial class App : Application
{
    Mutex? _single;
    MainWindow? _main;
    Tray? _tray;

    public static Headset Headset { get; } = new();
    public static CodecMonitor Codec { get; } = new();
    public static Settings Settings { get; } = Settings.Load();

    static HotKey? _key;
    GameWatch? _games;
    bool _warned;

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) => Log.Write("erro: " + e.Exception);
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var show = new EventWaitHandle(false, EventResetMode.AutoReset, "HaylouS40.Mostrar");
        _single = new Mutex(true, "HaylouS40.Unico", out var first);
        if (!first)
        {
            if (!Program.InTray) show.Set();
            Exit();
            return;
        }

        var ui = DispatcherQueue.GetForCurrentThread();
        Accent.Apply(Settings.Accent);
        _main = new MainWindow();
        _tray = new Tray(ShowMain, Quit);
        ThreadPool.RegisterWaitForSingleObject(show, (_, _) => ui.TryEnqueue(ShowMain), null, -1, false);
        Headset.Changed += () => ui.TryEnqueue(() => { _main.Render(); _tray.Render(); WarnBattery(); });
        Codec.Changed += () => ui.TryEnqueue(_main.RenderCodec);
        _key = new HotKey(() => _ = SwitchNoiseAsync());
        if (!UseNoiseKey()) Log.Write("atalho de ruído em uso por outro programa");
        _games = new GameWatch(ui);
        if (!Program.InTray) _main.Activate();
        Headset.Start();
        _ = CheckUpdatesAsync();
    }

    public void SetAccent(string code)
    {
        Settings.Accent = code;
        Settings.Save();
        Accent.Apply(code);
        _main!.RefreshColors();
        _tray!.RefreshColors();
    }

    public static bool UseNoiseKey() => _key!.Use(Settings.NoiseKey);

    static async Task SwitchNoiseAsync()
    {
        if (Headset.State == LinkState.Connected) await Headset.SetAsync(Option.Noise, Status.Noise, (byte)(Headset.Get(Status.Noise) == 1 ? 2 : 1));
    }

    void WarnBattery()
    {
        if (Headset.State != LinkState.Connected || Headset.Battery < 0) return;
        // Só avisa de novo depois que a carga subir com folga.
        if (Headset.Battery > Settings.LowBattery + 5) _warned = false;
        if (_warned || Headset.Battery > Settings.LowBattery || Settings.LowBattery == 0) return;
        _warned = true;
        _tray!.Notify(T("Bateria do headset em {0}%", Headset.Battery), T("Carregue o {0}.", Headset.Name));
    }

    async Task CheckUpdatesAsync()
    {
        if (await Updates.CheckAsync() is { } version) _main!.OfferUpdate(version);
    }

    void ShowMain()
    {
        _main!.AppWindow.Show();
        _main.Activate();
    }

    // Os textos são lidos quando a janela é criada, então trocar o idioma reabre o app.
    public void Restart()
    {
        _tray!.Dispose();
        Codec.Stop();
        Headset.Stop();
        _single!.ReleaseMutex();
        _single.Dispose();
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true })?.Dispose();
        Exit();
    }

    void Quit()
    {
        _tray!.Dispose();
        Codec.Stop();
        Headset.Stop();
        Exit();
    }
}