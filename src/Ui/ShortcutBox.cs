using System;
using System.Collections.Generic;
using System.Windows.Forms;

// A field that records a keyboard shortcut: click it, press the keys (with Ctrl and/or Alt), and it shows them as
// "Ctrl + Alt + L". Backspace or Delete clears it. Tab still moves on.
class ShortcutBox : TextBox
{
    Keys shortcut;

    public event EventHandler ShortcutChanged;

    // True while any ShortcutBox has focus, so the registered shortcut doesn't act while a new one is being typed.
    public static bool IsEditing { get; private set; }

    public ShortcutBox()
    {
        ReadOnly = true;
        ShortcutsEnabled = false;
        TextAlign = HorizontalAlignment.Center;
        Cursor = Theme.HandCursor;
    }

    public Keys Shortcut
    {
        get { return shortcut; }
        set { shortcut = value; Text = Describe(value); }
    }

    // A shortcut needs Ctrl or Alt and one ordinary key, so it can't swallow normal typing.
    public static bool IsValid(Keys keys)
    {
        Keys key = keys & Keys.KeyCode;
        bool hasModifier = (keys & (Keys.Control | Keys.Alt)) != 0;
        bool isModifierOnly = key == Keys.ControlKey || key == Keys.Menu || key == Keys.ShiftKey || key == Keys.LWin || key == Keys.RWin || key == Keys.None;
        return hasModifier && !isModifierOnly && (keys & ~(Keys.KeyCode | Keys.Modifiers)) == 0;
    }

    public static string Describe(Keys keys)
    {
        if (keys == Keys.None) return Loc.T("shortcut.none");
        var parts = new List<string>();
        if ((keys & Keys.Control) != 0) parts.Add("Ctrl");
        if ((keys & Keys.Alt) != 0) parts.Add("Alt");
        if ((keys & Keys.Shift) != 0) parts.Add("Shift");
        Keys key = keys & Keys.KeyCode;
        parts.Add(key >= Keys.D0 && key <= Keys.D9 ? ((int)(key - Keys.D0)).ToString() : new KeysConverter().ConvertToInvariantString(key));
        return string.Join(" + ", parts.ToArray());
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        Keys key = keyData & Keys.KeyCode;
        if (keyData == Keys.Tab || keyData == (Keys.Tab | Keys.Shift)) return base.ProcessCmdKey(ref msg, keyData);
        if (keyData == Keys.Back || keyData == Keys.Delete) Change(Keys.None);
        else if (IsValid(keyData)) Change(keyData);
        // Anything else (a modifier on its own, a key without Ctrl/Alt) is swallowed so the box keeps its text.
        return key != Keys.Tab;
    }

    void Change(Keys keys)
    {
        if (keys == shortcut) return;
        Shortcut = keys;
        if (ShortcutChanged != null) ShortcutChanged(this, EventArgs.Empty);
    }

    protected override void OnGotFocus(EventArgs e) { IsEditing = true; base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { IsEditing = false; base.OnLostFocus(e); }

    protected override void Dispose(bool disposing)
    {
        if (disposing && Focused) IsEditing = false;
        base.Dispose(disposing);
    }
}
