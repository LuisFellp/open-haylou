using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace S40;

public sealed partial class HiddenPanel : UserControl
{
    // Write: id do comando 08, ou da configuração F2 quando Config é verdadeiro. Read: tipo do comando 09, ou a mesma configuração.
    sealed record Hidden(string Name, string Hint, bool Config, byte Write, byte Read, (string Name, byte Value)[] Values);

    static readonly (string, byte)[] Switch = [("Desligado", 0), ("Ligado", 1)];

    // Ids e valores tirados do app original (Haylou Sound 1.5.8).
    static readonly Hidden[] Options =
    [
        new("Desligamento automático", "O S40 recusou nos nossos testes.", false, 0x00, 0x05, [("Nunca", 255), ("30 minutos", 1), ("1 hora", 2), ("3 horas", 6), ("5 horas", 10)]),
        new("Pausar ao tirar da cabeça", "O S40 recusou nos nossos testes.", false, 0x06, 0x0A, Switch),
        new("Detecção de uso", "O S40 recusou nos nossos testes.", false, 0x0D, 0x15, Switch),
        new("Anti-vazamento de som", "O S40 recusou nos nossos testes.", false, 0x07, 0x0F, Switch),
        new("Modo sono", "Efeito desconhecido.", true, 0x0F, 0x0F, Switch),
        new("Atender chamadas sozinho", "Efeito desconhecido.", true, 0x03, 0x03, Switch),
    ];

    static readonly (string Name, byte Code)[] Functions =
        [("Assistente de voz", 0), ("Tocar ou pausar", 1), ("Faixa anterior", 2), ("Próxima faixa", 3), ("Aumentar volume", 4), ("Diminuir volume", 5), ("Trocar ruído", 6), ("Modo jogo", 7), ("Nenhuma", 255)];

    readonly Dictionary<Hidden, (ComboBox Box, TextBlock Note)> _rows = [];
    bool _loading;

    static Headset H => App.Headset;
    static Settings S => App.Settings;

