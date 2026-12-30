using System.Numerics;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace S40;

public sealed partial class MainWindow : Window
{
    public const int Points = 161;
    // O centro do botão do slider não chega à borda: sobra metade do botão de cada lado.
    const double BandHeight = 240, ThumbHalf = 6;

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

    // Espectro ao vivo: _mix vai de 0 (curva) a 1 (som do PC).
    readonly DispatcherQueueTimer _watch;
    double[] _wave = new double[Points];
    readonly double[] _drawn = new double[Points];
    Outline? _outline;
    double _placed = -1, _placedWidth, _placedZero;
    double _mix;
    long _touched, _frame, _shone;
    double _stageTop;
    Pacer? _pacer;
    int _limit;
    bool _holding, _live, _focused;
    string _note = "";

    readonly Dictionary<string, Stack<double[]>> _undo = [];
    bool _editing;
    string? _compareFrom;
    bool _comparing, _firmwareBusy;

    static Headset H => App.Headset;

    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarArea);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "S40.ico"));
        Dress();

        var scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        AppWindow.Resize(new((int)Math.Min(960 * scale, area.Width), (int)Math.Min(700 * scale, area.Height)));
        _fitted = AppWindow.Size;
        AppWindow.Changed += (_, e) => { if (e.DidSizeChange && AppWindow.IsVisible && AppWindow.Size != _fitted) _userSized = true; };
        if (AppWindow.Presenter is OverlappedPresenter p)
        {
            p.PreferredMinimumWidth = (int)(480 * scale);
            p.PreferredMinimumHeight = (int)(480 * scale);
            p.IsAlwaysOnTop = S.OnTop;
        }
        AppWindow.Closing += (_, e) => { e.Cancel = true; AppWindow.Hide(); };
        Root.SizeChanged += (_, _) => Reflow();
        // Os degradês não releem a cor sozinhos.
        Root.ActualThemeChanged += (_, _) => Tint();
#if TEMA_CLARO
        Root.RequestedTheme = ElementTheme.Light;
