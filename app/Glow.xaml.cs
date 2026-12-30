using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace S40;

// Luz atrás de uma banda do gráfico. Só anda e muda de força, sem ser redesenhada: assim quase não pesa.
public sealed partial class Glow : UserControl
{
    readonly TranslateTransform _place = new();
    double _level = -1;

    public Glow()
    {
        InitializeComponent();
        RenderTransform = _place;
    }

    // follow vai de 0 a 1: quanto da distância até a altura nova é percorrida agora.
    public void Show(double level, double follow, double x, double bottom, double height)
    {
        _level = _level < 0 ? level : _level + (level - _level) * follow;
        Opacity = 0.15 + 0.85 * _level;
        (_place.X, _place.Y) = (x - Width / 2, bottom - _level * height - Height / 2);
    }
}
