using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;

namespace S40;

// Marca o ritmo quando há limite de quadros. O evento de desenho do Windows acorda o app a cada quadro do monitor, mesmo para não fazer nada.
public sealed class Pacer
{
    volatile bool _stopped;
    int _waiting;

    public Pacer(DispatcherQueue ui, int frames, Action draw) =>
        new Thread(() => Run(ui, Stopwatch.Frequency / frames, draw)) { IsBackground = true, Name = "quadros" }.Start();

    public void Stop() => _stopped = true;

    void Run(DispatcherQueue ui, long step, Action draw)
    {
        // Os relógios comuns andam de 15 em 15 ms, pouco para 60 quadros.
        const uint highResolution = 2, all = 0x1F0003;
        var timer = CreateWaitableTimerEx(0, 0, highResolution, all);
        var due = Stopwatch.GetTimestamp();
        while (!_stopped)
        {
            var now = Stopwatch.GetTimestamp();
            due = Math.Max(due + step, now);
            var wait = -(due - now) * 10_000_000 / Stopwatch.Frequency;
            if (timer == 0 || !SetWaitableTimer(timer, wait, 0, 0, 0, false)) Thread.Sleep((int)(-wait / 10_000));
            else WaitForSingleObject(timer, 1000);
            // Se a tela estiver ocupada, pula o quadro em vez de formar fila.
            if (_stopped || Interlocked.Exchange(ref _waiting, 1) == 1) continue;
            if (!ui.TryEnqueue(() => { Volatile.Write(ref _waiting, 0); if (!_stopped) draw(); })) break;
        }
        if (timer != 0) CloseHandle(timer);
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateWaitableTimerExW")] static extern nint CreateWaitableTimerEx(nint security, nint name, uint flags, uint access);
    [DllImport("kernel32.dll")] static extern bool SetWaitableTimer(nint timer, in long due, int period, nint done, nint state, bool resume);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(nint handle, uint ms);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint handle);
}