#endif

        _sendEq = Debounce(400, SendCustomAsync);
        _sendLevel = Debounce(250, () => Do(H.SetAncLevelAsync((int)AncLevel.Value)));

        _watch = DispatcherQueue.CreateTimer();
        _watch.Interval = TimeSpan.FromMilliseconds(250);
        _watch.Tick += (_, _) => WatchSound();
        VisibilityChanged += (_, e) =>
        {
            if (e.Visible) { _watch.Start(); return; }
            _watch.Stop();
            WatchSound();
        };
        Activated += (_, e) => _focused = e.WindowActivationState != WindowActivationState.Deactivated;
        _watch.Start();
        // Os pontos do equalizador tratam o próprio clique, então é preciso ouvir também os já tratados.
        Stage.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => { _holding = true; Settle(); }), true);
        Stage.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, _) => Release()), true);
        Stage.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler((_, _) => Release()), true);
        Stage.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler((_, _) => Release()), true);
        Bands.GotFocus += (_, _) => Settle();
        EqBox.DropDownOpened += (_, _) => Settle();
        var undo = new KeyboardAccelerator { Key = Windows.System.VirtualKey.Z, Modifiers = Windows.System.VirtualKeyModifiers.Control };
        undo.Invoked += (_, e) => { e.Handled = true; Undo(); };
        Root.KeyboardAccelerators.Add(undo);
        Root.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;

        BuildBands();
        EqBox.ItemsSource = Equalizer.All;
        Array.Fill(_shown, 0.5);
        Array.Fill(_target, 0.5);
        Pin.IsChecked = S.OnTop;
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
            AutomationProperties.SetName(s, f < 1000 ? $"{f} Hz" : $"{f / 1000} kHz");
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
        Backdrop.Visibility = H.State == LinkState.Connected ? Visibility.Visible : Visibility.Collapsed;
        Offline.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        if (!on) { RenderOffline(); return; }

        _rendering = true;
        NameText.Text = H.Name;
        AutomationProperties.SetName(RenameButton, T("Renomear {0}", H.Name));
        BatteryText.Text = H.Battery >= 0 ? T("{0}% de bateria", H.Battery) + (UsageClock.Text is { Length: > 0 } used ? ", " + used : "") : "";
        var noise = H.Get(Status.Noise);
        Bar.Show(noise);
        // Desativar em vez de esconder: a tela não pula quando o modo muda.
        AncLevel.IsEnabled = Wind.IsEnabled = noise == 1;
        AncNote.Text = noise == 1 ? T("Quanto do ruído de fora ele corta") : T("Disponível no modo ANC");
        WindNote.Text = noise == 1 ? T("Corta o sopro do vento que os microfones captam") : T("Disponível no modo ANC");
        if (!_sendLevel.IsRunning) AncLevel.Value = Math.Clamp(H.AncLevel, 1, 3);
        Wind.IsOn = H.Get(Status.Wind) == 1;
        Spatial.SelectedIndex = Index(Status.Spatial, 3);
        SpatialNote.Text = H.Get(Status.Spatial) switch
        {
            0 => T("O som fica no lugar se você se vira"),
            1 => T("Não reage ao movimento da cabeça"),
            _ => H.Get(Status.Ldac) == 1 ? T("Ligar desliga o LDAC") : T("Simula som vindo de fora do headset"),
        };
        Scene.SelectedIndex = Index(Status.Scene, 3);
        Scene.IsEnabled = H.Get(Status.Spatial) is 0 or 1;
        SceneNote.Text = !Scene.IsEnabled ? T("Disponível com o áudio espacial ligado") : H.Get(Status.Scene) switch
        {
            0 => T("Mais agudo e espalhado"),
            1 => T("Quase igual à cena Música"),
            2 => T("Menos agudo e espalhado"),
            _ => T("Muda o timbre e a abertura do som"),
        };
        Gaming.IsOn = H.Get(Status.Gaming) == 1;
        Ldac.IsOn = H.Get(Status.Ldac) == 1;
        Multipoint.IsOn = H.Get(Status.Multipoint) == 1;
        RenderGames();
        RenderMic();
        RenderFirmware();
        if (!_sendEq.IsRunning) EqBox.SelectedItem = Equalizer.Current;
        RenderCompare();
        _rendering = false;
        ShowCurve(animate: true);
    }

    // O S40 negocia 44,1 kHz, joint stereo, 8 subbandas, 16 blocos e bitpool 38: quadros de 89 bytes a cada 128 amostras.
    const int SbcLimit = 89 * 8 * 44100 / 128 / 1000;

    public void RenderCodec()
    {
        var m = App.Codec;
        var sbc = CodecSwitch.SbcOnly;
        CodecChoice.IsEnabled = !_switching;
        if (!_switching) CodecChoice.SelectedIndex = sbc ? 1 : 0;
        CodecChoiceNote.Text = _switching
            ? T("Trocando. Aguarde alguns segundos.")
            : T("Reinicia o Bluetooth. Pede admin.");
        var running = m.State is MeterState.Asking or MeterState.Listening;
        CodecButton.Content = running ? T("Parar") : T("Medir");
        CodecButton.Visibility = sbc && !running ? Visibility.Collapsed : Visibility.Visible;
        CodecRate.Text = m.Reading is { BitsPerSecond: > 0 } r ? $"{r.Format?.Codec} {r.BitsPerSecond / 1000.0:0} kbps".Trim() : sbc ? T("SBC até {0} kbps", SbcLimit) : "";
        CodecNote.Text = m.State switch
        {
            MeterState.Asking => T("Confirme na janela do Windows."),
            MeterState.Listening when m.Reading is { Format: { } f } =>
                T("{0} kHz, {1}. Média de 3 segundos.", $"{f.Hz / 1000.0:0.#}", f.Channels == 1 ? "mono" : T("estéreo")),
            MeterState.Listening when m.Reading is not null => T("Há som passando, mas não dá para identificar o codec."),
            MeterState.Listening when sbc => T("SBC não tem leitura: quem codifica é o chip Bluetooth."),
            MeterState.Listening => T("Nada tocando. Chamadas não aparecem aqui."),
            MeterState.Denied => T("Sem a permissão de administrador não dá para medir."),
            MeterState.Failed => T("A medição parou. Tente de novo."),
            _ when sbc => T("Máximo do S40, calculado e não medido."),
            _ => T("Medir pede administrador."),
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
        var clock = Stopwatch.StartNew();
        Log.Write("troca de codec: pedindo " + (sbc ? "SBC" : "AAC"));
        var result = await CodecSwitch.ChangeAsync(sbc);
        Log.Write($"troca de codec: {result} em {clock.Elapsed.TotalSeconds:0.0} s");
        if (result == ElevatedResult.Done)
        {
            // O Windows traz o headset de volta sozinho. Procurar toda hora evita esperar a próxima rodada.
            clock.Restart();
            while (H.State != LinkState.Connected && clock.Elapsed.TotalSeconds < 25)
            {
                H.RetryNow();
                await Task.Delay(500);
            }
            Log.Write($"troca de codec: headset {(H.State == LinkState.Connected ? "de volta" : "ainda fora")} {clock.Elapsed.TotalSeconds:0.0} s depois");
        }
        _switching = false;
        RenderCodec();
        if (H.State != LinkState.Connected) Render();
        if (result == ElevatedResult.Denied) Say(InfoBarSeverity.Warning, T("Codec não trocado. O Windows só permite essa mudança com permissão de administrador."));
        if (result == ElevatedResult.Failed) Say(InfoBarSeverity.Error, T("Não foi possível trocar o codec. Veja se o Bluetooth do PC está ligado e tente de novo."));
    }

    static int Index(Status s, int count) => H.Get(s) is { } v && v < count ? v : -1;

    void RenderOffline()
    {
        if (_switching)
        {
            (OfflineTitle.Text, OfflineText.Text) = (T("Trocando o codec"), T("O Bluetooth reinicia e o headset volta sozinho em alguns segundos."));
            OfflineBusy.Visibility = Visibility.Visible;
            RetryButton.Visibility = Visibility.Collapsed;
            return;
        }
        OfflineBusy.Visibility = H.State is LinkState.Searching or LinkState.Updating ? Visibility.Visible : Visibility.Collapsed;
        RetryButton.Visibility = H.State is LinkState.Searching or LinkState.Updating ? Visibility.Collapsed : Visibility.Visible;
        (OfflineTitle.Text, OfflineText.Text) = H.State switch
        {
            LinkState.Searching => (T("Procurando o headset"), T("Isso leva alguns segundos.")),
            LinkState.Updating => (T("Atualizando o headset"), T("Não desligue o headset.")),
            LinkState.Busy => (T("Outro app está usando o headset"), T("Ele só conversa com um app por vez. Feche o Haylou Sound e esta tela muda sozinha.")),
            _ => (T("Headset desconectado"), T("Ligue o S40 e conecte ele ao Windows pelo Bluetooth. Esta tela muda sozinha quando ele aparecer.")),
        };
    }

    void ShowCurve(bool animate)
    {
        var choice = EqBox.SelectedItem as EqChoice;
        var custom = choice?.IsCustom == true;
        Bands.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        double[] db;
        double low = -Eq.MaxGain, high = Eq.MaxGain;
        SaveCurve.IsEnabled = custom;
        // A curva das predefinições só existe dentro do headset, então não há o que exportar.
        ExportCurve.IsEnabled = custom || choice?.Curve is not null;
        DeleteCurve.IsEnabled = choice?.Saved == true;
        if (custom)
        {
            LoadBands(choice!);
            db = Eq.Smooth([.. _bands.Select(b => b.Value)], Points);
            _note = T("Arraste os pontos, ou use Tab e as setas. De -6 a +6 dB.");
        }
        else if (choice?.Curve is { } curve)
        {
            db = Eq.Response(curve, Points);
            var middle = db.Where((_, i) => Eq.FrequencyAt(i / (Points - 1.0)) is > 40 and < 16000).ToArray();
            low = Math.Min(middle.Min(), -1);
            high = Math.Max(middle.Max(), 1);
            _note = choice == Eq.Flat ? T("O som sai como veio do PC. Para mexer nos pontos, escolha Personalizado.") : T("Vai de {0} a {1} dB. Para mexer nos pontos, escolha Personalizado.", $"{low:+0;-0;0}", $"{high:+0;-0;0}");
        }
        else
        {
            db = Eq.Smooth(Eq.Sketch(choice?.Preset), Points);
            _note = choice is null
                ? T("Curva enviada por outro app. O desenho é ilustrativo: o headset não informa a curva real.")
                : T("O desenho é ilustrativo: o headset não informa a curva real desta predefinição.");
        }
        ShowNote();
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

    // O som só assume o gráfico se a pessoa não mexeu nele nos últimos segundos.
    bool WantsLive => App.Sound.Playing && !_holding && Environment.TickCount64 - _touched > 4000;

    void WatchSound()
    {
        var on = _watch.IsRunning && S.LiveSpectrum && _ui.AnimationsEnabled && AppWindow.IsVisible && H.State == LinkState.Connected;
        if (on) App.Sound.Start();
        else
        {
            App.Sound.Stop();
            if (_mix > 0) { _mix = 0; Draw(); }
        }
        if (WantsLive != _live)
        {
            _live = !_live;
            ShowNote();
        }
        // Atrás de um jogo ou de outra janela cheia ninguém vê o gráfico: ele para, e continua de onde estava quando reaparece.
        if (Cover.Hides(AppWindow))
        {
            if (_frame != 0) Unpace();
            _frame = 0;
            return;
        }
        if ((!_live && _mix == 0) || _frame != 0) return;
        _frame = Stopwatch.GetTimestamp();
        Pace();
    }

    // Em foco, no limite escolhido (0 é o ritmo do monitor). Atrás de um jogo, 60 quadros bastam.
    int FrameLimit => !_focused && S.WaveFrames is 0 or > 60 ? 60 : S.WaveFrames;

    void Pace()
    {
        _limit = FrameLimit;
        if (_limit == 0) CompositionTarget.Rendering += Wave;
        else _pacer = new Pacer(DispatcherQueue, _limit, () => Wave(null, _limit));
    }

    void Unpace()
    {
        CompositionTarget.Rendering -= Wave;
        _pacer?.Stop();
        _pacer = null;
    }

    void Settle()
    {
        _touched = Environment.TickCount64;
        if (!_live) return;
        _live = false;
        ShowNote();
    }

    void Release()
    {
        if (!_holding) return;
        _holding = false;
        _touched = Environment.TickCount64;
    }

    void ShowNote()
    {
        StageNote.Text = _live ? T("O som do PC, ao vivo. Clique no gráfico para ver a curva.") : _note;
        // Com os pontos escondidos, o primeiro clique só mostra a curva, sem mudar nada.
        Bands.IsHitTestVisible = !_live;
    }

    // Ao clicar, as ondas param onde estão e escorrem até a curva.
    void Wave(object? sender, object e)
    {
        var now = Stopwatch.GetTimestamp();
        var seconds = (now - _frame) / (double)Stopwatch.Frequency;
        _frame = now;
        seconds = Math.Min(seconds, 0.1);
        if (_live) _wave = App.Sound.Read(seconds, S.Delay(H.Get(Status.Gaming) == 1), S.Waves, S.WaveFall);
        _mix = Math.Clamp(_mix + (_live ? seconds / 0.6 : -seconds / 0.45), 0, 1);
        Draw();
        if (_live || _mix > 0)
        {
            if (_limit == FrameLimit) return;
            Unpace();
            Pace();
            return;
        }
        Unpace();
        _frame = 0;
    }

    // Os extremos do grave e do agudo caem dezenas de dB: a linha encosta no fundo em curva, sem quina.
    static double SoftFloor(double v) => v >= 0.12 ? v : 0.12 * Math.Exp((v - 0.12) / 0.12);

    static double Y(double v) => BandHeight - ThumbHalf - v * (BandHeight - 2 * ThumbHalf);

    void Draw()
    {
        double w = Stage.ActualWidth, h = Stage.ActualHeight;
        if (w <= 0) return;
        var mix = _mix * _mix * (3 - 2 * _mix);
        for (var i = 0; i < Points; i++) _drawn[i] = _shown[i] + (_wave[i] - _shown[i]) * mix;
        if (_outline is null) (_outline = new(Plot)).Paint(Ink());
        _outline.Show(mix > 0 && S.Waves == Waves.Bars ? Columns(_drawn, _shown, mix, w, h) : Trace(_drawn, w, h), w, h);
        if (Plot.Clip is not { } clip || clip.Rect.Width != w || clip.Rect.Height != h) Plot.Clip = new RectangleGeometry { Rect = new(0, 0, w, h) };
        Shine(w, mix);
        // Ao vivo só o espectro aparece: pontos, linha do zero e frequências voltam junto com a curva.
        if (_placed == mix && _placedWidth == w && _placedZero == _zero) return;
        (_placed, _placedWidth, _placedZero) = (mix, w, _zero);
        Bands.Opacity = BandLabels.Opacity = ZeroLine.Opacity = 1 - mix;
        ZeroLine.X2 = w;
        ZeroLine.Y1 = ZeroLine.Y2 = Y(_zero);
    }

    Windows.UI.Color Ink() => ((SolidColorBrush)InkSource.Fill).Color;

    // Uma forma só para a linha e o preenchimento: as bordas de baixo e dos lados ficam fora do recorte.
    static Vector2[] Close(List<Vector2> line, double width, double height)
    {
        const float outside = 4;
        float right = (float)width + outside, bottom = (float)height + outside;
        line.InsertRange(0, [new(-outside, bottom), new(-outside, line[0].Y)]);
        line.AddRange([new(right, line[^1].Y), new(right, bottom)]);
        return [.. line];
    }

    // Os vãos entre as colunas sobem até a linha quando a curva volta.
    static Vector2[] Columns(double[] line, double[] rest, double mix, double width, double height)
    {
        var bottom = height + 4;
        const double gap = 0.14;
        List<Vector2> all = [];
        Vector2 At(double at, double y) => new((float)(width * at / Spectrum.Bands), (float)y);
        double Line(double[] of, double at) => Y(of[(int)Math.Round(at * (Points - 1) / Spectrum.Bands)]);
        double Gap(double at) { var y = Line(rest, at); return y + (bottom - y) * mix; }
        for (var b = 0; b < Spectrum.Bands; b++)
        {
            double left = b + gap, right = b + 1 - gap;
            all.Add(At(b, Gap(b)));
            all.Add(At(left, Gap(left)));
            for (var i = 0; i <= 8; i++) all.Add(At(left + (right - left) * i / 8, Line(line, left + (right - left) * i / 8)));
            all.Add(At(right, Gap(right)));
        }
        all.Add(At(Spectrum.Bands, Gap(Spectrum.Bands)));
        return Close(all, width, height);
    }

    // Um arco por ponto, já dividido em retas de poucos pixels: a forma inteira vai para o Windows numa chamada só.
    static Vector2[] Trace(double[] line, double width, double height)
    {
        Vector2 At(int i) => new((float)(width * i / (Points - 1)), (float)Y(line[i]));
        var cuts = width > 1300 ? 4 : 2;
        List<Vector2> all = new(Points * cuts + 8) { At(0) };
        for (var i = 1; i < Points - 1; i++)
        {
            Vector2 a = i == 1 ? At(0) : (At(i - 1) + At(i)) / 2, b = At(i), c = i == Points - 2 ? At(i + 1) : (b + At(i + 1)) / 2;
            for (var k = 1; k <= cuts; k++) all.Add(Vector2.Lerp(Vector2.Lerp(a, b, (float)k / cuts), Vector2.Lerp(b, c, (float)k / cuts), (float)k / cuts));
        }
        return Close(all, width, height);
    }

    // A janela acompanha a altura do conteúdo até a pessoa escolher um tamanho.
    void Page_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        PlaceWash();
        if (_userSized || Root.XamlRoot is null || e.NewSize.Height <= 0) return;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        var content = (int)Math.Ceiling((e.NewSize.Height + TitleBarArea.ActualHeight) * Root.XamlRoot.RasterizationScale);
        var height = Math.Min(content + AppWindow.Size.Height - AppWindow.ClientSize.Height, area.Height);
        if (height == AppWindow.Size.Height) return;
        _fitted = new(AppWindow.Size.Width, height);
        var top = Math.Max(area.Y, Math.Min(AppWindow.Position.Y, area.Y + area.Height - height));
        AppWindow.MoveAndResize(new(AppWindow.Position.X, top, _fitted.Width, height));
    }

    void Stage_SizeChanged(object sender, SizeChangedEventArgs e) => Draw();

    void Online_ViewChanged(object? sender, ScrollViewerViewChangedEventArgs e) => PlaceWash();

    // O fundo é mais forte na base do gráfico e some no fim da página.
    void PlaceWash()
    {
        if (Page.ActualHeight <= Stage.ActualHeight || Stage.ActualHeight <= 0) return;
        _stageTop = Stage.TransformToVisual(Root).TransformPoint(new(0, 0)).Y;
        var end = Page.TransformToVisual(Root).TransformPoint(new(0, Page.ActualHeight)).Y;
        Wash.EndPoint = new(0, end);
        WashPeak.Offset = Math.Clamp((_stageTop + Stage.ActualHeight) / end, 0, 1);
        Draw();
    }

    // Cada banda acende o fundo atrás dela. Ao vivo a luz vai atrás do som com calma, para não piscar a cada batida.
    void Shine(double width, double mix)
    {
        var now = Stopwatch.GetTimestamp();
        // Ela anda devagar: ao vivo, 30 vezes por segundo bastam em qualquer monitor.
        if (mix == 1 && now - _shone < Stopwatch.Frequency / 40) return;
        var follow = 1 - mix * Math.Exp(-(now - _shone) / (double)Stopwatch.Frequency / 0.25);
        _shone = now;
        var column = width / Spectrum.Bands;
        for (var b = 0; b < Spectrum.Bands; b++)
        {
            if (Glows.Children.Count <= b) Glows.Children.Add(new Glow { Height = 480 });
            var glow = (Glow)Glows.Children[b];
            if (glow.Width != column * 4.4) glow.Width = column * 4.4;
            double sum = 0;
            const int each = (Points - 1) / Spectrum.Bands;
            for (var i = 0; i < each; i++) sum += _drawn[b * each + i];
            glow.Show(Math.Clamp(sum / each, 0, 1), follow, (b + 0.5) * column, _stageTop + BandHeight - ThumbHalf, BandHeight - 2 * ThumbHalf);
        }
    }

    void Reflow()
    {
        var narrow = Root.ActualWidth < 760;
        Grid.SetRow(EqTools, narrow ? 1 : 0);
        Grid.SetColumn(EqTools, narrow ? 0 : 1);
        EqTools.Margin = new(0, narrow ? 12 : 0, 0, 0);
        Lists.ColumnDefinitions[1].Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Lists.ColumnSpacing = narrow ? 0 : 48;
        // Cada par divide a mesma linha da grade, então os títulos ficam sempre na mesma altura.
        Place(SoundSection, 1, 0);
        Place(CodecSection, narrow ? 2 : 0, narrow ? 0 : 1);
        Place(HeadsetSection, narrow ? 3 : 1, narrow ? 0 : 1);

        static void Place(FrameworkElement section, int row, int column)
        {
            Grid.SetRow(section, row);
            Grid.SetColumn(section, column);
            section.Margin = new(0, row == 0 ? 0 : 36, 0, 0);
        }
    }

    async Task Do(Task<bool> action)
    {
        var ok = await action;
        if (ok) { if (Notice.Severity == InfoBarSeverity.Error) Notice.IsOpen = false; }
        else if (H.State == LinkState.Connected) Say(InfoBarSeverity.Error, T("O headset não aceitou a mudança. Tente de novo."));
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
        _compareFrom = null;
        Settle();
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
        _editing = false;
        var (gains, rendering) = (Equalizer.Gains(c), _rendering);
        _rendering = true;
        for (var i = 0; i < _bands.Length; i++) _bands[i].Value = gains[i];
        _rendering = rendering;
    }

    // Os pontos arrastados valem para a curva escolhida: a livre ou uma das salvas.
    async Task SendCustomAsync()
    {
        _editing = false;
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
        var q = EqBox.SelectedItem is EqChoice from ? Equalizer.Q(from) : Eq.DefaultQ;
        var box = new TextBox { MaxLength = 24, Header = T("Nome da curva") };
        var dialog = new ContentDialog
        {
            RequestedTheme = Look.Element, XamlRoot = Root.XamlRoot, Title = T("Salvar curva"), Content = box, IsPrimaryButtonEnabled = false,
            PrimaryButtonText = T("Salvar curva"), CloseButtonText = T("Cancelar"), DefaultButton = ContentDialogButton.Primary,
        };
        box.TextChanged += (_, _) =>
        {
            var name = box.Text.Trim();
            var used = IsUsed(name);
            box.Description = used ? T("Já existe uma curva com este nome.") : "";
            dialog.IsPrimaryButtonEnabled = name.Length > 0 && !used;
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        await AddCurveAsync(box.Text.Trim(), gains, q);
    }

    static bool IsUsed(string name) => Equalizer.All.Any(c => c.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase) || c.ToString().Equals(name, StringComparison.CurrentCultureIgnoreCase));

    async Task AddCurveAsync(string name, double[] gains, double q)
    {
        var saved = new EqChoice(name, Saved: true);
        S.Curves.Add(new() { Name = name, Gains = gains, Q = q });
        S.Save();
        FillEq(saved);
        await Do(Equalizer.ApplyAsync(saved));
    }

    async void ImportCurve_Click(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Windows.Storage.Pickers.FileOpenPicker(AppWindow.Id);
        picker.FileTypeFilter.Add(".txt");
        if (await picker.PickSingleFileAsync() is { Path: { Length: > 0 } path }) await ImportAsync(path);
    }

    async Task ImportAsync(string path)
    {
        (double[] Gains, double Q, bool Fitted)? read = null;
        try { if (new FileInfo(path).Length < 1_000_000) read = EqFile.Import(await File.ReadAllTextAsync(path)); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Log.Write("importar: " + x.Message); }
        if (read is not { } curve)
        {
            Say(InfoBarSeverity.Error, T("Não achei uma curva neste arquivo. Use um .txt do Equalizer APO ou do AutoEq, com GraphicEQ ou Filter."));
            return;
        }
        var name = Path.GetFileNameWithoutExtension(path).Replace(" GraphicEQ", "").Replace(" ParametricEQ", "").Trim();
        if (name.Length > 24) name = name[..24].Trim();
        if (name.Length == 0) name = T("Curva");
        var unique = name;
        for (var i = 2; IsUsed(unique); i++) unique = $"{name} {i}";
        await AddCurveAsync(unique, curve.Gains, curve.Q);
        if (Notice.IsOpen && Notice.Severity == InfoBarSeverity.Error) return;
        Say(InfoBarSeverity.Success, T("Curva importada: {0}.", unique) + (curve.Fitted ? " " + T("Ela passava de 6 dB, então foi ajustada ao limite do headset.") : ""));
    }

    async void ExportCurve_Click(object sender, RoutedEventArgs e)
    {
        if (EqBox.SelectedItem is not EqChoice c) return;
        var text = c.IsCustom
            ? EqFile.Export(c.ToString(), [.. _bands.Select(b => b.Value)], Equalizer.Q(c))
            : EqFile.ExportResponse(c.ToString(), Eq.Response(c.Curve!, Eq.Frequencies));
        var picker = new Microsoft.Windows.Storage.Pickers.FileSavePicker(AppWindow.Id) { SuggestedFileName = string.Concat(c.ToString().Split(Path.GetInvalidFileNameChars())), DefaultFileExtension = ".txt" };
        picker.FileTypeChoices.Add("Equalizer APO", [".txt"]);
        if (await picker.PickSaveFileAsync() is not { Path: { Length: > 0 } path }) return;
        try
        {
            await File.WriteAllTextAsync(path, text);
            Say(InfoBarSeverity.Success, T("Curva exportada: {0}.", Path.GetFileName(path)));
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            Log.Write("exportar: " + x.Message);
            Say(InfoBarSeverity.Error, T("Não foi possível salvar o arquivo. Escolha outra pasta e tente de novo."));
        }
    }

    public void RefreshColors()
    {
        Accent.Refresh(Root);
        foreach (var dialog in Look.Dialogs(Root)) Accent.Refresh(dialog);
    }

    public bool CanFade => _ui.AnimationsEnabled && AppWindow.IsVisible && H.State == LinkState.Connected;

    // Passa a cor atual para a linha do gráfico, o fundo e as luzes.
    public void Tint()
    {
        var color = Ink();
        _outline?.Paint(color);
        foreach (var stop in Wash.GradientStops) stop.Color = Windows.UI.Color.FromArgb(stop.Color.A, color.R, color.G, color.B);
        foreach (Glow glow in Glows.Children) glow.Tint(color);
    }

    public void TintFromCover() => _ = Media.TintAsync(0);

    public void Dress() => Look.Dress(this, Root);

    async void DeleteCurve_Click(object sender, RoutedEventArgs e)
    {
        if (EqBox.SelectedItem is not EqChoice { Saved: true } c) return;
        var dialog = new ContentDialog
        {
            RequestedTheme = Look.Element, XamlRoot = Root.XamlRoot, Title = T("Apagar a curva {0}?", c.Name), Content = T("O som do headset passa para Personalizado."),
            PrimaryButtonText = T("Apagar curva"), CloseButtonText = T("Cancelar"), DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        _sendEq.Stop();
        S.Curves.RemoveAll(x => x.Name == c.Name);
        _undo.Remove(c.Name);
        _compareFrom = null;
        if (S.CompareWith == c.Name) S.CompareWith = "";
        foreach (var g in S.Games.Where(g => g.Curve == c.Name)) g.Curve = null;
        S.Save();
        FillEq(Eq.Custom);
        await Do(Equalizer.ApplyAsync(Eq.Custom));
    }

    async void Games_Click(object sender, RoutedEventArgs e)
    {
        if (await GamesDialog.ShowAsync(Root.XamlRoot)) App.ProfilesChanged();
        RenderGames();
    }

    void RenderGames() => GamesNote.Text = S.Games.Count == 0 ? T("Mudam curva, ruído e modo jogo quando ele abre.") : string.Join(", ", S.Games.Select(g => g.Process)) + ".";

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
        if (result == ElevatedResult.Denied) Say(InfoBarSeverity.Warning, T("Microfone não alterado. O Windows só permite essa mudança com permissão de administrador."));
        if (result == ElevatedResult.Failed) Say(InfoBarSeverity.Error, T("Não foi possível mudar o microfone. Veja se o headset está conectado e tente de novo."));
    }

    void Pin_Click(object sender, RoutedEventArgs e)
    {
        S.OnTop = Pin.IsChecked == true;
        S.Save();
        if (AppWindow.Presenter is OverlappedPresenter p) p.IsAlwaysOnTop = S.OnTop;
    }

    async void Settings_Click(object sender, RoutedEventArgs e)
    {
        var panel = new AppPanel { MinWidth = 440, Margin = new(0, 0, 20, 0) };
        await new ContentDialog { RequestedTheme = Look.Element, XamlRoot = Root.XamlRoot, Title = T("Ajustes do app"), Content = new ScrollViewer { Content = panel, Margin = new(0, 0, -20, 0) }, CloseButtonText = T("Fechar") }.ShowAsync();
    }

    async void Sync_Asked()
    {
        SpectrumFlyout.Hide();
        await SyncDialog.ShowAsync(Root.XamlRoot);
    }

    public void OfferUpdate(string version)
    {
        Say(InfoBarSeverity.Informational, T("A versão {0} do app está disponível.", version));
        Notice.ActionButton = new HyperlinkButton { Content = T("Ver no GitHub"), NavigateUri = new(Updates.Page) };
    }

    void Band_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_rendering) return;
        Settle();
        if (!_editing && _bandsOf is { } name)
        {
            // Um passo por arrasto: guarda como estava antes do primeiro movimento.
            _editing = true;
            double[] before = [.. _bands.Select(b => ReferenceEquals(b, sender) ? e.OldValue : b.Value)];
            if (!_undo.TryGetValue(name, out var steps)) _undo[name] = steps = new();
            steps.Push(before);
        }
        ShowCurve(animate: false);
        _sendEq.Start();
    }

    void CurveMenu_Opening(object sender, object e)
    {
        Settle();
        UndoItem.IsEnabled = CanUndo;
        CompareMenu.Items.Clear();
        foreach (var c in Equalizer.All)
        {
            var item = new RadioMenuFlyoutItem { Text = c.ToString(), GroupName = "Comparar", IsChecked = c.Name == Reference.Name };
            item.Click += (_, _) => { S.CompareWith = c.Name; S.Save(); _compareFrom = null; RenderCompare(); };
            CompareMenu.Items.Add(item);
        }
    }

    bool CanUndo => EqBox.SelectedItem is EqChoice { IsCustom: true } c && _undo.TryGetValue(c.Name, out var steps) && steps.Count > 0;

    void Undo_Click(object sender, RoutedEventArgs e) => Undo();

    void Undo()
    {
        if (H.State != LinkState.Connected || !CanUndo) return;
        var gains = _undo[_bandsOf!].Pop();
        _editing = false;
        _rendering = true;
        for (var i = 0; i < _bands.Length; i++) _bands[i].Value = gains[i];
        _rendering = false;
        Settle();
        ShowCurve(animate: true);
        _sendEq.Start();
    }

    static EqChoice Reference => Equalizer.All.FirstOrDefault(c => c.Name == S.CompareWith) ?? Eq.Flat;

    void RenderCompare()
    {
        if (_comparing) return;
        var now = EqBox.SelectedItem as EqChoice;
        if (now?.Name != Reference.Name) _compareFrom = null;
        Compare.IsChecked = _compareFrom is not null;
        // Uma curva vinda de outro app não tem como ser reenviada, então não dá para sair dela e voltar.
        Compare.IsEnabled = _compareFrom is not null || (now is not null && now.Name != Reference.Name);
        ToolTipService.SetToolTip(Compare, _compareFrom is { } from ? T("Voltar para {0}", T(from)) : T("Ouvir {0} e voltar", Reference));
    }

    async void Compare_Click(object sender, RoutedEventArgs e)
    {
        if (_comparing) { Compare.IsChecked = _compareFrom is null; return; }
        _comparing = true;
        if (_sendEq.IsRunning) { _sendEq.Stop(); await SendCustomAsync(); }
        var from = _compareFrom;
        var to = from is null ? Reference : Equalizer.All.FirstOrDefault(c => c.Name == from) ?? Eq.Custom;
        var before = (EqBox.SelectedItem as EqChoice)?.Name;
        Settle();
        var ok = await Equalizer.ApplyAsync(to);
        if (ok) _compareFrom = from is null ? before : null;
        _comparing = false;
        await Do(Task.FromResult(ok));
    }

    void RenderFirmware()
    {
        if (_firmwareBusy) return;
        FirmwareButton.IsEnabled = H.Version is not null;
        FirmwareNote.Text = H.Version is { } v ? T("Versão {0}", v) : T("O headset não informou a versão.");
    }

    async void Firmware_Click(object sender, RoutedEventArgs e)
    {
        if (H.Version is not { } current) return;
        _firmwareBusy = true;
        FirmwareButton.IsEnabled = false;
        FirmwareNote.Text = T("Perguntando ao servidor da Haylou.");
        var note = "";
        try
        {
            var offer = await Firmware.CheckAsync(current);
            if (offer is null) note = T("Versão {0}, a mais recente.", current);
            else if (H.Battery < Firmware.MinBattery) Say(InfoBarSeverity.Warning, T("Há uma versão nova do headset, {0}. Carregue a bateria até {1}% para atualizar.", offer.Version, Firmware.MinBattery));
            else if (await FirmwareDialog.ConfirmAsync(Root.XamlRoot, offer))
            {
                var (result, code) = await FirmwareDialog.RunAsync(Root.XamlRoot, offer);
                var (severity, text) = FirmwareDialog.Explain(result, code, offer);
                Say(severity, text);
            }
        }
        catch (Exception x) when (x is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException)
        {
            Log.Write("versão do headset: " + x.Message);
            note = T("O servidor da Haylou não respondeu direito. Tente mais tarde.");
        }
        _firmwareBusy = false;
        RenderFirmware();
        if (note.Length > 0) FirmwareNote.Text = note;
    }

    void AncLevel_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e) { if (!_rendering) _sendLevel?.Start(); }
    void Bar_Picked(byte mode) => Set(Option.Noise, Status.Noise, mode);
    void Wind_Toggled(object sender, RoutedEventArgs e) => Set(Option.Wind, Status.Wind, Wind.IsOn ? 1 : 0);
    void Spatial_SelectionChanged(object sender, SelectionChangedEventArgs e) 
    {
        if (!_rendering && Spatial.SelectedIndex >= 0) _ = Do(H.SetSpatialAsync((byte)Spatial.SelectedIndex));
    }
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
        Find.Content = Find.IsChecked == true ? T("Parar bipe") : T("Tocar bipe");
        await Do(Task.FromResult(ok));
    }

    async void Rename_Click(object sender, RoutedEventArgs e)
    {
        var box = new TextBox { Text = H.Name, MaxLength = 24, Header = T("Novo nome") };
        box.SelectAll();
        var dialog = new ContentDialog
        {
            RequestedTheme = Look.Element, XamlRoot = Root.XamlRoot, Title = T("Renomear o headset"), Content = box,
            PrimaryButtonText = T("Salvar nome"), CloseButtonText = T("Cancelar"), DefaultButton = ContentDialogButton.Primary,
        };
        box.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = box.Text.Trim().Length > 0;
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || box.Text.Trim() == H.Name) return;
        var ok = await H.RenameAsync(box.Text.Trim());
        await Do(Task.FromResult(ok));
        if (ok) Say(InfoBarSeverity.Success, T("Nome salvo. Desligue e ligue o headset para ele aparecer."));
    }

    [DllImport("user32.dll")] static extern uint GetDpiForWindow(nint h);

    sealed partial class GainConverter : IValueConverter
    {
        public object Convert(object value, Type t, object p, string l) => $"{(double)value:+0.0;-0.0;0} dB";
        public object ConvertBack(object value, Type t, object p, string l) => throw new NotSupportedException();
    }
}