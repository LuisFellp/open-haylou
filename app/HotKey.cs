using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace S40;

// Atalho que funciona com qualquer programa na frente. Sem Ctrl+Alt, que é o AltGr dos teclados brasileiros.
public sealed class HotKey : Forms.NativeWindow
{
    public static readonly (string Name, uint Modifiers, uint Key)[] Choices =
        [("Desligado", 0, 0), ("Ctrl + Shift + F9", 6, 0x78), ("Ctrl + Shift + F10", 6, 0x79), ("Win + Alt + N", 9, 0x4E), ("Pause", 0, 0x13)];

    readonly Action _pressed;

    public HotKey(Action pressed)
    {
        _pressed = pressed;
        CreateHandle(new Forms.CreateParams());
    }

    // Falso quando outro programa já usa a combinação.
    public bool Use(int index)
    {
        UnregisterHotKey(Handle, 1);
        if (index <= 0 || index >= Choices.Length) return true;
        const uint noRepeat = 0x4000;
        return RegisterHotKey(Handle, 1, Choices[index].Modifiers | noRepeat, Choices[index].Key);
    }

    protected override void WndProc(ref Forms.Message m)
    {
        if (m.Msg == 0x0312) _pressed();
        base.WndProc(ref m);
    }

    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint window, int id);
}
