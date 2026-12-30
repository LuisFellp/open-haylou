using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace S40;

// Fica junto do gráfico, e não na janela de ajustes, para a pessoa ver o espectro mudar na hora.
public sealed partial class SpectrumPanel : UserControl
{
    static Settings S => App.Settings;
    readonly bool _ready;

    public event Action? SyncAsked;

    public SpectrumPanel()
    {
        InitializeComponent();
        Live.IsOn = S.LiveSpectrum;
        Shape.SelectedIndex = Math.Clamp((int)S.Waves, 0, 2);
        Fall.SelectedIndex = Math.Clamp(S.WaveFall, 0, 2);
        Frames.SelectedIndex = S.WaveFrames switch { 30 => 2, 60 => 1, _ => 0 };
        Enable();
        _ready = true;
    }

    void Enable() => Sync.IsEnabled = Shape.IsEnabled = Fall.IsEnabled = Frames.IsEnabled = S.LiveSpectrum;

    void Switch_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        S.LiveSpectrum = Live.IsOn;
        S.Save();
        Enable();
    }

    // Vale no quadro seguinte.
    void Waves_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        (S.Waves, S.WaveFall, S.WaveFrames) = ((Waves)Shape.SelectedIndex, Fall.SelectedIndex, Frames.SelectedIndex switch { 1 => 60, 2 => 30, _ => 0 });
        S.Save();
    }

    void Sync_Click(object sender, RoutedEventArgs e) => SyncAsked?.Invoke();
}
