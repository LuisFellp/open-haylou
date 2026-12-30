using Microsoft.UI.Dispatching;

namespace S40;

// Tempo conectado a este PC desde a última carga. O headset só informa a bateria de 10 em 10%, então não dá para prever quanto falta.
public sealed class UsageClock
{
    static Settings S => App.Settings;
    static Headset H => App.Headset;
    readonly DispatcherQueueTimer _timer;

    public UsageClock(DispatcherQueue ui)
    {
        _timer = ui.CreateTimer();
        _timer.Interval = TimeSpan.FromMinutes(1);
        _timer.Tick += (_, _) => { if (H.State == LinkState.Connected) Add(H.Battery, 1); };
        _timer.Start();
    }

    // Um degrau sozinho pode ser só a leitura oscilando; carga de verdade sobe dois ou chega a 100.
    public static void Add(int battery, int minutes)
    {
        if (battery < 0) return;
        if (S.LastBattery >= 0 && battery > S.LastBattery && (battery >= S.LastBattery + 20 || battery == 100)) S.UsageMinutes = 0;
        else if (S.UsageMinutes >= 0) S.UsageMinutes += minutes;
        if (battery == S.LastBattery && S.UsageMinutes % 5 != 0) return;
        S.LastBattery = battery;
        S.Save();
    }

    // Vazio até o app ver uma carga: antes disso não se sabe quando ela foi.
    public static string Text => !S.ShowUsage || S.UsageMinutes < 1 ? ""
        : S.UsageMinutes < 60 ? T("{0} min de uso", S.UsageMinutes) : T("{0} h de uso", S.UsageMinutes / 60);
}
