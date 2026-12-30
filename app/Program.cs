using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace S40;

public static class Program
{
    public const string MeterArgument = "--medir-codec", SwitchArgument = "--trocar-codec", MicArgument = "--microfone", TrayArgument = "--bandeja";

    public static bool InTray { get; private set; }

    [STAThread]
    static int Main(string[] args)
    {
        if (args is [MeterArgument, var pipe]) return CodecMeter.Run(pipe);
        if (args is [SwitchArgument, var codec]) return CodecSwitch.Run(codec);
        if (args is [MicArgument, var action, var address]) return HandsFree.Run(action, address);
        InTray = args is [TrayArgument];
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(p =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            new App();
        });
        return 0;
    }
}
