using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Drawn at runtime at the exact tray size so the exe needs no embedded tray image.
static class TrayIcons
{
    static readonly Color TileColor = Color.FromArgb(48, 48, 48);

    // lightsOff draws the screen dark, so a glance at the tray shows that a display's light is off.
    public static Icon CreateAppIcon(bool lightsOff = false)
    {
        int size = SystemInformation.SmallIconSize.Width;
        using (var bitmap = new Bitmap(size, size))
        {
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.Clear(Color.Transparent);
                DrawAppIcon(graphics, size, !lightsOff);
            }
            IntPtr handle = bitmap.GetHicon();
            try
            {
                return (Icon)Icon.FromHandle(handle).Clone();
            }
            finally
            {
                NativeMethods.DestroyIcon(handle);
            }
        }
    }

    // A monitor whose screen is half lit, on a rounded dark tile so it reads on light and dark taskbars:
    // the whole picture (brightness, contrast, colour), not just a light switch. assets\make-icon.ps1 draws the same design.
    public static void DrawAppIcon(Graphics graphics, int size, bool lit)
    {
        using (GraphicsPath tile = Theme.RoundedRectangle(new RectangleF(0, 0, size, size), Math.Max(2f, size * 0.18f)))
        using (var background = new SolidBrush(TileColor))
            graphics.FillPath(background, tile);

        float stroke = Math.Max(1.5f, size / 11f);
        var screen = new RectangleF(size * 0.16f, size * 0.2f, size * 0.68f, size * 0.46f);
        using (GraphicsPath outline = Theme.RoundedRectangle(screen, Math.Max(1f, size * 0.06f)))
        using (var pen = new Pen(Color.White, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        using (var light = new SolidBrush(Color.White))
        {
            // The lit half is clipped to the screen's rounded shape, then the outline is drawn over both halves.
            Region previous = graphics.Clip;
            graphics.SetClip(outline);
            if (lit) graphics.FillRectangle(light, size / 2f, screen.Top, screen.Right - size / 2f, screen.Height);
            graphics.Clip = previous;
            graphics.DrawPath(pen, outline);

            float neckBottom = size * 0.79f;
            graphics.DrawLine(pen, size / 2f, screen.Bottom, size / 2f, neckBottom);
            graphics.DrawLine(pen, size * 0.34f, neckBottom, size * 0.66f, neckBottom);
        }
    }
}