    public HiddenPanel()
    {
        InitializeComponent();
        foreach (var o in Options)
        {
            var note = new TextBlock { Text = T(o.Hint), Style = (Style)Application.Current.Resources["Hint"], TextWrapping = TextWrapping.Wrap };
            var box = new ComboBox { Width = 184, VerticalAlignment = VerticalAlignment.Center, ItemsSource = o.Values.Select(v => T(v.Name)).ToArray(), PlaceholderText = T("Sem leitura"), IsEnabled = false };
            AutomationProperties.SetName(box, T(o.Name));
            box.SelectionChanged += async (_, _) => await ChangedAsync(o);
            var row = new Grid { Style = (Style)Application.Current.Resources["Row"], ColumnDefinitions = { new(), new() { Width = GridLength.Auto } } };
            row.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = T(o.Name), TextWrapping = TextWrapping.Wrap }, note } });
            Grid.SetColumn(box, 1);
            row.Children.Add(box);
            Rows.Children.Add(row);
            _rows[o] = (box, note);
        }
        Function.ItemsSource = Functions.Select(f => T(f.Name)).ToArray();
        ShowUndo();
    }

    public async Task LoadAsync()
    {
        foreach (var o in Options) Show(o, await ReadAsync(o));
    }

    static async Task<int?> ReadAsync(Hidden o) => o.Config
        ? await H.ReadConfigAsync(o.Read) is [var v, ..] ? v : null
        : await H.ReadRawStatusAsync(o.Read);

    static Task<bool> WriteAsync(Hidden o, byte value) => o.Config ? H.WriteConfigAsync(o.Write, value) : H.WriteOptionAsync(o.Write, value);

    void Show(Hidden o, int? value)
    {
        _loading = true;
        var (box, _) = _rows[o];
        box.IsEnabled = value is not null;
        box.PlaceholderText = value is null ? T("Sem leitura") : T("Valor {0}", value);
        box.SelectedIndex = Array.FindIndex(o.Values, v => v.Value == value);
        _loading = false;
    }

    static string NameOf(Hidden o, int? value) => o.Values.Where(v => v.Value == value).Select(v => T(v.Name)).FirstOrDefault() ?? (value is null ? T("Sem leitura") : T("Valor {0}", value));

    async Task ChangedAsync(Hidden o)
    {
        var (box, note) = _rows[o];
        if (_loading || box.SelectedIndex < 0) return;
        var wanted = o.Values[box.SelectedIndex].Value;
        await Task.Yield();
        box.IsEnabled = false;
        note.Text = T("Enviando ao headset.");
        if (await ReadAsync(o) is { } before && S.HiddenBefore.TryAdd(o.Name, before)) S.Save();
        var accepted = await WriteAsync(o, wanted);
        var now = await ReadAsync(o);
        note.Text = !accepted ? T("O headset recusou ou não respondeu.")
            : now is null ? T("Enviado, mas o headset não informou o resultado.")
            : now == wanted ? T("O headset guardou a mudança. Veja se algo mudou no uso.")
            : T("O headset ignorou: continua em \"{0}\".", NameOf(o, now));
        if (now is { } n && S.HiddenBefore.TryGetValue(o.Name, out var first) && first == n && S.HiddenBefore.Remove(o.Name)) S.Save();
        Show(o, now);
        ShowUndo();
    }

    void ShowUndo()
    {
        UndoButton.IsEnabled = S.HiddenBefore.Count > 0;
        UndoNote.Text = S.HiddenBefore.Count > 0 ? T("Mudadas: {0}.", string.Join(", ", S.HiddenBefore.Keys.Select(k => T(k)))) : T("Nenhuma opção oculta foi mudada.");
    }

    async void Undo_Click(object sender, RoutedEventArgs e)
    {
        UndoButton.IsEnabled = false;
        foreach (var o in Options)
        {
            if (!S.HiddenBefore.TryGetValue(o.Name, out var before)) continue;
            await WriteAsync(o, (byte)before);
            var now = await ReadAsync(o);
            Show(o, now);
            _rows[o].Note.Text = now == before ? T("De volta ao que estava.") : T("Não voltou. Tente de novo.");
            if (now == before) S.HiddenBefore.Remove(o.Name);
        }
        S.Save();
        ShowUndo();
    }

    void Function_SelectionChanged(object sender, SelectionChangedEventArgs e) => SendButton.IsEnabled = Function.SelectedIndex >= 0;

    // Confirmação num painel preso ao botão: estas opções já ficam dentro de uma janela de diálogo.
    void Send_Click(object sender, RoutedEventArgs e)
    {
        var send = new Button { Content = T("Enviar mesmo assim"), HorizontalAlignment = HorizontalAlignment.Stretch };
        var flyout = new Flyout
        {
            Content = new StackPanel
            {
                Width = 300, Spacing = 12,
                Children =
                {
                    new TextBlock { Text = T("Mudar a função dos botões?"), Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = T("O headset não informa a função atual, então o app não consegue voltar atrás. Isto ainda não foi testado no S40."), TextWrapping = TextWrapping.Wrap },
                    send,
                },
            },
        };
        send.Click += async (_, _) => { flyout.Hide(); await SendAsync(); };
        flyout.ShowAt(SendButton);
    }

    async Task SendAsync()
    {
        var f = Functions[Function.SelectedIndex].Code;
        // Tipo de toque, lado esquerdo e lado direito.
        var ok = await H.WriteConfigAsync(0x02, (byte)(Gesture.SelectedIndex + 1), f, f);
        var now = await H.ReadConfigAsync(0x02);
        ButtonNote.Text = (ok ? T("Enviado. Teste os botões.") : T("O headset recusou ou não respondeu.")) + (now is { Length: > 0 } ? " " + T("Leitura: {0}.", Convert.ToHexString(now)) : "");
    }
}
