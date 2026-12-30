using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace S40;

public sealed partial class AppPanel : UserControl
{
    static Settings S => App.Settings;
    readonly bool _ready;

    public AppPanel()
    {
        InitializeComponent();
        Key.ItemsSource = HotKey.Choices.Select(c => c.Name).ToArray();
        Start.IsOn = Startup.IsOn;
        Battery.SelectedIndex = Math.Clamp(S.LowBattery / 10, 0, 3);
        Key.SelectedIndex = Math.Clamp(S.NoiseKey, 0, HotKey.Choices.Length - 1);
        Update.IsOn = S.CheckUpdates;
        ShowKey(true);
        _ready = true;
    }

    void Start_Toggled(object sender, RoutedEventArgs e) { if (_ready) Startup.IsOn = Start.IsOn; }

    void Battery_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        S.LowBattery = Battery.SelectedIndex * 10;
        S.Save();
    }

    void Key_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || Key.SelectedIndex < 0) return;
        S.NoiseKey = Key.SelectedIndex;
        S.Save();
        ShowKey(App.UseNoiseKey());
    }

    void ShowKey(bool ok) => KeyNote.Text = ok
        ? "Alterna entre ANC e transparência em qualquer programa."
        : "Outro programa já usa esta combinação. Escolha outra.";

    void Update_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        S.CheckUpdates = Update.IsOn;
        S.Save();
    }
}
