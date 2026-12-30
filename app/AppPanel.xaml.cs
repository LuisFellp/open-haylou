using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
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
        Language.ItemsSource = Lang.Choices.Select(c => T(c.Name)).ToArray();
        Language.SelectedIndex = Math.Max(0, Array.FindIndex(Lang.Choices, c => c.Code == S.Language));
        ThemeBox.ItemsSource = Look.Names.Select(n => T(n)).ToArray();
        ThemeBox.SelectedIndex = (int)S.Theme;
        FillAccent();
        CoverAccent.IsOn = S.CoverAccent;
        Start.IsOn = Startup.IsOn;
        Battery.SelectedIndex = Math.Clamp(S.LowBattery / 10, 0, 3);
        for (var i = 0; i < HotKey.Actions.Length; i++) AddKey(i);
        (Update.IsOn, Usage.IsOn, Calls.IsOn) = (S.CheckUpdates, S.ShowUsage, S.CallTransparency);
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

    async void Theme_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || ThemeBox.SelectedIndex < 0) return;
        var theme = (Theme)ThemeBox.SelectedIndex;
        await Task.Yield();
        ((App)Application.Current).SetTheme(theme);
    }

    async void Accent_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || _filling || AccentBox.SelectedIndex < 0) return;
        var index = AccentBox.SelectedIndex;
        await Task.Yield();
        if (index < Accent.Choices.Length) { ((App)Application.Current).SetAccent(Accent.Choices[index].Code); return; }
        // Uma janela de diálogo não abre por cima de outra, então a cor vai num painel preso à lista.
        var picker = new ColorPicker { Color = Accent.Of(S.Accent), IsAlphaEnabled = false, IsMoreButtonVisible = false };
        var use = new Button { Content = T("Usar esta cor"), HorizontalAlignment = HorizontalAlignment.Stretch, Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
        var flyout = new Flyout { Content = new StackPanel { Spacing = 12, Children = { picker, use } } };
        use.Click += (_, _) => { ((App)Application.Current).SetAccent(Accent.Code(picker.Color)); flyout.Hide(); };
        flyout.Closed += (_, _) => FillAccent();
        flyout.ShowAt(AccentBox);
    }

    async void Language_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || Language.SelectedIndex < 0 || Lang.Choices[Language.SelectedIndex].Code == S.Language) return;
        S.Language = Lang.Choices[Language.SelectedIndex].Code;
        S.Save();
        await Task.Yield();
        ((App)Application.Current).Restart();
    }

    void Cover_Toggled(object sender, RoutedEventArgs e) { if (_ready) ((App)Application.Current).UseCover(CoverAccent.IsOn); }

    void Start_Toggled(object sender, RoutedEventArgs e) { if (_ready) Startup.IsOn = Start.IsOn; }

    void Battery_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        S.LowBattery = Battery.SelectedIndex * 10;
        S.Save();
    }

    void AddKey(int action)
    {
        var (name, hint) = HotKey.Actions[action];
        var note = new TextBlock { Text = T(hint), Style = (Style)Application.Current.Resources["Hint"], TextWrapping = TextWrapping.Wrap };
        var box = new ComboBox { Width = 184, VerticalAlignment = VerticalAlignment.Center, ItemsSource = HotKey.Choices.Select(c => T(c.Name)).ToArray(), SelectedIndex = Math.Clamp(S.GetKey(action), 0, HotKey.Choices.Length - 1) };
        AutomationProperties.SetName(box, T(name));
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex < 0) return;
            S.SetKey(action, box.SelectedIndex);
            note.Text = App.UseKey(action) ? T(hint) : T("Esta combinação já está em uso. Escolha outra.");
        };
        var row = new Grid { Style = (Style)Application.Current.Resources["Row"], ColumnDefinitions = { new(), new() { Width = GridLength.Auto } } };
        row.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = T(name) }, note } });
        Grid.SetColumn(box, 1);
        row.Children.Add(box);
        Keys.Children.Add(row);
    }

    async void Hidden_Expanding(Expander sender, ExpanderExpandingEventArgs args) => await Hidden.LoadAsync();

    void Log_Click(object sender, RoutedEventArgs e) => Log.Show();

    void Switch_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        (S.CheckUpdates, S.ShowUsage, S.CallTransparency) = (Update.IsOn, Usage.IsOn, Calls.IsOn);
        S.Save();
        ((App)Application.Current).RenderMain();
    }
}
