using System.Globalization;

namespace S40;

public sealed record EqChoice(string Name, byte? Preset = null, string? Curve = null, bool Saved = false)
{
    public bool IsCustom => Preset is null && Curve is null;
    // O nome em português é o que fica gravado nos ajustes. As curvas salvas pela pessoa não são traduzidas.
    public override string ToString() => Saved ? Name : T(Name);
}

public static class Eq
{
    public static readonly int[] Frequencies = [31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];
    public const double MaxGain = 6, DefaultQ = 1;

    public static readonly EqChoice Custom = new("Personalizado");

    public static readonly EqChoice Flat = new("Sem equalização", Curve: CustomCurve(new double[10]));

    public static readonly EqChoice[] Choices =
    [
        Custom,
        Flat,
        new("Padrão", 0x00),
        new("Rock", 0x02),
        new("Clássico", 0x03),
        new("Baixo", 0x06),
        new("Suave", 0x07),
        new("Acústica melhorada", Curve: "-2,-2,8,4,0,20,0.8,0,2,160,0.7,1,-7,330,0.6,1,-6,650,0.6,1,-1.5,800,1.4,1,-6,4500,3.0,1,-9,6700,1.3,1,-6,15000,0.8\n0,0,7,4,0,20,0.8,1,-4.5,200,0.7,1,-10.5,590,0.9,1,-5,4500,3.0,1,-10,6700,1.3,1,-5,15000,0.8,1,-2,900,2.0"),
        new("Suave imersiva", Curve: "-2,-2,8,4,0,20,0.8,1,-7,330,0.6,1,-6,650,0.6,1,-1.5,800,1.4,1,-7,4500,3.0,1,-11,6700,1.3,1,-7,15000,0.8,1,-4,70,0.8\n0,0,9,4,0,20,0.8,1,-4.5,200,0.7,1,-10,590,0.9,1,-7,4500,2.0,1,-12,6700,1.3,1,-6,15000,0.8,1,-3,900,2.0,1,-9,90,0.8,1,-3,30,0.8"),
        new("Melhoria de graves", Curve: "-5,-5,10,4,0,20,0.8,0,5,160,0.7,1,-7,330,0.6,1,-6,650,0.6,1,-1.5,800,1.4,1,-9,4500,1.5,1,-10,6700,1.3,1,-9,15000,0.8,1,-9,9500,1.0,1,-4,2000,0.8\n0,0,9,4,0,20,0.8,1,-4.5,200,0.7,1,-13,590,0.9,1,-10,4500,1.5,1,-14,6700,1.3,1,-13,15000,0.8,1,-3,900,2.0,1,-7,9000,1.0,1,-4.5,2000,0.8"),
        new("Vozes puras", Curve: "-3,-3,6,4,0,100,0.6,1,-4,110,0.8,1,2,2000,1.0,1,-2,750,1.8,1,-7,5500,1.8,3,0,8000,0.8\n-5,-5,6,4,0,100,0.8,1,-1.5,800,1.4,1,-6,5000,3.5,1,-3,6700,1.3,3,0,8000,0.8,1,-4,220,2.0"),
    ];

    // Desenho de enfeite: a curva destas predefinições só existe dentro do headset.
    public static double[] Sketch(byte? preset) => preset switch
    {
        0x00 => [1.5, 2.5, 2, 0.5, -0.5, 0, 1, 1.5, 2, 1],
        0x02 => [4, 4.5, 2.5, -0.5, -2, -1, 1.5, 3.5, 4, 3],
        0x03 => [3, 3, 2, 1, -1, -1, 0, 2, 3, 3.5],
        0x06 => [5, 5, 4, 2, 0, -1, -1.5, -1, -0.5, -1],
        0x07 => [0, 1, 2, 2.5, 2, 1, 0, -1, -2, -3],
        _ => [1, 1.5, 1, 0, 0.5, 1.5, 1, 0, 0.5, 1],
    };

    public static string CustomCurve(double[] gains, double q = DefaultQ)
    {
        var line = "0.0,0.0,10," + string.Concat(Frequencies.Select((f, i) =>
            string.Create(CultureInfo.InvariantCulture, $"1,{gains[i]:0.0},{f},{q:0.0#},")));
        return line + "\n" + line;
    }

