using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.Win32;

namespace S40;

// Quando um programa começa a usar um microfone, liga a transparência. Quando ele solta, devolve o modo anterior.
public sealed class CallWatch
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
    readonly DispatcherQueueTimer _timer;
    bool _busy, _inCall;

    static Settings S => App.Settings;
    static Headset H => App.Headset;

    public CallWatch(DispatcherQueue ui)
    {
        _timer = ui.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(2);
        _timer.Tick += async (_, _) => await TickAsync();
        _timer.Start();
    }

    async Task TickAsync()
    {
        if (_busy || H.State != LinkState.Connected || (!S.CallTransparency && S.BeforeCall is null)) return;
        _busy = true;
        try
        {
            var inCall = S.CallTransparency && await Task.Run(MicInUse);
            if (inCall && !_inCall)
            {
                if (H.Get(Status.Noise) is { } noise && noise != 2)
                {
                    if (!await H.SetAsync(Option.Noise, Status.Noise, 2)) return;
                    S.BeforeCall ??= noise;
                    S.Save();
                    Log.Write("microfone em uso: transparência ligada");
                }
                _inCall = true;
            }
            else if (!inCall)
            {
                _inCall = false;
                if (S.BeforeCall is not { } before) return;
                // Se a pessoa trocou o modo durante a chamada, vale a escolha dela.
                if (H.Get(Status.Noise) == 2 && !await H.SetAsync(Option.Noise, Status.Noise, before)) return;
                S.BeforeCall = null;
                S.Save();
                Log.Write("microfone livre: modo de ruído devolvido");
            }
        }
        finally { _busy = false; }
    }

    // O Windows anota quem usa o microfone para mostrar o ícone na bandeja. Fim igual a zero quer dizer "usando agora".
    public static bool MicInUse()
    {
        using var root = Registry.CurrentUser.OpenSubKey(Key);
        if (root is null) return false;
        using var desktop = root.OpenSubKey("NonPackaged");
        return Using(root, false) || (desktop is not null && Using(desktop, true));
    }

    static bool Using(RegistryKey list, bool byPath)
    {
        var boot = DateTime.UtcNow.AddMilliseconds(-Environment.TickCount64);
        foreach (var name in list.GetSubKeyNames())
        {
            using var app = list.OpenSubKey(name);
            if (app?.GetValue("LastUsedTimeStop") is not 0L || app.GetValue("LastUsedTimeStart") is not long start) continue;
            // Um programa que travou deixa a anotação aberta: só vale se for deste boot e ele ainda estiver rodando.
            if (start <= 0 || DateTime.FromFileTimeUtc(start) < boot) continue;
            if (byPath && !GameWatch.IsRunning(Path.GetFileNameWithoutExtension(name.Split('#')[^1]))) continue;
            return true;
        }
        return false;
    }
}
