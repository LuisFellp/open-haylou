using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

namespace S40;

// Controla o que o Windows mostra como mídia atual: Spotify, navegador ou outro player. Os dados ficam só na tela.
public sealed partial class MediaBar : UserControl
{
    GlobalSystemMediaTransportControlsSessionManager? _manager;
    Session? _session;
    byte[]? _shown;
    int _load, _tint;

    public MediaBar()
    {
        InitializeComponent();
        ShowState();
        _ = ConnectAsync();
    }

    async Task ConnectAsync()
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.CurrentSessionChanged += (_, _) => DispatcherQueue.TryEnqueue(Follow);
            Follow();
        }
        catch (Exception e) { Log.Write("mídia: " + e.Message); }
    }

    void Follow()
    {
        if (_session is not null)
        {
            _session.PlaybackInfoChanged -= PlaybackChanged;
            _session.MediaPropertiesChanged -= MediaChanged;
        }
        _session = _manager?.GetCurrentSession();
        if (_session is not null)
        {
            _session.PlaybackInfoChanged += PlaybackChanged;
            _session.MediaPropertiesChanged += MediaChanged;
        }
        ShowState();
        _ = ShowMediaAsync();
    }

    void PlaybackChanged(Session s, PlaybackInfoChangedEventArgs e) => DispatcherQueue.TryEnqueue(ShowState);
    void MediaChanged(Session s, MediaPropertiesChangedEventArgs e) => DispatcherQueue.TryEnqueue(() => _ = ShowMediaAsync());

    void ShowState()
    {
        GlobalSystemMediaTransportControlsSessionPlaybackInfo? info = null;
        // O player pode ter fechado entre o aviso e a leitura.
        try { info = _session?.GetPlaybackInfo(); } catch (Exception e) { Log.Write("mídia: " + e.Message); }
        var playing = info?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        var c = info?.Controls;
        Previous.IsEnabled = c?.IsPreviousEnabled == true;
        Next.IsEnabled = c?.IsNextEnabled == true;
        Play.IsEnabled = c is not null && (c.IsPlayPauseToggleEnabled || (playing ? c.IsPauseEnabled : c.IsPlayEnabled));
        PlayIcon.Glyph = playing ? "\uE769" : "\uE768";
        var name = playing ? T("Pausar") : T("Tocar");
        AutomationProperties.SetName(Play, name);
        ToolTipService.SetToolTip(Play, name);
    }

    async Task ShowMediaAsync()
    {
        var load = ++_load;
        GlobalSystemMediaTransportControlsSessionMediaProperties? media = null;
        try { if (_session is not null) media = await _session.TryGetMediaPropertiesAsync(); }
        catch (Exception e) { Log.Write("mídia: " + e.Message); }
        if (load != _load) return;
        var title = media?.Title ?? "";
        TitleText.Text = title.Length > 0 ? title : _session is null ? T("Nada tocando") : T("Sem título");
        ArtistText.Text = media?.Artist is { Length: > 0 } artist ? artist : _session is null ? T("Toque algo no PC para controlar daqui.") : "";
        ArtistText.Visibility = ArtistText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        byte[]? cover = null;
        BitmapImage? image = null;
        try
        {
            if (media?.Thumbnail is { } source)
            {
                using var stream = await source.OpenReadAsync();
                using var memory = new MemoryStream();
                await stream.AsStreamForRead().CopyToAsync(memory);
                cover = memory.ToArray();
                // O player avisa várias vezes por música. Só a imagem diz se algo mudou: o navegador manda primeiro o próprio ícone e a capa depois, com o mesmo título.
                if (load != _load || (_shown is not null && cover.AsSpan().SequenceEqual(_shown))) return;
                memory.Position = 0;
                image = new BitmapImage { DecodePixelHeight = 96 };
                await image.SetSourceAsync(memory.AsRandomAccessStream());
            }
        }
        catch (Exception e) { Log.Write("capa: " + e.Message); (image, cover) = (null, null); }
        if (load != _load) return;
        _shown = cover;
        Cover.ImageSource = image;
        NoCover.Visibility = image is null ? Visibility.Visible : Visibility.Collapsed;
        // Entre uma música e outra a capa some ou vira o ícone do navegador por um instante: espera assentar para a cor não piscar.
        await TintAsync(700);
    }

    public async Task TintAsync(int wait)
    {
        var tint = ++_tint;
        if (wait > 0) await Task.Delay(wait);
        Windows.UI.Color? color = null;
        try { if (tint == _tint && App.Settings.CoverAccent && _shown is { } cover) color = await CoverColor.FromAsync(cover); }
        catch (Exception e) { Log.Write("cor da capa: " + e.Message); }
        if (tint == _tint) ((App)Application.Current).SetCover(color);
    }

    async Task Send(Func<Session, Windows.Foundation.IAsyncOperation<bool>> command)
    {
        try { if (_session is { } s) await command(s); }
        catch (Exception e) { Log.Write("mídia: " + e.Message); }
    }

    async void Previous_Click(object sender, RoutedEventArgs e) => await Send(s => s.TrySkipPreviousAsync());
    async void Next_Click(object sender, RoutedEventArgs e) => await Send(s => s.TrySkipNextAsync());

    async void Play_Click(object sender, RoutedEventArgs e) => await Send(s =>
    {
        var info = s.GetPlaybackInfo();
        if (info.Controls.IsPlayPauseToggleEnabled) return s.TryTogglePlayPauseAsync();
        return info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing ? s.TryPauseAsync() : s.TryPlayAsync();
    });
}
