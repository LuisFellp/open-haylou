using System.ComponentModel;
using System.Diagnostics;

namespace S40;

public enum ElevatedResult { Done, Denied, Failed }

// Abre este mesmo programa como administrador para uma tarefa só. O app em si roda sem essa permissão.
public static class Elevated
{
    public static async Task<ElevatedResult> RunAsync(params string[] args)
    {
        try
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
            foreach (var a in args) start.ArgumentList.Add(a);
            using var helper = await Task.Run(() => Process.Start(start));
            if (helper is null) return ElevatedResult.Failed;
            await helper.WaitForExitAsync();
            return helper.ExitCode == 0 ? ElevatedResult.Done : ElevatedResult.Failed;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { return ElevatedResult.Denied; }
        catch (Win32Exception e)
        {
            Log.Write("administrador: " + e.Message);
            return ElevatedResult.Failed;
        }
    }
}
