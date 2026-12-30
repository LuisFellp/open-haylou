using System.Diagnostics;
using Microsoft.UI.Dispatching;

namespace S40;

// Quando um programa da lista abre, aplica o perfil dele. Quando fecha, devolve tudo ao que estava.
public sealed class GameWatch
{
    readonly DispatcherQueueTimer _timer;
    // Do mais antigo ao mais novo: com dois abertos, vale o que abriu por último.
    readonly List<string> _open = [];
    string? _active;
    bool _busy;

    static Settings S => App.Settings;
    static Headset H => App.Headset;

    public GameWatch(DispatcherQueue ui)
    {
        _timer = ui.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(5);
        _timer.Tick += async (_, _) => await TickAsync();
        _timer.Start();
    }

    async Task TickAsync()
    {
        if (_busy || H.State != LinkState.Connected || (S.Games.Count == 0 && S.BeforeGame is null)) return;
        _busy = true;
        try
        {
            var names = S.Games.Select(g => g.Process).ToArray();
            var running = await Task.Run(() => names.Where(IsRunning).ToArray());
            _open.RemoveAll(o => !running.Contains(o));
            _open.AddRange(running.Where(r => !_open.Contains(r)));
            var top = _open.Count > 0 ? S.Games.FirstOrDefault(g => g.Process == _open[^1]) : null;
            if (top is null || (_active is not null && top.Process != _active))
            {
                if (S.BeforeGame is { } before && !await RestoreAsync(before)) return;
                _active = null;
            }
            if (top is not null && top.Process != _active) await EnterAsync(top);
        }
        finally { _busy = false; }
    }

    // O perfil mudou na tela: aplica de novo na próxima volta.
    public void Forget() => _active = "";

    async Task EnterAsync(Game game)
    {
        if (S.BeforeGame is null)
        {
            // O modo jogo pode desligar o LDAC e o áudio espacial, então eles ficam sempre anotados.
            S.BeforeGame = new(H.Get(Status.Gaming), H.Get(Status.Ldac), H.Get(Status.Spatial), Equalizer.Current?.Name, H.Get(Status.Noise), H.Get(Status.Scene));
            S.Save();
        }
        if (game.Gaming && H.Get(Status.Gaming) != 1 && !await H.SetAsync(Option.Gaming, Status.Gaming, 1)) return;
        if (game.Noise is { } noise) await H.SetAsync(Option.Noise, Status.Noise, noise);
        if (game.Spatial is { } spatial && H.Get(Status.Spatial) != spatial) await H.SetSpatialAsync(spatial);
        if (game.Scene is { } scene && game.Spatial is not 2) await H.SetAsync(Option.Scene, Status.Scene, scene);
        if (Equalizer.All.FirstOrDefault(c => c.Name == game.Curve) is { } curve) await Equalizer.ApplyAsync(curve);
        _active = game.Process;
        Log.Write("programa da lista aberto: perfil aplicado");
    }

    static async Task<bool> RestoreAsync(BeforeGame b)
    {
        var ok = b.Gaming is not { } g || H.Get(Status.Gaming) == g || await H.SetAsync(Option.Gaming, Status.Gaming, g);
        if (Equalizer.All.FirstOrDefault(c => c.Name == b.Curve) is { } curve && curve != Equalizer.Current) ok &= await Equalizer.ApplyAsync(curve);
        await H.ReloadAsync();
        if (b.Noise is { } n && H.Get(Status.Noise) != n) ok &= await H.SetAsync(Option.Noise, Status.Noise, n);
        if (b.Scene is { } c && H.Get(Status.Scene) != c) ok &= await H.SetAsync(Option.Scene, Status.Scene, c);
        if (b.Spatial is { } s && H.Get(Status.Spatial) != s) ok &= await H.SetAsync(Option.Spatial, Status.Spatial, s);
        // Por último, porque religar o LDAC reinicia a conexão.
        if (b.Ldac is { } l && H.Get(Status.Ldac) != l) ok &= await H.SetAsync(Option.Ldac, Status.Ldac, l);
        if (!ok) return false;
        S.BeforeGame = null;
        S.Save();
        Log.Write("programa da lista fechado: ajustes devolvidos");
        return true;
    }

    public static bool IsRunning(string name)
    {
        var found = Process.GetProcessesByName(name);
        foreach (var p in found) p.Dispose();
        return found.Length > 0;
    }

    // Programas com janela aberta, para escolher na lista.
    public static List<string> OpenApps()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try { if (p.MainWindowHandle != 0 && p.Id != Environment.ProcessId) names.Add(p.ProcessName); }
                catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            }
        }
        return [.. names];
    }
}
