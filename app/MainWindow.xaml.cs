using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace S40;

public sealed partial class MainWindow : Window
{
    const int Points = 161;
    // O centro do botão do slider não chega à borda: sobra metade do botão de cada lado.
    const double BandHeight = 240, ThumbHalf = 10;

    static Settings S => App.Settings;
    readonly Slider[] _bands = new Slider[10];
    readonly Windows.UI.ViewManagement.UISettings _ui = new();
    readonly DispatcherQueueTimer _sendEq, _sendLevel;

    double[] _from = new double[Points], _shown = new double[Points], _target = new double[Points];
    double _zero = 0.5;
    Stopwatch? _tween;
    bool _rendering;
    Windows.Graphics.SizeInt32 _fitted;
    bool _userSized, _switching, _micBusy;
    string? _bandsOf;

    static Headset H => App.Headset;

    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarArea);
        AppWindow.TitleBar.PreferredTheme = TitleBarTheme.UseDefaultAppMode;

        var scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        AppWindow.Resize(new((int)Math.Min(960 * scale, area.Width), (int)Math.Min(700 * scale, area.Height)));
        _fitted = AppWindow.Size;
        AppWindow.Changed += (_, e) => { if (e.DidSizeChange && AppWindow.IsVisible && AppWindow.Size != _fitted) _userSized = true; };
        if (AppWindow.Presenter is OverlappedPresenter p)
        {
            p.PreferredMinimumWidth = (int)(480 * scale);
            p.PreferredMinimumHeight = (int)(480 * scale);
        }
        AppWindow.Closing += (_, e) => { e.Cancel = true; AppWindow.Hide(); };
        Root.SizeChanged += (_, _) => Reflow();
#if TEMA_CLARO
        Root.RequestedTheme = ElementTheme.Light;
