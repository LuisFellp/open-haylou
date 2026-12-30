using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace S40;

public partial class App : Application
{
    Mutex? _single;
    MainWindow? _main;
    Tray? _tray;

    public static Headset Headset { get; } = new();
    public static Spectrum Sound { get; } = new(MainWindow.Points);
    public static CodecMonitor Codec { get; } = new();
    public static Settings Settings { get; } = Settings.Load();

    static HotKey? _key;
    static GameWatch? _games;
    CallWatch? _calls;
    UsageClock? _usage;
    bool _warned, _connected;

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

        Log.Start();
        var ui = DispatcherQueue.GetForCurrentThread();
        Accent.Apply(Settings.Accent);
        _main = new MainWindow();
        _tray = new Tray(ShowMain, Quit);
        ThreadPool.RegisterWaitForSingleObject(show, (_, _) => ui.TryEnqueue(ShowMain), null, -1, false);
        Headset.Changed += () => ui.TryEnqueue(() => { if (_main.AppWindow.IsVisible) _main.Render(); _tray.Render(); WarnBattery(); CheckOutput(); });
        Codec.Changed += () => ui.TryEnqueue(_main.RenderCodec);
        _key = new HotKey(action => _ = PressAsync(action));
        for (var i = 0; i < HotKey.Actions.Length; i++)
            if (!UseKey(i)) Log.Write(HotKey.Actions[i].Name + ": combinação em uso");
        _games = new GameWatch(ui);
        _calls = new CallWatch(ui);
        _usage = new UsageClock(ui);
        if (!Program.InTray) _main.Activate();
        Headset.Start();
        _ = CheckUpdatesAsync();
    }

    public void RenderMain() => _main!.Render();

    public void SetAccent(string code)
    {
        Settings.Accent = code;
        Settings.Save();
        Accent.Apply(code);
        _main!.RefreshColors();
        _tray!.RefreshColors();
    }

    public void SetTheme(Theme theme)
    {
        Settings.Theme = theme;
        Settings.Save();
        _main!.Dress();
        _tray!.Dress();
    }

    public static bool UseKey(int action) => _key!.Use(action, Settings.GetKey(action));

    public static void ProfilesChanged() => _games?.Forget();

    static async Task PressAsync(int action)
    {
        if (Headset.State != LinkState.Connected) return;
        if (action == 0) await Headset.SetAsync(Option.Noise, Status.Noise, (byte)(Headset.Get(Status.Noise) == 1 ? 2 : 1));
        else if (action == 1) await Equalizer.NextAsync();
        else if (action == 2)
        {
            var on = Headset.Get(Status.Spatial) is 0 or 1;
            if (on) Settings.LastSpatial = Headset.Get(Status.Spatial)!.Value;
            await Headset.SetSpatialAsync(on ? (byte)2 : Settings.LastSpatial);
            if (on) Settings.Save();
        }
        else await Headset.SetAsync(Option.Gaming, Status.Gaming, (byte)(Headset.Get(Status.Gaming) == 1 ? 0 : 1));
    }

    // A cada conexão, porque a taxa pode ter mudado junto com o codec. A saída de som às vezes aparece depois do controle.
    void CheckOutput()
    {
        var connected = Headset.State == LinkState.Connected;
        if (connected == _connected) return;
        _connected = connected;
        if (connected) _ = Task.Run(async () =>
        {
            for (var i = 0; i < 8 && Headset.State == LinkState.Connected; i++)
            {
                if (OutputFormat.Repair()) return;
                await Task.Delay(1500);
            }
            if (Headset.State == LinkState.Connected) Log.Write("saída do headset: não apareceu ou não abriu");
        });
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
        // Escondida, a janela não é redesenhada: atualiza antes de aparecer.
        _main!.Render();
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
        // Fechar no meio derrubaria a atualização do headset.
        if (Headset.State == LinkState.Updating) { ShowMain(); return; }
        _tray!.Dispose();
        Codec.Stop();
        Headset.Stop();
        Exit();
    }
}