using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace S40;

// Cor de destaque. Da cor escolhida saem os tons de cada tema, clareados ou escurecidos até o texto ter contraste.
public static class Accent
{
    public const string Windows = "windows";
    public static readonly Color Copper = Parse("#C4632D");
    public static readonly (string Name, string Code)[] Choices =
        [("Cobre", ""), ("Cor do Windows", Windows), ("Azul", "#2F7FD6"), ("Verde", "#2E9E5B"), ("Amarelo", "#D9A514"), ("Vermelho", "#D13F3F"), ("Rosa", "#D6498F")];

    static readonly Color DarkPage = Parse("#2C2C2C"), LightPage = Parse("#F3F3F3");

    public static Color Of(string code) => code switch
    {
        "" => Copper,
        Windows => new UISettings().GetColorValue(UIColorType.Accent),
        _ => TryParse(code) ?? Copper,
    };

    public static string Code(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    // O tom da cor no tema escuro e no claro.
    public static (Color OnDark, Color OnLight) Tones(Color color)
    {
        var (h, s, l) = Hsl(color);
        return color == Copper ? (Parse("#EE9B68"), Parse("#A34C1D"))
            : (Readable(h, s, Math.Max(l, 0.67), DarkPage, +0.02), Readable(h, s, Math.Min(l, 0.376), LightPage, -0.02));
    }

    public static Color Mix(Color a, Color b, double t)
    {
        byte Part(byte x, byte y) => (byte)Math.Round(x + (y - x) * t);
        return Color.FromArgb(255, Part(a.R, b.R), Part(a.G, b.G), Part(a.B, b.B));
    }

    // Troca a tinta dos pincéis que já estão na tela, sem recarregar o tema. Serve para os passos do meio de uma transição.
    public static void Brush(Color onDark, Color onLight)
    {
        var app = Application.Current.Resources;
        foreach (var (theme, color) in new[] { ("Default", onDark), ("Light", onLight) })
        {
            ((SolidColorBrush)((ResourceDictionary)app.ThemeDictionaries[theme])["CopperBrush"]).Color = color;
            foreach (var controls in app.MergedDictionaries)
                if (controls.ThemeDictionaries.TryGetValue(theme, out var found) && found is ResourceDictionary brushes)
                    foreach (var key in new[] { "AccentFillColorDefaultBrush", "AccentFillColorSecondaryBrush", "AccentFillColorTertiaryBrush" })
                        if (brushes.TryGetValue(key, out var brush) && brush is SolidColorBrush solid) solid.Color = color;
        }
    }

    public static void Apply(Color color)
    {
        var app = Application.Current.Resources;
        var (h, s, l) = Hsl(color);
        // O cobre tem tons escolhidos à mão. Uma cor já mais clara que o necessário no tema escuro (ou mais escura no claro) fica como a pessoa escolheu.
        var copper = color == Copper;
        var (onDark, onLight) = Tones(color);
        app["SystemAccentColor"] = color;
        app["SystemAccentColorLight1"] = copper ? Parse("#D97B45") : FromHsl(h, s, 0.56);
        app["SystemAccentColorLight2"] = onDark;
        app["SystemAccentColorLight3"] = copper ? Parse("#F7BE99") : FromHsl(h, s, Math.Min(Hsl(onDark).L + 0.11, 0.94));
        app["SystemAccentColorDark1"] = onLight;
        app["SystemAccentColorDark2"] = copper ? Parse("#853B14") : FromHsl(h, s, Hsl(onLight).L * 0.8);
        app["SystemAccentColorDark3"] = copper ? Parse("#632A0C") : FromHsl(h, s, Hsl(onLight).L * 0.58);
        Theme("Default", onDark, copper ? Parse("#24120A") : FromHsl(h, Math.Min(s, 0.5), 0.09), copper ? Parse("#2A2320") : FromHsl(h, Math.Min(s, 0.13), 0.145), copper ? Parse("#332B27") : FromHsl(h, Math.Min(s, 0.13), 0.18));
        Theme("Light", onLight, Parse("#FFFFFF"), copper ? Parse("#FFF8F4") : FromHsl(h, Math.Min(s, 0.8), 0.98), copper ? Parse("#F6EEE9") : FromHsl(h, Math.Min(s, 0.4), 0.94));

        Brush(onDark, onLight);

        void Theme(string key, Color main, Color text, Color bar, Color barSolid)
        {
            var theme = (ResourceDictionary)app.ThemeDictionaries[key];
            theme["CopperColor"] = main;
            theme["CopperClearColor"] = Color.FromArgb(0, main.R, main.G, main.B);
            theme["CopperMidColor"] = Color.FromArgb(0x66, main.R, main.G, main.B);
            theme["CopperLowColor"] = Color.FromArgb(0x1C, main.R, main.G, main.B);
            ((SolidColorBrush)theme["OnCopperBrush"]).Color = text;
            var acrylic = (AcrylicBrush)theme["BarBrush"];
            (acrylic.TintColor, acrylic.FallbackColor) = (bar, barSolid);
        }
    }

    // Trocar o tema e voltar faz a janela aberta reler as cores.
    public static void Refresh(FrameworkElement root)
    {
        var theme = root.RequestedTheme;
        root.RequestedTheme = root.ActualTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
        root.RequestedTheme = theme;
    }

    static Color Readable(double h, double s, double l, Color page, double step)
    {
        var c = FromHsl(h, s, l);
        while (Contrast(c, page) < 4.5 && l is > 0.05 and < 0.95) c = FromHsl(h, s, l += step);
        return c;
    }

    public static double Contrast(Color a, Color b)
    {
        double Light(Color c)
        {
            static double Part(byte v) => v / 255.0 <= 0.04045 ? v / 255.0 / 12.92 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
            return 0.2126 * Part(c.R) + 0.7152 * Part(c.G) + 0.0722 * Part(c.B);
        }
        double x = Light(a), y = Light(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    static (double H, double S, double L) Hsl(Color c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min, l = (max + min) / 2;
        if (d == 0) return (0, 0, l);
        var h = max == r ? (g - b) / d % 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
        return ((h * 60 + 360) % 360, d / (1 - Math.Abs(2 * l - 1)), l);
    }

    static Color FromHsl(double h, double s, double l)
    {
        byte Part(double n)
        {
            var k = (n + h / 30) % 12;
            return (byte)Math.Round(255 * (l - s * Math.Min(l, 1 - l) * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1))));
        }
        return Color.FromArgb(255, Part(0), Part(8), Part(4));
    }

    static Color Parse(string hex) => TryParse(hex)!.Value;

    static Color? TryParse(string hex) => hex.Length == 7 && hex[0] == '#' && uint.TryParse(hex.AsSpan(1), System.Globalization.NumberStyles.HexNumber, null, out var v)
        ? Color.FromArgb(255, (byte)(v >> 16), (byte)(v >> 8), (byte)v) : null;
}
