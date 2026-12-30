using System.Media;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace S40;

// O Windows não sabe quanto o headset demora para tocar. A pessoa acerta de ouvido: o clarão tem de cair junto com o estalo.
public static class SyncDialog
{
    public static async Task ShowAsync(XamlRoot root)
    {
        var gaming = App.Headset.Get(Status.Gaming) == 1;
        var s = App.Settings;
        var light = new Border { Height = 72, CornerRadius = new(8), Background = (Brush)Application.Current.Resources["CopperBrush"], Opacity = 0.08 };
        var value = new TextBlock { Text = T("{0} ms", s.Delay(gaming)), HorizontalAlignment = HorizontalAlignment.Right };
        var slider = new Slider { Minimum = 0, Maximum = 600, StepFrequency = 10, SmallChange = 10, LargeChange = 50, Value = s.Delay(gaming), IsThumbToolTipEnabled = false };
        AutomationProperties.SetName(slider, T("Atraso do espectro"));
        slider.ValueChanged += (_, e) => { s.SetDelay(gaming, (int)e.NewValue); value.Text = T("{0} ms", (int)e.NewValue); };
        using var sound = new MemoryStream(Ticks());
        using var player = new SoundPlayer(sound);
        var ticks = new ToggleButtonText(T("Tocar estalos"), T("Parar estalos"));
        ticks.Button.Click += (_, _) => { if (ticks.Button.IsChecked == true) player.PlayLooping(); else player.Stop(); };

        var last = System.Diagnostics.Stopwatch.GetTimestamp();
        void Blink(object? sender, object e)
        {
            var seconds = System.Diagnostics.Stopwatch.GetElapsedTime(last).TotalSeconds;
            last = System.Diagnostics.Stopwatch.GetTimestamp();
            light.Opacity = App.Sound.Peak(s.Delay(gaming)) > 0.02 && ticks.Button.IsChecked == true ? 1 : Math.Max(0.08, light.Opacity - seconds * 6);
        }

        CompositionTarget.Rendering += Blink;
        try
        {
            await new ContentDialog
            {
                RequestedTheme = Look.Element, XamlRoot = root, Title = T("Sincronizar o espectro"), CloseButtonText = T("Fechar"),
                Content = new StackPanel
                {
                    Spacing = 16, MinWidth = 380,
                    Children =
                    {
                        new TextBlock { Text = T("Pause a música, toque os estalos e mova até o clarão cair junto com o som."), TextWrapping = TextWrapping.Wrap },
                        light, ticks.Button, new StackPanel { Children = { value, slider } },
                        new TextBlock { Text = gaming ? T("Vale para o modo jogo ligado. Desligado, ele guarda outro valor.") : T("Vale para o modo jogo desligado. Ligado, ele guarda outro valor."), Style = (Style)Application.Current.Resources["Hint"], TextWrapping = TextWrapping.Wrap },
                    },
                },
            }.ShowAsync();
        }
        finally
        {
            CompositionTarget.Rendering -= Blink;
            player.Stop();
            s.Save();
        }
    }

    sealed class ToggleButtonText
    {
        public Microsoft.UI.Xaml.Controls.Primitives.ToggleButton Button { get; }
        public ToggleButtonText(string off, string on)
        {
            Button = new() { Content = off };
            Button.Checked += (_, _) => Button.Content = on;
            Button.Unchecked += (_, _) => Button.Content = off;
        }
    }

    // Um estalo curto por segundo, em volume moderado.
    static byte[] Ticks()
    {
        const int rate = 48000;
        using var memory = new MemoryStream();
        using var w = new BinaryWriter(memory);
        w.Write("RIFF"u8); w.Write(36 + rate * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(rate * 2);
        for (var i = 0; i < rate; i++)
        {
            var t = (i - rate / 2) / (double)rate;
            w.Write((short)(t is < 0 or > 0.03 ? 0 : 8000 * Math.Sin(2 * Math.PI * 1500 * t) * Math.Exp(-t * 180)));
        }
        return memory.ToArray();
    }
}
