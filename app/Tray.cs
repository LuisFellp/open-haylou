using System.Drawing;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Forms = System.Windows.Forms;

namespace S40;

public sealed class Tray : IDisposable
{
    readonly Forms.NotifyIcon _icon;
    readonly TrayWindow _window = new();
    int _shown = int.MinValue;

    public Tray(Action open, Action quit)
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(T("Abrir"), null, (_, _) => open());
        menu.Items.Add(T("Sair"), null, (_, _) => quit());
        _icon = new Forms.NotifyIcon { ContextMenuStrip = menu, Visible = false };
        _icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) _window.Toggle(); };
        _icon.MouseDoubleClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) open(); };
        _window.OpenRequested += open;
        Render();
        _icon.Visible = true;
    }

    public void RefreshColors() => _window.RefreshColors();

    public void Dress() => _window.Dress();

    public void Notify(string title, string text) => _icon.ShowBalloonTip(10_000, title, text, Forms.ToolTipIcon.None);

    public void Render()
    {
        _window.Render();
        var h = App.Headset;
        var battery = h.State == LinkState.Connected ? h.Battery : -1;
        _icon.Text = battery >= 0 ? $"{h.Name}: {battery}%" : T("Open Haylou: desconectado");
        if (battery == _shown) return;
        _shown = battery;
        var old = _icon.Icon;
        _icon.Icon = Draw(battery);
        if (old is not null) { DestroyIcon(old.Handle); old.Dispose(); }
    }

    // O próprio número da bateria é o ícone.
    static Icon Draw(int battery)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        using (var font = new Font("Segoe UI", battery == 100 ? 15 : 21, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel))
        using (var brush = new SolidBrush(LightTaskbar() ? Color.FromArgb(0x24, 0x12, 0x0A) : Color.White))
        using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.DrawString(battery >= 0 ? battery.ToString() : "--", font, brush, new RectangleF(-6, 0, 44, 33), center);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    static bool LightTaskbar() =>
        Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) is 1;

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _window.Close();
    }

    [DllImport("user32.dll")] static extern bool DestroyIcon(nint icon);
}