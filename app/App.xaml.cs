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
            show.Set();
            Exit();
            return;
        }

        var ui = DispatcherQueue.GetForCurrentThread();
        _main = new MainWindow();
        _tray = new Tray(ShowMain, Quit);
        ThreadPool.RegisterWaitForSingleObject(show, (_, _) => ui.TryEnqueue(ShowMain), null, -1, false);
        Headset.Changed += () => ui.TryEnqueue(() => { _main.Render(); _tray.Render(); });
        Codec.Changed += () => ui.TryEnqueue(_main.RenderCodec);
        _main.Activate();
        Headset.Start();
    }

    void ShowMain()
    {
        _main!.AppWindow.Show();
        _main.Activate();
    }

    void Quit()
    {
        _tray!.Dispose();
        Codec.Stop();
        Headset.Stop();
        Exit();
    }
}