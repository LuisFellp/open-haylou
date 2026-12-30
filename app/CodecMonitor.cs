using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;

namespace S40;

public enum MeterState { Off, Asking, Listening, Denied, Failed }

// Format nulo com taxa maior que zero: há som passando num formato que não dá para identificar.
public sealed record CodecReading(AudioFormat? Format, int BitsPerSecond);

// Lado do app: abre o medidor com permissão de administrador e recebe as leituras dele.
public sealed class CodecMonitor
{
    CancellationTokenSource? _run;

    public MeterState State { get; private set; } = MeterState.Off;

    // Nulo quando nada está tocando.
    public CodecReading? Reading { get; private set; }

    public event Action? Changed;

    public void Start()
    {
        if (State is MeterState.Asking or MeterState.Listening) return;
        _run = new();
        Set(MeterState.Asking);
        _ = Task.Run(() => RunAsync(_run.Token));
    }

    public void Stop() => _run?.Cancel();

    async Task RunAsync(CancellationToken stop)
    {
        var end = MeterState.Failed;
        try
        {
            var name = Guid.NewGuid().ToString("N");
            using var pipe = new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            using var meter = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"{Program.MeterArgument} {name}") { UseShellExecute = true, Verb = "runas" });
            await pipe.WaitForConnectionAsync(stop).WaitAsync(TimeSpan.FromSeconds(15), stop);
            Set(MeterState.Listening);
            using var reader = new StreamReader(pipe);
            while (await reader.ReadLineAsync(stop) is { } line)
            {
                var f = line.Split('\t');
                if (f[0] == "erro")
                {
                    Log.Write("medidor: erro " + f[1]);
                    break;
                }
                Reading = f is ["som", var codec, var hz, var channels, var rate]
                    ? new(codec.Length > 0 ? new(codec, int.Parse(hz), int.Parse(channels)) : null, int.Parse(rate))
                    : null;
                Changed?.Invoke();
            }
        }
        catch (OperationCanceledException) { end = MeterState.Off; }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { end = MeterState.Denied; }
        catch (Exception e) when (e is IOException or TimeoutException or Win32Exception or FormatException) { Log.Write("medidor: " + e.Message); }
        Reading = null;
        Set(end);
    }

    void Set(MeterState s)
    {
        State = s;
        Changed?.Invoke();
    }
}
