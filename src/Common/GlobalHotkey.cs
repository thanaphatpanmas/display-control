using System;
using System.Windows.Forms;

// One system-wide keyboard shortcut (RegisterHotKey), received by a hidden message-only window.
class GlobalHotkey : NativeWindow, IDisposable
{
    const int WM_HOTKEY = 0x0312;
    const int HotkeyId = 1;
    const uint ModAlt = 0x1, ModControl = 0x2, ModShift = 0x4, ModNoRepeat = 0x4000;
    static readonly IntPtr MessageOnlyParent = new IntPtr(-3);

    bool isRegistered;

    public event Action Pressed;

    public GlobalHotkey()
    {
        CreateHandle(new CreateParams { Parent = MessageOnlyParent });
    }

    // Replaces the current shortcut; Keys.None just removes it. False when another app already owns the combination.
    public bool Register(Keys keys)
    {
        Unregister();
        if (keys == Keys.None) return true;
        uint modifiers = ModNoRepeat;
        if ((keys & Keys.Alt) != 0) modifiers |= ModAlt;
        if ((keys & Keys.Control) != 0) modifiers |= ModControl;
        if ((keys & Keys.Shift) != 0) modifiers |= ModShift;
        isRegistered = NativeMethods.RegisterHotKey(Handle, HotkeyId, modifiers, (uint)(keys & Keys.KeyCode));
        return isRegistered;
    }

    void Unregister()
    {
        if (isRegistered) NativeMethods.UnregisterHotKey(Handle, HotkeyId);
        isRegistered = false;
    }

    protected override void WndProc(ref Message m)
    {
        // While the shortcut is being changed, pressing the old one must not switch the lights.
        if (m.Msg == WM_HOTKEY && Pressed != null && !ShortcutBox.IsEditing) Pressed();
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        Unregister();
        DestroyHandle();
    }
}
