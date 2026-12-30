using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace S40;

public sealed partial class AppPanel : UserControl
{
    static Settings S => App.Settings;
    readonly bool _ready;
    bool _filling;

    public AppPanel()
    {
        InitializeComponent();
        Key.ItemsSource = HotKey.Choices.Select(c => T(c.Name)).ToArray();
        Language.ItemsSource = Lang.Choices.Select(c => T(c.Name)).ToArray();
        Language.SelectedIndex = Math.Max(0, Array.FindIndex(Lang.Choices, c => c.Code == S.Language));
        FillAccent();
        Start.IsOn = Startup.IsOn;
        Battery.SelectedIndex = Math.Clamp(S.LowBattery / 10, 0, 3);
        Key.SelectedIndex = Math.Clamp(S.NoiseKey, 0, HotKey.Choices.Length - 1);
        Update.IsOn = S.CheckUpdates;
        ShowKey(true);
        _ready = true;
    }

    void FillAccent()
    {
        _filling = true;
        var known = Array.FindIndex(Accent.Choices, c => c.Code == S.Accent);
        AccentBox.Items.Clear();
        foreach (var (name, code) in Accent.Choices) AccentBox.Items.Add(Item(T(name), Accent.Of(code)));
        AccentBox.Items.Add(Item(T("Outra cor"), known < 0 ? Accent.Of(S.Accent) : null));
        AccentBox.SelectedIndex = known < 0 ? Accent.Choices.Length : known;
        _filling = false;

        static ComboBoxItem Item(string name, Windows.UI.Color? color)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            if (color is { } c) content.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 12, Height = 12, Fill = new Microsoft.UI.Xaml.Media.SolidColorBrush(c) });
            content.Children.Add(new TextBlock { Text = name });
            var item = new ComboBoxItem { Content = content };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(item, name);
            return item;
        }
    }

    async void Accent_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || _filling || AccentBox.SelectedIndex < 0) return;
        var index = AccentBox.SelectedIndex;
        await Task.Yield();
        if (index < Accent.Choices.Length) { ((App)Application.Current).SetAccent(Accent.Choices[index].Code); return; }
        var picker = new ColorPicker { Color = Accent.Of(S.Accent), IsAlphaEnabled = false, IsMoreButtonVisible = false };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot, Title = T("Cor de destaque"), Content = new ScrollViewer { Content = picker },
            PrimaryButtonText = T("Usar esta cor"), CloseButtonText = T("Cancelar"), DefaultButton = ContentDialogButton.Primary,
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary) ((App)Application.Current).SetAccent(Accent.Code(picker.Color));
        FillAccent();
    }

    async void Language_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || Language.SelectedIndex < 0 || Lang.Choices[Language.SelectedIndex].Code == S.Language) return;
        S.Language = Lang.Choices[Language.SelectedIndex].Code;
        S.Save();
        await Task.Yield();
        ((App)Application.Current).Restart();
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
        ? T("Alterna entre ANC e transparência em qualquer programa.")
        : T("Outro programa já usa esta combinação. Escolha outra.");

    void Update_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        S.CheckUpdates = Update.IsOn;
        S.Save();
    }
}
