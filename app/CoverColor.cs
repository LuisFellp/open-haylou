using Windows.Graphics.Imaging;
using Windows.UI;

namespace S40;

// Cor que mais aparece na capa. A conta usa uma miniatura de 32 x 32 e só roda quando a capa muda.
public static class CoverColor
{
    public static async Task<Color> FromAsync(byte[] image)
    {
        const uint side = 32;
        using var memory = new MemoryStream(image);
        var decoder = await BitmapDecoder.CreateAsync(memory.AsRandomAccessStream());
        var small = new BitmapTransform { ScaledWidth = side, ScaledHeight = side, InterpolationMode = BitmapInterpolationMode.Fant };
        var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, small, ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.ColorManageToSRgb);
        return Pick(data.DetachPixelData());
    }

    static Color Pick(byte[] pixels)
    {
        const int slices = 24;
        // Por fatia do círculo de cores: peso e soma ponderada de vermelho, verde e azul.
        var sums = new double[slices, 4];
        double colored = 0;
        for (var i = 0; i < pixels.Length; i += 4)
        {
            double b = pixels[i], g = pixels[i + 1], r = pixels[i + 2], max = Math.Max(r, Math.Max(g, b)), strength = max - Math.Min(r, Math.Min(g, b));
            // Preto, branco e cinza não têm cor para dar: são fundo, letra ou tarja de vídeo.
            if (strength < 30) continue;
            colored++;
            var hue = max == r ? (g - b) / strength + 6 : max == g ? (b - r) / strength + 2 : (r - g) / strength + 4;
            var slice = (int)(hue % 6 * slices / 6) % slices;
            foreach (var (part, value) in new[] { (0, 1.0), (1, r), (2, g), (3, b) }) sums[slice, part] += value * strength;
        }
        // Capa em preto e branco: o destaque também fica sem cor.
        if (colored < pixels.Length / 4 * 0.03) return Color.FromArgb(255, 0xD8, 0xD8, 0xD8);
        double Near(int slice, int part) => sums[(slice + slices - 1) % slices, part] + sums[slice, part] + sums[(slice + 1) % slices, part];
        var best = Enumerable.Range(0, slices).MaxBy(s => Near(s, 0));
        byte Mean(int part) => (byte)Math.Round(Near(best, part) / Near(best, 0));
        return Color.FromArgb(255, Mean(1), Mean(2), Mean(3));
    }
}
