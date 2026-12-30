using System.Diagnostics;
using Microsoft.UI.Dispatching;

namespace S40;

// Quando um jogo da lista abre, liga o modo jogo e a curva dele. Quando fecha, devolve tudo ao que estava.
public sealed class GameWatch
{
    readonly DispatcherQueueTimer _timer;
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
            var games = S.Games.ToArray();
            var running = await Task.Run(() => games.FirstOrDefault(g => IsRunning(g.Process)));
            if (running is null) { _active = null; if (S.BeforeGame is { } b) await RestoreAsync(b); }
            else if (running.Process != _active) await EnterAsync(running);
        }
        finally { _busy = false; }
    }

    async Task EnterAsync(Game game)
    {
        // O modo jogo pode desligar o LDAC e o áudio espacial, então os três ficam anotados.
        if (S.BeforeGame is null)
        {
            S.BeforeGame = new(H.Get(Status.Gaming), H.Get(Status.Ldac), H.Get(Status.Spatial), Equalizer.Current?.Name);
            S.Save();
        }
        if (!await H.SetAsync(Option.Gaming, Status.Gaming, 1)) return;
        if (Equalizer.All.FirstOrDefault(c => c.Name == game.Curve) is { } curve) await Equalizer.ApplyAsync(curve);
        _active = game.Process;
        Log.Write("jogo aberto: modo jogo ligado");
    }

    static async Task RestoreAsync(BeforeGame b)
    {
        var ok = b.Gaming is not { } g || await H.SetAsync(Option.Gaming, Status.Gaming, g);
        if (Equalizer.All.FirstOrDefault(c => c.Name == b.Curve) is { } curve && curve != Equalizer.Current) ok &= await Equalizer.ApplyAsync(curve);
        await H.ReloadAsync();
        if (b.Spatial is { } s && H.Get(Status.Spatial) != s) ok &= await H.SetAsync(Option.Spatial, Status.Spatial, s);
        // Por último, porque religar o LDAC reinicia a conexão.
        if (b.Ldac is { } l && H.Get(Status.Ldac) != l) ok &= await H.SetAsync(Option.Ldac, Status.Ldac, l);
        if (!ok) return;
        S.BeforeGame = null;
        S.Save();
        Log.Write("jogo fechado: ajustes devolvidos");
    }

    static bool IsRunning(string name)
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
