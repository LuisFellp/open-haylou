using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Windows.Graphics;

namespace S40;

// O Windows não avisa quando uma janela fica toda atrás de outra. Aqui se pergunta de quem é cada ponto de uma grade sobre ela.
public static class Cover
{
    public static bool Hides(AppWindow window)
    {
        const int across = 6, down = 6, edge = 16;
        var (at, size) = (window.Position, window.Size);
        for (var y = 0; y < down; y++)
        {
            for (var x = 0; x < across; x++)
            {
                var point = new PointInt32(at.X + edge + (size.Width - 2 * edge) * x / (across - 1), at.Y + edge + (size.Height - 2 * edge) * y / (down - 1));
                var hit = WindowFromPoint(point);
                // Zero é um ponto fora da tela.
                if (hit == 0) continue;
                const uint root = 2;
                const int extendedStyle = -20, layered = 0x80000;
                var top = GetAncestor(hit, root);
                GetWindowThreadProcessId(top, out var process);
                // Uma janela em camadas pode ser transparente: na dúvida, o app conta como visível.
                if (process == Environment.ProcessId || (GetWindowLong(top, extendedStyle) & layered) != 0) return false;
            }
        }
        return true;
    }

    [DllImport("user32.dll")] static extern nint WindowFromPoint(PointInt32 point);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint window, uint which);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out int process);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(nint window, int index);
}
