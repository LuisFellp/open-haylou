namespace S40;

// Junta as curvas do app com as que a pessoa salvou, e sabe qual está no headset.
public static class Equalizer
{
    static Settings S => App.Settings;

    public static EqChoice[] All => [.. Eq.Choices, .. S.Curves.Select(c => new EqChoice(c.Name, Saved: true))];

    public static EqChoice? Current => App.Headset.EqPreset is { } p
        ? Eq.Choices.FirstOrDefault(c => c.Preset == p)
        : All.FirstOrDefault(c => c.Preset is null && c.Name == S.LastCurve);

    public static double[] Gains(EqChoice c) => S.Curves.FirstOrDefault(s => c.Saved && s.Name == c.Name)?.Gains ?? S.CustomGains;

    public static double Q(EqChoice c) => S.Curves.FirstOrDefault(s => c.Saved && s.Name == c.Name)?.Q ?? Eq.DefaultQ;

    // Atalho de teclado: roda entre as curvas da pessoa. Sem nenhuma, entre todas.
    public static async Task NextAsync()
    {
        var saved = All.Where(c => c.Saved).ToArray();
        var list = saved.Length > 1 ? saved : saved.Length == 1 ? [saved[0], Eq.Flat] : All;
        await ApplyAsync(list[(Array.IndexOf(list, Current) + 1) % list.Length]);
    }

    public static async Task<bool> ApplyAsync(EqChoice c)
    {
        if (c.Preset is { } preset) return await App.Headset.SetEqPresetAsync(preset);
        var before = S.LastCurve;
        S.LastCurve = c.Name;
        var ok = await App.Headset.SendCurveAsync(c.Curve ?? Eq.CustomCurve(Gains(c), Q(c)));
        if (!ok) S.LastCurve = before;
        S.Save();
        return ok;
    }
}