    // Cada uma das dez colunas da tela vale uma oitava, com a frequência no centro.
    public static double FrequencyAt(double x) => 31.25 * Math.Pow(2, x * 10 - 0.5);

    // Resposta em dB da primeira linha da curva, sem o ganho geral.
    public static double[] Response(string curve, int points) => Response(curve, [.. Enumerable.Range(0, points).Select(i => FrequencyAt(i / (points - 1.0)))]);

    public static double[] Response(string curve, int[] frequencies) => Response(curve, [.. frequencies.Select(f => (double)f)]);

    static double[] Response(string curve, double[] at)
    {
        var v = curve.Split('\n')[0].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        var result = new double[at.Length];
        for (var band = 0; band < (int)v[2]; band++)
        {
            var (type, gain, freq, q) = ((int)v[3 + band * 4], v[4 + band * 4], v[5 + band * 4], v[6 + band * 4]);
            for (var i = 0; i < at.Length; i++) result[i] += Biquad(type, gain, freq, q, at[i]);
        }
        return result;
    }

    // Fórmulas de R. Bristow-Johnson, "Audio EQ Cookbook". Tipos na ordem do app original.
    public static double Biquad(int type, double gain, double f0, double q, double f)
    {
        const double rate = 48000;
        double a = Math.Pow(10, gain / 40), w = 2 * Math.PI * f0 / rate, c = Math.Cos(w), al = Math.Sin(w) / (2 * q), r = 2 * Math.Sqrt(a) * al;
        var (b0, b1, b2, a0, a1, a2) = type switch
        {
            0 => (a * (a + 1 - (a - 1) * c + r), 2 * a * (a - 1 - (a + 1) * c), a * (a + 1 - (a - 1) * c - r), a + 1 + (a - 1) * c + r, -2 * (a - 1 + (a + 1) * c), a + 1 + (a - 1) * c - r),
            1 => (1 + al * a, -2 * c, 1 - al * a, 1 + al / a, -2 * c, 1 - al / a),
            2 => (a * (a + 1 + (a - 1) * c + r), -2 * a * (a - 1 + (a + 1) * c), a * (a + 1 + (a - 1) * c - r), a + 1 - (a - 1) * c + r, 2 * (a - 1 - (a + 1) * c), a + 1 - (a - 1) * c - r),
            3 => ((1 - c) / 2, 1 - c, (1 - c) / 2, 1 + al, -2 * c, 1 - al),
            4 => ((1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + al, -2 * c, 1 - al),
            _ => (1.0, 0.0, 0.0, 1.0, 0.0, 0.0),
        };
        double p = 2 * Math.PI * Math.Min(f, rate / 2 * 0.99) / rate, s = Math.Pow(Math.Sin(p / 2), 2);
        double Power(double x0, double x1, double x2) => Math.Pow(x0 + x1 + x2, 2) - 4 * (x0 * x1 + 4 * x0 * x2 + x1 * x2) * s + 16 * x0 * x2 * s * s;
        return 10 * Math.Log10(Math.Max(Power(b0, b1, b2) / Power(a0, a1, a2), 1e-6));
    }

    // Linha suave que passa exatamente pelos dez pontos, sem ultrapassar os vizinhos.
    public static double[] Smooth(double[] gains, int points)
    {
        var n = gains.Length;
        var slope = new double[n];
        for (var i = 1; i < n - 1; i++)
        {
            double l = gains[i] - gains[i - 1], r = gains[i + 1] - gains[i];
            slope[i] = l * r <= 0 ? 0 : 2 * l * r / (l + r);
        }
        var result = new double[points];
        for (var i = 0; i < points; i++)
        {
            var x = Math.Clamp(i / (points - 1.0) * n - 0.5, 0, n - 1);
            var k = Math.Min((int)x, n - 2);
            double t = x - k, t2 = t * t, t3 = t2 * t;
            result[i] = (2 * t3 - 3 * t2 + 1) * gains[k] + (t3 - 2 * t2 + t) * slope[k] + (3 * t2 - 2 * t3) * gains[k + 1] + (t3 - t2) * slope[k + 1];
        }
        return result;
    }
}