using System;
using System.Windows.Forms;

// Windows sends the mouse wheel to the focused control, so after clicking a slider every wheel turn anywhere moved
// that slider instead of scrolling the page. This filter hands the wheel to the control under the pointer instead
// (only to this app's own windows); controls that don't use it pass it up to their scrollable parent.
class MouseWheelRedirect : IMessageFilter
{
    const int WM_MOUSEWHEEL = 0x020A;
    const int WM_MOUSEHWHEEL = 0x020E;

    public bool PreFilterMessage(ref Message message)
    {
        if (message.Msg != WM_MOUSEWHEEL && message.Msg != WM_MOUSEHWHEEL) return false;
        long position = message.LParam.ToInt64();
        var point = new NativeMethods.NativePoint { X = (short)(position & 0xFFFF), Y = (short)((position >> 16) & 0xFFFF) };
        IntPtr target = NativeMethods.WindowFromPoint(point);
        if (target == IntPtr.Zero || target == message.HWnd || Control.FromHandle(target) == null) return false;
        NativeMethods.SendMessage(target, message.Msg, message.WParam, message.LParam);
        return true;
    }
}
