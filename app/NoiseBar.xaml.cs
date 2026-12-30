using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace S40;

public sealed partial class NoiseBar : UserControl
{
    static readonly Windows.UI.ViewManagement.UISettings Ui = new();
    int _index = -1;

    public event Action<byte>? Picked;

    public NoiseBar() => InitializeComponent();

    RadioButton[] Segments => [Off, Anc, Adaptive, Open];

    public void Show(byte? mode)
    {
        var index = Array.FindIndex(Segments, s => mode is { } m && (string)s.Tag == m.ToString());
        for (var i = 0; i < 4; i++) Segments[i].IsChecked = i == index;
        Move(index, animate: _index >= 0);
    }

    void Segment_Click(object sender, RoutedEventArgs e)
    {
        var picked = (RadioButton)sender;
        Move(Array.IndexOf(Segments, picked), animate: true);
        Picked?.Invoke(byte.Parse((string)picked.Tag));
    }

    void Track_SizeChanged(object sender, SizeChangedEventArgs e) => Move(_index, animate: false);

    void Move(int index, bool animate)
    {
        var moved = index != _index;
        _index = index;
        Marker.Opacity = index < 0 ? 0 : 1;
        if (index < 0) return;
        var width = Track.ActualWidth / 4;
        Marker.Width = width;
        if (!moved && animate) return;
        if (!animate || !Ui.AnimationsEnabled) { Slide(width * index, 0); return; }
        Slide(width * index, 220);
    }

    void Slide(double to, int ms)
    {
        var a = new DoubleAnimation { To = to, Duration = TimeSpan.FromMilliseconds(ms), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        Storyboard.SetTarget(a, MarkerShift);
        Storyboard.SetTargetProperty(a, "X");
        new Storyboard { Children = { a } }.Begin();
    }
}