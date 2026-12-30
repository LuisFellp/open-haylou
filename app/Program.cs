using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace S40;

public static class Program
{
    public const string MeterArgument = "--medir-codec", SwitchArgument = "--trocar-codec";

    [STAThread]
    static int Main(string[] args)
    {
        if (args is [MeterArgument, var pipe]) return CodecMeter.Run(pipe);
        if (args is [SwitchArgument, var codec]) return CodecSwitch.Run(codec);
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(p =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            new App();
        });
        return 0;
    }
}
