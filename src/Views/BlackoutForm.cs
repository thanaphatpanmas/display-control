using System;
using System.Drawing;
using System.Windows.Forms;

// Covers one display in black while its light is off, so on top of the lowest backlight the screen shows nothing.
// Like a switched-off screen it takes no clicks or focus: they go to the windows underneath.
class BlackoutForm : Form
{
    const int WS_EX_TOPMOST = 0x8;
    const int WS_EX_TRANSPARENT = 0x20;
    const int WS_EX_TOOLWINDOW = 0x80;
    const int WS_EX_LAYERED = 0x80000;
    const int WS_EX_NOACTIVATE = 0x08000000;
    const int LWA_ALPHA = 0x2;

    public BlackoutForm(Rectangle bounds)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.Black;
        Bounds = bounds;
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            // Click-through needs a layered window; it is made fully opaque once its handle exists.
            parameters.ExStyle |= WS_EX_TOPMOST | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_NOACTIVATE;
            return parameters;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.SetLayeredWindowAttributes(Handle, 0, 255, LWA_ALPHA);
    }
}
