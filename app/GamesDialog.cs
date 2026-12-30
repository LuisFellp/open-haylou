using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace S40;

public static class GamesDialog
{
    static readonly (string Name, byte Value)[] Noise = [("Desligado", 0), ("ANC", 1), ("Adaptativo", 4), ("Transparência", 2)];
    static readonly (string Name, byte Value)[] Spatial = [("Dinâmico", 0), ("Estático", 1), ("Desligado", 2)];
    static readonly (string Name, byte Value)[] Scene = [("Música", 0), ("Corrida", 1), ("Filme", 2)];

    // Verdadeiro quando algum perfil mudou.
    public static async Task<bool> ShowAsync(XamlRoot root)
    {
        var s = App.Settings;
        var hint = (Style)Application.Current.Resources["Hint"];
        var list = new StackPanel { Spacing = 8 };
        var open = GameWatch.OpenApps();
        var curves = Equalizer.All;
        var add = new ComboBox { Header = T("Adicionar um programa aberto"), PlaceholderText = T("Escolha"), HorizontalAlignment = HorizontalAlignment.Stretch };
        var changed = false;

        void Save()
        {
            changed = true;
            s.Save();
        }

        void Fill(Game? show)
        {
            list.Children.Clear();
            if (s.Games.Count == 0) list.Children.Add(new TextBlock { Text = T("Nenhum programa na lista. Abra o programa e escolha ele abaixo."), Style = hint, TextWrapping = TextWrapping.Wrap });
            foreach (var game in s.Games) list.Children.Add(Profile(game, game == show));
            add.ItemsSource = open.Where(o => s.Games.All(g => !g.Process.Equals(o, StringComparison.OrdinalIgnoreCase))).ToArray();
        }

        Expander Profile(Game game, bool expanded)
        {
            var summary = new TextBlock { Text = Summary(game), Style = hint, TextTrimming = TextTrimming.CharacterEllipsis };
            var gaming = new ToggleSwitch { IsOn = game.Gaming, Style = (Style)Application.Current.Resources["RowSwitch"] };
            gaming.Toggled += (_, _) => { game.Gaming = gaming.IsOn; Changed(); };
            var curve = Choice([T("Manter como está"), .. curves.Select(c => c.ToString())], Array.FindIndex(curves, c => c.Name == game.Curve) + 1, i => game.Curve = i > 0 ? curves[i - 1].Name : null);
            var scene = Option(Scene, game.Scene, v => game.Scene = v);
            scene.IsEnabled = game.Spatial != 2;
            var spatial = Option(Spatial, game.Spatial, v => { game.Spatial = v; scene.IsEnabled = v != 2; });
            var remove = new Button { Content = T("Remover da lista"), Margin = new(0, 12, 0, 0) };
            remove.Click += (_, _) => { s.Games.Remove(game); Save(); Fill(null); };
            var rows = new StackPanel();
            Row("Modo jogo", gaming);
            Row("Curva", curve);
            Row("Ruído", Option(Noise, game.Noise, v => game.Noise = v));
            Row("Áudio espacial", spatial);
            Row("Cena do áudio espacial", scene);
            rows.Children.Add(remove);
            return new Expander
            {
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, IsExpanded = expanded, Content = rows,
                Header = new StackPanel { Padding = new(0, 10, 0, 10), Children = { new TextBlock { Text = game.Process, TextTrimming = TextTrimming.CharacterEllipsis }, summary } },
            };

            void Changed()
            {
                summary.Text = Summary(game);
                Save();
            }

            ComboBox Choice(string[] items, int selected, Action<int> set)
            {
                var box = new ComboBox { Width = 184, ItemsSource = items, SelectedIndex = selected, VerticalAlignment = VerticalAlignment.Center };
                box.SelectionChanged += (_, _) => { if (box.SelectedIndex < 0) return; set(box.SelectedIndex); Changed(); };
                return box;
            }

            ComboBox Option((string Name, byte Value)[] values, byte? now, Action<byte?> set) =>
                Choice([T("Manter como está"), .. values.Select(v => T(v.Name))], Array.FindIndex(values, v => v.Value == now) + 1, i => set(i > 0 ? values[i - 1].Value : null));

            void Row(string name, Control control)
            {
                var row = new Grid { ColumnSpacing = 16, MinHeight = 44, ColumnDefinitions = { new(), new() { Width = GridLength.Auto } } };
                AutomationProperties.SetName(control, T(name) + ", " + game.Process);
                Grid.SetColumn(control, 1);
                row.Children.Add(new TextBlock { Text = T(name), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
                row.Children.Add(control);
                rows.Children.Add(row);
            }
        }

        string Summary(Game g)
        {
            List<string> parts = [];
            if (g.Gaming) parts.Add(T("Modo jogo"));
            if (curves.FirstOrDefault(c => c.Name == g.Curve) is { } curve) parts.Add(curve.ToString());
            if (g.Noise is { } n) parts.Add(n == 0 ? T("Ruído desligado") : T(Noise.First(v => v.Value == n).Name));
            if (g.Spatial is { } p) parts.Add(p == 2 ? T("Espacial desligado") : T("Espacial") + " " + T(Spatial.First(v => v.Value == p).Name).ToLower());
            if (g.Scene is { } c && g.Spatial != 2) parts.Add(T(Scene.First(v => v.Value == c).Name));
            return parts.Count == 0 ? T("Não muda nada") : string.Join(", ", parts);
        }

        add.SelectionChanged += async (_, _) =>
        {
            if (add.SelectedItem is not string name) return;
            var game = new Game { Process = name };
            s.Games.Add(game);
            Save();
            await Task.Yield();
            Fill(game);
        };
        Fill(null);
        await new ContentDialog
        {
            RequestedTheme = Look.Element, XamlRoot = root, Title = T("Programas"), CloseButtonText = T("Fechar"),
            Content = new ScrollViewer
            {
                Content = new StackPanel
                {
                    Spacing = 16, MinWidth = 420, Padding = new(0, 0, 16, 0),
                    Children = { new TextBlock { Text = T("Cada programa aplica o seu perfil ao abrir. Ao fechar, tudo volta ao que estava. Com dois abertos, vale o que abriu por último."), TextWrapping = TextWrapping.Wrap }, list, add },
                },
            },
        }.ShowAsync();
        return changed;
    }
}
