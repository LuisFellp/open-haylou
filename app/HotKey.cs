using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace S40;

// Atalhos que funcionam com qualquer programa na frente. Sem Ctrl+Alt, que é o AltGr dos teclados brasileiros.
public sealed class HotKey : Forms.NativeWindow
{
    // A posição na lista é o que fica gravado nos ajustes: novas combinações entram no fim.
    public static readonly (string Name, uint Modifiers, uint Key)[] Choices =
        [("Desligado", 0, 0), ("Ctrl + Shift + F9", 6, 0x78), ("Ctrl + Shift + F10", 6, 0x79), ("Win + Alt + N", 9, 0x4E), ("Pause", 0, 0x13),
         ("Ctrl + Shift + F6", 6, 0x75), ("Ctrl + Shift + F7", 6, 0x76), ("Ctrl + Shift + F8", 6, 0x77), ("Ctrl + Shift + F11", 6, 0x7A)];

    public static readonly (string Name, string Hint)[] Actions =
    [
        ("Atalho de ruído", "Alterna entre ANC e transparência em qualquer programa."),
        ("Atalho de curva", "Passa para a próxima curva salva. Sem curvas salvas, passa por todas."),
        ("Atalho de áudio espacial", "Liga no último modo usado, ou desliga."),
        ("Atalho de modo jogo", "Liga ou desliga o modo jogo."),
    ];

    readonly Action<int> _pressed;

    public HotKey(Action<int> pressed)
    {
        _pressed = pressed;
        CreateHandle(new Forms.CreateParams());
    }

    // Falso quando a combinação já está em uso, por outro programa ou por outra ação daqui.
    public bool Use(int action, int index)
    {
        UnregisterHotKey(Handle, action + 1);
        if (index <= 0 || index >= Choices.Length) return true;
        const uint noRepeat = 0x4000;
        return RegisterHotKey(Handle, action + 1, Choices[index].Modifiers | noRepeat, Choices[index].Key);
    }

    protected override void WndProc(ref Forms.Message m)
    {
        if (m.Msg == 0x0312) _pressed((int)m.WParam - 1);
        base.WndProc(ref m);
    }

    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint window, int id);
}
