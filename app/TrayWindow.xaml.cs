using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace S40;

public sealed partial class TrayWindow : Window
{
    DateTime _hiddenAt;

    public event Action? OpenRequested;

    public TrayWindow()
    {
        InitializeComponent();
        var p = OverlappedPresenter.Create();
        p.SetBorderAndTitleBar(true, false);
        p.IsResizable = p.IsMaximizable = p.IsMinimizable = false;
        p.IsAlwaysOnTop = true;
        AppWindow.SetPresenter(p);
        AppWindow.IsShownInSwitchers = false;
        Dress();
        Activated += (_, e) =>
        {
            if (e.WindowActivationState != WindowActivationState.Deactivated) return;
            AppWindow.Hide();
            _hiddenAt = DateTime.UtcNow;
        };
        Root.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Escape) AppWindow.Hide(); };
    }

    public void RefreshColors() => Accent.Refresh(Root);

    public void Dress() => Look.Dress(this, Root);

    public void Toggle()
    {
        // O clique no ícone tira o foco e esconde a janela antes de chegar aqui.
        if ((DateTime.UtcNow - _hiddenAt).TotalMilliseconds < 300) return;
        GetCursorPos(out var c);
        var area = DisplayArea.GetFromPoint(new PointInt32(c.X, c.Y), DisplayAreaFallback.Nearest).WorkArea;
        var scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        int w = (int)(440 * scale), h = (int)(188 * scale), gap = (int)(12 * scale);
        var x = Math.Clamp(c.X - w / 2, area.X + gap, area.X + area.Width - w - gap);
        var y = c.Y < area.Y + area.Height / 2 ? area.Y + gap : area.Y + area.Height - h - gap;
        AppWindow.MoveAndResize(new RectInt32(x, y, w, h));
        Render();
        AppWindow.Show();
        Activate();
        SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
    }

    public void Render()
    {
        var h = App.Headset;
        var on = h.State == LinkState.Connected;
        NameText.Text = on ? h.Name : T("Headset desconectado");
        BatteryText.Text = on && h.Battery >= 0 ? h.Battery + "%" : "";
        Bar.IsEnabled = on;
        Bar.Show(on ? h.Get(Status.Noise) : null);
    }

    async void Bar_Picked(byte mode)
    {
        await App.Headset.SetAsync(Option.Noise, Status.Noise, mode);
        Render();
    }

    void Open_Click(object sender, RoutedEventArgs e)
    {
        AppWindow.Hide();
        OpenRequested?.Invoke();
    }

    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(nint h);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    struct Point { public int X, Y; }
}