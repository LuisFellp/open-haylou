using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace S40;

public static class GamesDialog
{
    public static async Task ShowAsync(XamlRoot root)
    {
        var s = App.Settings;
        var hint = (Style)Application.Current.Resources["Hint"];
        var list = new StackPanel { Spacing = 8 };
        var open = GameWatch.OpenApps();
        var curves = Equalizer.All;
        var add = new ComboBox { Header = T("Adicionar um programa aberto"), PlaceholderText = T("Escolha"), HorizontalAlignment = HorizontalAlignment.Stretch };

        void Fill()
        {
            list.Children.Clear();
            if (s.Games.Count == 0) list.Children.Add(new TextBlock { Text = T("Nenhum jogo na lista. Abra o jogo e escolha ele abaixo."), Style = hint, TextWrapping = TextWrapping.Wrap });
            foreach (var game in s.Games)
            {
                var row = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new(), new() { Width = GridLength.Auto }, new() { Width = GridLength.Auto } } };
                var curve = new ComboBox { Width = 184, ItemsSource = curves.Select(c => c.ToString()).Prepend(T("Manter a curva atual")).ToArray(), SelectedIndex = Array.FindIndex(curves, c => c.Name == game.Curve) + 1 };
                AutomationProperties.SetName(curve, T("Curva de {0}", game.Process));
                curve.SelectionChanged += (_, _) => { game.Curve = curve.SelectedIndex > 0 ? curves[curve.SelectedIndex - 1].Name : null; s.Save(); };
                var remove = new Button { Content = T("Remover") };
                AutomationProperties.SetName(remove, T("Remover {0}", game.Process));
                remove.Click += (_, _) => { s.Games.Remove(game); s.Save(); Fill(); };
                Grid.SetColumn(curve, 1);
                Grid.SetColumn(remove, 2);
                row.Children.Add(new TextBlock { Text = game.Process, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                row.Children.Add(curve);
                row.Children.Add(remove);
                list.Children.Add(row);
            }
            add.ItemsSource = open.Where(o => s.Games.All(g => !g.Process.Equals(o, StringComparison.OrdinalIgnoreCase))).ToArray();
        }

        add.SelectionChanged += async (_, _) =>
        {
            if (add.SelectedItem is not string name) return;
            s.Games.Add(new Game { Process = name });
            s.Save();
            await Task.Yield();
            Fill();
        };
        Fill();
        await new ContentDialog
        {
            XamlRoot = root, Title = T("Jogos"), CloseButtonText = T("Fechar"),
            Content = new ScrollViewer
            {
                Content = new StackPanel
                {
                    Spacing = 16, MinWidth = 420,
                    Children = { new TextBlock { Text = T("Com um destes aberto, o modo jogo liga sozinho. Ao fechar, tudo volta ao que estava."), TextWrapping = TextWrapping.Wrap }, list, add },
                },
            },
        }.ShowAsync();
    }
}
