using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace S40;

public static class FirmwareDialog
{
    // Verdadeiro quando a pessoa confirma que quer gravar.
    public static async Task<bool> ConfirmAsync(XamlRoot root, FirmwareOffer offer)
    {
        var text = new StackPanel { Spacing = 12, MaxWidth = 420 };
        void Add(string line) => text.Children.Add(new TextBlock { Text = line, TextWrapping = TextWrapping.Wrap });
        if (offer.Note.Length > 0) Add(T("O que muda, segundo a Haylou: {0}", offer.Note));
        Add(T("Leva alguns minutos e o som para enquanto isso. Deixe o headset ligado, perto do PC e conectado só nele."));
        Add(T("Se algo falhar no envio, o headset continua com a versão atual. Não dá para voltar a uma versão antiga pelo app."));
        Add(T("Este app não é da Haylou e a atualização por ele ainda não foi testada em um headset real."));
        return await new ContentDialog
        {
            RequestedTheme = Look.Element, XamlRoot = root, Title = T("Atualizar para a versão {0}?", offer.Version), Content = text,
            PrimaryButtonText = T("Atualizar headset"), CloseButtonText = T("Agora não"), DefaultButton = ContentDialogButton.Close,
        }.ShowAsync() == ContentDialogResult.Primary;
    }

    public static async Task<(FirmwareResult Result, int Code)> RunAsync(XamlRoot root, FirmwareOffer offer)
    {
        using var stop = new CancellationTokenSource();
        var ui = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        var note = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var bar = new ProgressBar { Minimum = 0, Maximum = 100, IsIndeterminate = true };
        AutomationProperties.SetName(bar, T("Progresso da atualização"));
        var dialog = new ContentDialog
        {
            RequestedTheme = Look.Element, XamlRoot = root, Title = T("Atualizando o headset"), CloseButtonText = T("Cancelar"),
            Content = new StackPanel { Spacing = 16, MinWidth = 360, Children = { note, bar } },
        };
        var done = false;
        dialog.Closing += (_, e) =>
        {
            if (done) return;
            e.Cancel = true;
            if (dialog.CloseButtonText.Length == 0) return;
            stop.Cancel();
            note.Text = T("Cancelando.");
        };

        void Show(OtaStep step, double part)
        {
            if (stop.IsCancellationRequested) return;
            bar.IsIndeterminate = step != OtaStep.Sending;
            bar.Value = part * 100;
            // Depois do envio o headset troca de versão sozinho, e parar no meio não é mais possível.
            if (step is OtaStep.Checking or OtaStep.Restarting) dialog.CloseButtonText = "";
            note.Text = step switch
            {
                OtaStep.Downloading => T("Baixando o arquivo da Haylou."),
                OtaStep.Preparing => T("Preparando o headset."),
                OtaStep.Sending => T("Enviando: {0}%. Não desligue o headset.", (int)(part * 100)),
                OtaStep.Checking => T("O headset está conferindo o arquivo. Não desligue."),
                _ => T("O headset está reiniciando. Isso leva até dois minutos."),
            };
        }

        Show(OtaStep.Downloading, 0);
        var shown = dialog.ShowAsync();
        var result = await Firmware.InstallAsync(offer, (step, part) => ui.TryEnqueue(() => Show(step, part)), stop.Token);
        done = true;
        dialog.Hide();
        await shown;
        return result;
    }

    public static (InfoBarSeverity Severity, string Text) Explain(FirmwareResult result, int code, FirmwareOffer offer) => result switch
    {
        FirmwareResult.Updated => (InfoBarSeverity.Success, T("Headset atualizado para a versão {0}.", offer.Version)),
        FirmwareResult.Canceled => (InfoBarSeverity.Informational, T("Atualização cancelada. O headset continua com a versão que tinha.")),
        FirmwareResult.Unverified => (InfoBarSeverity.Warning, T("O arquivo foi enviado, mas o headset ainda não voltou. Ligue ele e veja a versão nesta tela.")),
        _ => (InfoBarSeverity.Error, code switch
        {
            Ota.Refused + 1 => T("O headset recusou: bateria fraca. Carregue e tente de novo."),
            Ota.Refused + 3 => T("O headset recusou: ele já tem esta versão."),
            Ota.Refused + 7 => T("O headset recusou: ele está conectado a dois aparelhos. Desconecte o outro e tente de novo."),
            >= Ota.Refused and < Ota.Failed => T("O headset recusou a atualização (código {0}). Nada foi mudado.", code - Ota.Refused),
            Ota.NoBackup => T("Este headset não guarda uma cópia de segurança, então o app não atualiza ele. Use o Haylou Sound no celular."),
            _ => T("A atualização não terminou. Reinicie o headset, veja a versão nesta tela e tente de novo."),
        }),
    };
}
