using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace S40;

public enum Theme { Windows, Light, Dark, Black }

// Tema das janelas. O preto é o escuro sobre fundo preto puro: numa tela OLED, esses pontos ficam apagados.
public static class Look
{
    public static readonly string[] Names = ["Igual ao Windows", "Claro", "Escuro", "Preto (OLED)"];

    public static ElementTheme Element => App.Settings.Theme switch
    {
        Theme.Light => ElementTheme.Light,
        Theme.Dark or Theme.Black => ElementTheme.Dark,
        _ => ElementTheme.Default,
    };

    public static void Dress(Window window, Panel root)
    {
        // No alto contraste quem escolhe o fundo é o Windows.
        var black = App.Settings.Theme == Theme.Black && !new global::Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        root.RequestedTheme = Element;
        root.Background = black ? new SolidColorBrush(Colors.Black) : null;
        if (black) window.SystemBackdrop = null;
        else if (window.SystemBackdrop is null) window.SystemBackdrop = new DesktopAcrylicBackdrop();
        window.AppWindow.TitleBar.PreferredTheme = Element switch { ElementTheme.Light => TitleBarTheme.Light, ElementTheme.Dark => TitleBarTheme.Dark, _ => TitleBarTheme.UseDefaultAppMode };
        foreach (var dialog in Dialogs(root)) dialog.RequestedTheme = Element;
    }

    // Um diálogo aberto não herda o tema da janela.
    public static IEnumerable<ContentDialog> Dialogs(UIElement root) =>
        root.XamlRoot is null ? [] : VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Select(p => p.Child).OfType<ContentDialog>();
}