#endif

        _sendEq = Debounce(400, SendCustomAsync);
        _sendLevel = Debounce(250, () => Do(H.SetAncLevelAsync((int)AncLevel.Value)));

        BuildBands();
        EqBox.ItemsSource = Equalizer.All;
        Array.Fill(_shown, 0.5);
        Array.Fill(_target, 0.5);
        Render();
        RenderCodec();
    }

    DispatcherQueueTimer Debounce(int ms, Func<Task> action)
    {
        var t = DispatcherQueue.CreateTimer();
        t.Interval = TimeSpan.FromMilliseconds(ms);
        t.IsRepeating = false;
        t.Tick += async (_, _) => await action();
        return t;
    }

    void BuildBands()
    {
        for (var i = 0; i < 10; i++)
        {
            Bands.ColumnDefinitions.Add(new());
            BandLabels.ColumnDefinitions.Add(new());
            var f = Eq.Frequencies[i];
            var s = new Slider
            {
                Orientation = Orientation.Vertical, Minimum = -Eq.MaxGain, Maximum = Eq.MaxGain, StepFrequency = 0.5, SmallChange = 0.5, LargeChange = 1,
                Height = BandHeight, HorizontalAlignment = HorizontalAlignment.Center, Value = 0, ThumbToolTipValueConverter = new GainConverter(),
            };
            AutomationProperties.SetName(s, f < 1000 ? $"{f} hertz" : $"{f / 1000} quilohertz");
            s.ValueChanged += Band_ValueChanged;
            Grid.SetColumn(s, i);
            Bands.Children.Add(_bands[i] = s);
            var label = new TextBlock { Text = f < 1000 ? f.ToString() : f / 1000 + "k", HorizontalAlignment = HorizontalAlignment.Center, Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"] };
            Grid.SetColumn(label, i);
            BandLabels.Children.Add(label);
        }
    }

    public void Render()
    {
        var on = H.State == LinkState.Connected;
        Online.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        Offline.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        if (!on) { RenderOffline(); return; }

        _rendering = true;
        NameText.Text = H.Name;
        AutomationProperties.SetName(RenameButton, "Renomear " + H.Name);
        BatteryText.Text = H.Battery >= 0 ? $"{H.Battery}% de bateria" : "";
        var noise = H.Get(Status.Noise);
        Bar.Show(noise);
        // Desativar em vez de esconder: a tela não pula quando o modo muda.
        AncLevel.IsEnabled = Wind.IsEnabled = noise == 1;
        AncNote.Visibility = WindNote.Visibility = noise == 1 ? Visibility.Collapsed : Visibility.Visible;
        if (!_sendLevel.IsRunning) AncLevel.Value = Math.Clamp(H.AncLevel, 1, 3);
        Wind.IsOn = H.Get(Status.Wind) == 1;
        Spatial.SelectedIndex = Index(Status.Spatial, 3);
        Scene.SelectedIndex = Index(Status.Scene, 2);
        Scene.IsEnabled = H.Get(Status.Spatial) is 0 or 1;
        SceneNote.Visibility = Scene.IsEnabled ? Visibility.Collapsed : Visibility.Visible;
        Gaming.IsOn = H.Get(Status.Gaming) == 1;
        Ldac.IsOn = H.Get(Status.Ldac) == 1;
        Multipoint.IsOn = H.Get(Status.Multipoint) == 1;
        RenderGames();
        RenderMic();
        if (!_sendEq.IsRunning) EqBox.SelectedItem = Equalizer.Current;
        _rendering = false;
        ShowCurve(animate: true);
    }

    public void RenderCodec()
    {
        var m = App.Codec;
        var sbc = CodecSwitch.SbcOnly;
        CodecChoice.IsEnabled = !_switching;
        if (!_switching) CodecChoice.SelectedIndex = sbc ? 1 : 0;
        CodecChoiceNote.Text = _switching
            ? "Trocando. O Bluetooth volta em alguns segundos."
            : "Vale para todos os fones do PC. Trocar reinicia o Bluetooth.";
        var running = m.State is MeterState.Asking or MeterState.Listening;
        CodecButton.Content = running ? "Parar" : "Medir";
        CodecRate.Text = m.Reading is { BitsPerSecond: > 0 } r ? $"{r.Format?.Codec} {r.BitsPerSecond / 1000.0:0} kbps".Trim() : "";
        CodecNote.Text = m.State switch
        {
            MeterState.Asking => "Confirme na janela do Windows.",
            MeterState.Listening when m.Reading is { Format: { } f } =>
                $"{f.Hz / 1000.0:0.#} kHz, {(f.Channels == 1 ? "mono" : "estéreo")}. Média de 3 segundos.",
            MeterState.Listening when m.Reading is not null => "Há som passando, mas não dá para identificar o codec.",
            MeterState.Listening when sbc => "SBC não tem leitura: quem codifica é o chip Bluetooth.",
            MeterState.Listening => "Nada tocando. Chamadas não aparecem aqui.",
            MeterState.Denied => "Sem a permissão de administrador não dá para medir.",
            MeterState.Failed => "A medição parou. Tente de novo.",
            _ => "Medir pede permissão de administrador.",
        };
    }

    void Codec_Click(object sender, RoutedEventArgs e)
    {
        if (App.Codec.State is MeterState.Asking or MeterState.Listening) App.Codec.Stop();
        else App.Codec.Start();
    }

    async void CodecChoice_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var sbc = CodecChoice.SelectedIndex == 1;
        if (_switching || CodecChoice.SelectedIndex < 0 || sbc == CodecSwitch.SbcOnly) return;
        _switching = true;
        // Desativar a lista antes de a seleção terminar faz a automação do Windows (leitor de tela) receber um erro.
        await Task.Yield();
        RenderCodec();
        var result = await CodecSwitch.ChangeAsync(sbc);
        _switching = false;
        RenderCodec();
        if (result == ElevatedResult.Denied) Say(InfoBarSeverity.Warning, "Codec não trocado. O Windows só permite essa mudança com permissão de administrador.");
        if (result == ElevatedResult.Failed) Say(InfoBarSeverity.Error, "Não foi possível trocar o codec. Veja se o Bluetooth do PC está ligado e tente de novo.");
    }

    static int Index(Status s, int count) => H.Get(s) is { } v && v < count ? v : -1;

    void RenderOffline()
    {
        OfflineBusy.Visibility = H.State == LinkState.Searching ? Visibility.Visible : Visibility.Collapsed;
        RetryButton.Visibility = H.State == LinkState.Searching ? Visibility.Collapsed : Visibility.Visible;
        (OfflineTitle.Text, OfflineText.Text) = H.State switch
        {
            LinkState.Searching => ("Procurando o headset", "Isso leva alguns segundos."),
            LinkState.Busy => ("Outro app está usando o headset", "Ele só conversa com um app por vez. Feche o Haylou Sound e esta tela muda sozinha."),
            _ => ("Headset desconectado", "Ligue o S40 e conecte ele ao Windows pelo Bluetooth. Esta tela muda sozinha quando ele aparecer."),
        };
    }

    void ShowCurve(bool animate)
    {
        var choice = EqBox.SelectedItem as EqChoice;
        var custom = choice?.IsCustom == true;
        Bands.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        double[] db;
        double low = -Eq.MaxGain, high = Eq.MaxGain;
        SaveCurve.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        DeleteCurve.Visibility = choice?.Saved == true ? Visibility.Visible : Visibility.Collapsed;
        if (custom)
        {
            LoadBands(choice!);
            db = Eq.Smooth([.. _bands.Select(b => b.Value)], Points);
            StageNote.Text = "Arraste os pontos, ou use Tab e as setas. De -6 a +6 dB.";
        }
        else if (choice?.Curve is { } curve)
        {
            db = Eq.Response(curve, Points);
            var middle = db.Where((_, i) => Eq.FrequencyAt(i / (Points - 1.0)) is > 40 and < 16000).ToArray();
            low = Math.Min(middle.Min(), -1);
            high = Math.Max(middle.Max(), 1);
            StageNote.Text = $"Vai de {low:+0;-0;0} a {high:+0;-0;0} dB. Para mexer nos pontos, escolha Personalizado.";
        }
        else
        {
            db = Eq.Smooth(Eq.Sketch(choice?.Preset), Points);
            StageNote.Text = choice is null
                ? "Curva enviada por outro app. O desenho é ilustrativo: o headset não informa a curva real."
                : "O desenho é ilustrativo: o headset não informa a curva real desta predefinição.";
        }
        // O desenho ilustrativo não tem escala: nem linha do zero, nem frequências.
        ZeroLine.Visibility = BandLabels.Visibility = choice?.Curve is not null || custom ? Visibility.Visible : Visibility.Collapsed;
        _zero = -low / (high - low);
        var target = db.Select(v => custom ? (v - low) / (high - low) : SoftFloor((v - low) / (high - low))).ToArray();
        if (target.SequenceEqual(_target)) return;
        _target = target;
        CompositionTarget.Rendering -= Tween;
        if (!animate || !_ui.AnimationsEnabled)
        {
            _shown = [.. _target];
            Draw();
            return;
        }
        _from = [.. _shown];
        _tween = Stopwatch.StartNew();
        CompositionTarget.Rendering += Tween;
    }

    void Tween(object? sender, object e)
    {
        var t = Math.Min(_tween!.Elapsed.TotalMilliseconds / 320, 1);
        var k = 1 - Math.Pow(1 - t, 3);
        for (var i = 0; i < Points; i++) _shown[i] = _from[i] + (_target[i] - _from[i]) * k;
        Draw();
        if (t >= 1) CompositionTarget.Rendering -= Tween;
    }

    // Os extremos do grave e do agudo caem dezenas de dB: a linha encosta no fundo em curva, sem quina.
    static double SoftFloor(double v) => v >= 0.12 ? v : 0.12 * Math.Exp((v - 0.12) / 0.12);

    static double Y(double v) => BandHeight - ThumbHalf - v * (BandHeight - 2 * ThumbHalf);

    void Draw()
    {
        double w = Stage.ActualWidth, h = Stage.ActualHeight;
        if (w <= 0) return;
        Point At(int i) => new(w * i / (Points - 1), Y(_shown[i]));
        PathFigure Trace(Point start)
        {
            var line = new PolyLineSegment();
            for (var i = 0; i < Points; i++) line.Points.Add(At(i));
            return new PathFigure { StartPoint = start, Segments = { line } };
        }
        CurveLine.Data = new PathGeometry { Figures = { Trace(At(0)) } };
        var fill = Trace(new(0, h));
        ((PolyLineSegment)fill.Segments[0]).Points.Add(new(w, h));
        fill.IsClosed = true;
        CurveFill.Data = new PathGeometry { Figures = { fill } };
        CurveFill.Opacity = 0.55;
        ZeroLine.X2 = w;
        ZeroLine.Y1 = ZeroLine.Y2 = Y(_zero);
    }

    // A janela acompanha a altura do conteúdo até a pessoa escolher um tamanho.
    void Page_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_userSized || Root.XamlRoot is null || e.NewSize.Height <= 0) return;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        var extra = Page.ActualHeight + TitleBarArea.ActualHeight - Root.ActualHeight;
        var height = Math.Min(AppWindow.Size.Height + (int)Math.Ceiling(extra * Root.XamlRoot.RasterizationScale), area.Height);
        if (height == AppWindow.Size.Height) return;
        _fitted = new(AppWindow.Size.Width, height);
        var top = Math.Max(area.Y, Math.Min(AppWindow.Position.Y, area.Y + area.Height - height));
        AppWindow.MoveAndResize(new(AppWindow.Position.X, top, _fitted.Width, height));
    }

    void Stage_SizeChanged(object sender, SizeChangedEventArgs e) => Draw();

    void Reflow()
    {
        var narrow = Root.ActualWidth < 760;
        Lists.ColumnDefinitions[1].Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Lists.ColumnSpacing = narrow ? 0 : 48;
        Grid.SetColumn(SecondColumn, narrow ? 0 : 1);
        Grid.SetRow(SecondColumn, narrow ? 1 : 0);
    }

    async Task Do(Task<bool> action)
    {
        var ok = await action;
        if (ok) { if (Notice.Severity == InfoBarSeverity.Error) Notice.IsOpen = false; }
        else if (H.State == LinkState.Connected) Say(InfoBarSeverity.Error, "O headset não aceitou a mudança. Tente de novo.");
        Render();
    }

    void Say(InfoBarSeverity severity, string text)
    {
        Notice.Severity = severity;
        Notice.Message = text;
        Notice.ActionButton = null;
        Notice.IsOpen = true;
    }

    void Set(Option o, Status s, int value)
    {
        if (!_rendering && value >= 0) _ = Do(H.SetAsync(o, s, (byte)value));
    }

    async void Eq_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_rendering || EqBox.SelectedItem is not EqChoice c) return;
        _sendEq.Stop();
        if (c.Preset is not null) await Do(Equalizer.ApplyAsync(c));
        else
        {
            ShowCurve(animate: true);
            await Do(Equalizer.ApplyAsync(c));
        }
    }

    void LoadBands(EqChoice c)
    {
        if (_bandsOf == c.Name) return;
        _bandsOf = c.Name;
        var (gains, rendering) = (Equalizer.Gains(c), _rendering);
        _rendering = true;
        for (var i = 0; i < _bands.Length; i++) _bands[i].Value = gains[i];
        _rendering = rendering;
    }

    // Os pontos arrastados valem para a curva escolhida: a livre ou uma das salvas.
    async Task SendCustomAsync()
    {
        if (EqBox.SelectedItem is not EqChoice { IsCustom: true } c) return;
        double[] gains = [.. _bands.Select(b => b.Value)];
        if (S.Curves.FirstOrDefault(x => c.Saved && x.Name == c.Name) is { } saved) saved.Gains = gains;
        else S.CustomGains = gains;
        await Do(Equalizer.ApplyAsync(c));
    }

    void FillEq(EqChoice selected)
    {
        _rendering = true;
        EqBox.ItemsSource = Equalizer.All;
        EqBox.SelectedItem = selected;
        _rendering = false;
        ShowCurve(animate: true);
    }

    async void SaveCurve_Click(object sender, RoutedEventArgs e)
    {
        double[] gains = [.. _bands.Select(b => b.Value)];
        var box = new TextBox { MaxLength = 24, Header = "Nome da curva" };
        var dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot, Title = "Salvar curva", Content = box, IsPrimaryButtonEnabled = false,
            PrimaryButtonText = "Salvar curva", CloseButtonText = "Cancelar", DefaultButton = ContentDialogButton.Primary,
        };
        box.TextChanged += (_, _) =>
        {
            var name = box.Text.Trim();
            var used = Equalizer.All.Any(c => c.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase));
            box.Description = used ? "Já existe uma curva com este nome." : "";
            dialog.IsPrimaryButtonEnabled = name.Length > 0 && !used;
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        var saved = new EqChoice(box.Text.Trim(), Saved: true);
        S.Curves.Add(new() { Name = saved.Name, Gains = gains });
        S.Save();
        FillEq(saved);
        await Do(Equalizer.ApplyAsync(saved));
    }

    async void DeleteCurve_Click(object sender, RoutedEventArgs e)
    {
        if (EqBox.SelectedItem is not EqChoice { Saved: true } c) return;
        var dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot, Title = $"Apagar a curva {c.Name}?", Content = "O som do headset passa para Personalizado.",
            PrimaryButtonText = "Apagar curva", CloseButtonText = "Cancelar", DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        _sendEq.Stop();
        S.Curves.RemoveAll(x => x.Name == c.Name);
        foreach (var g in S.Games.Where(g => g.Curve == c.Name)) g.Curve = null;
        S.Save();
        FillEq(Eq.Custom);
        await Do(Equalizer.ApplyAsync(Eq.Custom));
    }

    async void Games_Click(object sender, RoutedEventArgs e)
    {
        await GamesDialog.ShowAsync(Root.XamlRoot);
        RenderGames();
    }

    void RenderGames() => GamesNote.Text = S.Games.Count == 0 ? "Ligam o modo jogo sozinhos ao abrir." : string.Join(", ", S.Games.Select(g => g.Process)) + ".";

    void RenderMic()
    {
        var on = HandsFree.IsOn(H.Address);
        Mic.IsEnabled = !_micBusy && on is not null;
        var rendering = _rendering;
        _rendering = true;
        if (!_micBusy) Mic.IsOn = on == true;
        _rendering = rendering;
    }

    async void Mic_Toggled(object sender, RoutedEventArgs e)
    {
        if (_rendering || _micBusy) return;
        _micBusy = true;
        var on = Mic.IsOn;
        await Task.Yield();
        RenderMic();
        var result = await HandsFree.ChangeAsync(H.Address, on);
        _micBusy = false;
        RenderMic();
        if (result == ElevatedResult.Denied) Say(InfoBarSeverity.Warning, "Microfone não alterado. O Windows só permite essa mudança com permissão de administrador.");
        if (result == ElevatedResult.Failed) Say(InfoBarSeverity.Error, "Não foi possível mudar o microfone. Veja se o headset está conectado e tente de novo.");
    }

    async void Hidden_Expanding(Expander sender, ExpanderExpandingEventArgs args) => await HiddenOptions.LoadAsync();

    public void OfferUpdate(string version)
    {
        Say(InfoBarSeverity.Informational, $"A versão {version} do app está disponível.");
        Notice.ActionButton = new HyperlinkButton { Content = "Ver no GitHub", NavigateUri = new(Updates.Page) };
    }

    void Band_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_rendering) return;
        ShowCurve(animate: false);
        _sendEq.Start();
    }

    void AncLevel_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e) { if (!_rendering) _sendLevel?.Start(); }
    void Bar_Picked(byte mode) => Set(Option.Noise, Status.Noise, mode);
    void Wind_Toggled(object sender, RoutedEventArgs e) => Set(Option.Wind, Status.Wind, Wind.IsOn ? 1 : 0);
    void Spatial_SelectionChanged(object sender, SelectionChangedEventArgs e) => Set(Option.Spatial, Status.Spatial, Spatial.SelectedIndex);
    void Scene_SelectionChanged(object sender, SelectionChangedEventArgs e) => Set(Option.Scene, Status.Scene, Scene.SelectedIndex);
    void Gaming_Toggled(object sender, RoutedEventArgs e) => Set(Option.Gaming, Status.Gaming, Gaming.IsOn ? 1 : 0);
    void Ldac_Toggled(object sender, RoutedEventArgs e) => Set(Option.Ldac, Status.Ldac, Ldac.IsOn ? 1 : 0);
    void Multipoint_Toggled(object sender, RoutedEventArgs e) => Set(Option.Multipoint, Status.Multipoint, Multipoint.IsOn ? 1 : 0);
    void Retry_Click(object sender, RoutedEventArgs e) => H.RetryNow();

    async void Find_Click(object sender, RoutedEventArgs e)
    {
        var play = Find.IsChecked == true;
        var ok = await H.FindAsync(play);
        if (!ok) Find.IsChecked = !play;
        Find.Content = Find.IsChecked == true ? "Parar bipe" : "Tocar bipe";
        await Do(Task.FromResult(ok));
    }

    async void Rename_Click(object sender, RoutedEventArgs e)
    {
        var box = new TextBox { Text = H.Name, MaxLength = 24, Header = "Novo nome" };
        box.SelectAll();
        var dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot, Title = "Renomear o headset", Content = box,
            PrimaryButtonText = "Salvar nome", CloseButtonText = "Cancelar", DefaultButton = ContentDialogButton.Primary,
        };
        box.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = box.Text.Trim().Length > 0;
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || box.Text.Trim() == H.Name) return;
        var ok = await H.RenameAsync(box.Text.Trim());
        await Do(Task.FromResult(ok));
        if (ok) Say(InfoBarSeverity.Success, "Nome salvo. Desligue e ligue o headset para ele aparecer.");
    }

    [DllImport("user32.dll")] static extern uint GetDpiForWindow(nint h);

    sealed partial class GainConverter : IValueConverter
    {
        public object Convert(object value, Type t, object p, string l) => $"{(double)value:+0.0;-0.0;0} dB";
        public object ConvertBack(object value, Type t, object p, string l) => throw new NotSupportedException();
    }
}