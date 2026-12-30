using System.Globalization;
using System.Text.RegularExpressions;

namespace S40;

// Curvas em texto, no formato do Equalizer APO. O AutoEq publica nos mesmos dois formatos.
public static partial class EqFile
{
    // Um filtro por faixa, com o mesmo Q que vai para o headset: outro programa reproduz o mesmo som, e a volta devolve os mesmos pontos.
    public static string Export(string name, double[] gains, double q)
    {
        var top = Math.Max(0, Response(gains, q).Max());
        return string.Create(CultureInfo.InvariantCulture, $"# {name}\r\nPreamp: {-top:0.0} dB\r\n")
            + string.Concat(Eq.Frequencies.Select((f, i) => string.Create(CultureInfo.InvariantCulture, $"Filter {i + 1}: ON PK Fc {f} Hz Gain {gains[i]:0.0} dB Q {q:0.00}\r\n")));
    }

    // Curva pronta: aqui os números são a resposta final, que é o que GraphicEQ descreve.
    public static string ExportResponse(string name, double[] response) =>
        $"# {name}\r\nGraphicEQ: " + string.Join("; ", Eq.Frequencies.Select((f, i) => string.Create(CultureInfo.InvariantCulture, $"{f} {response[i]:0.0}"))) + "\r\n";

    // Nulo se o texto não tem curva. Fitted avisa que os pontos passavam do limite do headset.
    public static (double[] Gains, double Q, bool Fitted)? Import(string text)
    {
        if (Bands(text) is { } same) return ([.. same.Gains.Select(Round)], same.Q, same.Gains.Any(g => Math.Abs(g) > Eq.MaxGain));
        var target = Graphic(text) ?? Parametric(text);
        if (target is null || target.Any(g => !double.IsFinite(g))) return null;
        var gains = Solve(target, double.MaxValue);
        var fitted = gains.Any(g => Math.Abs(g) > Eq.MaxGain);
        if (fitted)
        {
            // Centralizar antes de limitar mantém o desenho: o AutoEq, por exemplo, deixa tudo abaixo de zero.
            var middle = (target.Max() + target.Min()) / 2;
            gains = Solve([.. target.Select(t => t - middle)], Eq.MaxGain);
        }
        return ([.. gains.Select(Round)], Eq.DefaultQ, fitted);
    }

    static double Round(double g) => Math.Clamp(Math.Round(g * 2, MidpointRounding.AwayFromZero) / 2, -Eq.MaxGain, Eq.MaxGain);

    // Arquivo com as mesmas dez faixas do app: os valores entram como estão, sem somar os vizinhos.
    static (double[] Gains, double Q)? Bands(string text)
    {
        var filters = Filter().Matches(text);
        if (GraphicLine().IsMatch(text) || filters.Count != Eq.Frequencies.Length) return null;
        var gains = new double[filters.Count];
        double? q = null;
        for (var i = 0; i < gains.Length; i++)
        {
            var m = filters[i].Groups;
            var own = m[4].Success ? Number(m[4]) : 0;
            if (char.ToUpperInvariant(m[1].Value[0]) != 'P' || Math.Abs(Number(m[2]) / Eq.Frequencies[i] - 1) > 0.03 || own is < 0.3 or > 5 || (q is { } first && first != own)) return null;
            (gains[i], q) = (Number(m[3]), own);
        }
        return (gains, q!.Value);
    }

    static double[] Response(double[] gains, double q) =>
        [.. Eq.Frequencies.Select(at => gains.Select((g, i) => Eq.Biquad(1, g, Eq.Frequencies[i], q, at)).Sum())];

    // Os filtros vizinhos do headset se sobrepõem. Acha os pontos que, somados, dão a resposta pedida.
    static double[] Solve(double[] target, double limit)
    {
        var gains = new double[target.Length];
        for (var step = 0; step < 300; step++)
        {
            var now = Response(gains, Eq.DefaultQ);
            for (var i = 0; i < gains.Length; i++) gains[i] = Math.Clamp(gains[i] + 0.5 * (target[i] - now[i]), -limit, limit);
        }
        return gains;
    }

    static double[]? Graphic(string text)
    {
        var line = GraphicLine().Match(text);
        if (!line.Success) return null;
        var points = Pair().Matches(line.Groups[1].Value).Select(m => (F: Number(m.Groups[1]), G: Number(m.Groups[2]))).Where(p => p.F > 0).OrderBy(p => p.F).ToArray();
        if (points.Length < 2) return null;
        return [.. Eq.Frequencies.Select(f =>
        {
            var next = Array.FindIndex(points, p => p.F >= f);
            if (next < 0) return points[^1].G;
            if (next == 0) return points[0].G;
            var (a, b) = (points[next - 1], points[next]);
            return b.F == a.F ? b.G : a.G + (b.G - a.G) * Math.Log(f / a.F) / Math.Log(b.F / a.F);
        })];
    }

    static double[]? Parametric(string text)
    {
        var filters = Filter().Matches(text);
        if (filters.Count == 0) return null;
        var gains = new double[Eq.Frequencies.Length];
        foreach (Match m in filters)
        {
            var type = m.Groups[1].Value.ToUpperInvariant()[0] switch { 'L' => 0, 'H' => 2, _ => 1 };
            double frequency = Number(m.Groups[2]), q = m.Groups[4].Success ? Number(m.Groups[4]) : 0.7;
            if (frequency <= 0 || q <= 0) continue;
            for (var i = 0; i < gains.Length; i++) gains[i] += Eq.Biquad(type, Number(m.Groups[3]), frequency, q, Eq.Frequencies[i]);
        }
        return gains;
    }

    static double Number(Group g) => double.Parse(g.Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^\s*GraphicEQ:([^\r\n]*)", RegexOptions.IgnoreCase | RegexOptions.Multiline)] private static partial Regex GraphicLine();
    [GeneratedRegex(@"(\d+(?:\.\d+)?)\s+([+-]?\d+(?:\.\d+)?)\s*(?:;|$)")] private static partial Regex Pair();
    [GeneratedRegex(@"^\s*Filter[^:\r\n]*:\s*ON\s+(PK|PEQ|LSC|LS|HSC|HS)\b[^\r\n]*?\bFc\s+(\d+(?:\.\d+)?)\s*Hz\s+Gain\s+([+-]?\d+(?:\.\d+)?)\s*dB(?:\s+Q\s+(\d+(?:\.\d+)?))?", RegexOptions.IgnoreCase | RegexOptions.Multiline)] private static partial Regex Filter();
}
