using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Hosting;

namespace S40;

// Luz atrás de uma banda do gráfico. Só anda e muda de força, sem ser redesenhada: assim quase não pesa.
public sealed partial class Glow : UserControl
{
    readonly Visual _visual;
    double _level = -1;

    public Glow()
    {
        InitializeComponent();
        // Mexer no visual, e não no elemento, poupa ao XAML uma passada inteira por quadro.
        ElementCompositionPreview.SetIsTranslationEnabled(this, true);
        _visual = ElementCompositionPreview.GetElementVisual(this);
    }

    public void Tint(Windows.UI.Color color)
    {
        foreach (var stop in Light.GradientStops) stop.Color = Windows.UI.Color.FromArgb(stop.Color.A, color.R, color.G, color.B);
    }

    // follow vai de 0 a 1: quanto da distância até a altura nova é percorrida agora.
    public void Show(double level, double follow, double x, double bottom, double height)
    {
        _level = _level < 0 ? level : _level + (level - _level) * follow;
        _visual.Opacity = (float)(0.15 + 0.85 * _level);
        _visual.Properties.InsertVector3("Translation", new((float)(x - Width / 2), (float)(bottom - _level * height - Height / 2), 0));
    }
}
