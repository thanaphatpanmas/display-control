using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// A slider that moves one unit per arrow key (PageUp/PageDown: 10) and ignores the wheel, which scrolls the page
// instead. TrackBar is avoided because its wheel and keyboard steps follow system settings and it cannot be themed.
class UnitSlider : Control
{
    const int PageStep = 10;

    // Monitor settings always start at 0.
    const int minimum = 0;
    int maximum = 100;
    int value;
    bool dragging;
    bool isHovered;

    // Raised for changes made by the user, not for changes made through Value.
    public event EventHandler ValueChangedByUser;

    public UnitSlider()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.Selectable, true);
        TabStop = true;
        Height = DisplayScale.Scale(28);
        AccessibleRole = AccessibleRole.Slider;
        Cursor = Theme.HandCursor;
    }

    public int Maximum
    {
        get { return maximum; }
        set
        {
            maximum = Math.Max(minimum, value);
            this.value = Math.Min(this.value, maximum);
            Invalidate();
        }
    }

    public int Value
    {
        get { return value; }
        set
        {
            int clamped = Math.Max(minimum, Math.Min(maximum, value));
            if (clamped == this.value) return;
            this.value = clamped;
            AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
            Invalidate();
        }
    }

    // Moves by a number of units as if the user did it; returns true when the value changed.
    public bool StepBy(int units)
    {
        return SetByUser(value + units);
    }

    bool SetByUser(int newValue)
    {
        int before = value;
        Value = newValue;
        if (value == before) return false;
        if (ValueChangedByUser != null) ValueChangedByUser(this, EventArgs.Empty);
        return true;
    }

    int ThumbDiameter { get { return DisplayScale.Scale(18); } }

    Rectangle TrackBounds
    {
        get
        {
            int inset = ThumbDiameter / 2 + 1;
            int thickness = Math.Max(2, DisplayScale.Scale(4));
            return new Rectangle(inset, (Height - thickness) / 2, Math.Max(1, Width - 2 * inset), thickness);
        }
    }

    int ThumbCenterX
    {
        get
        {
            Rectangle track = TrackBounds;
            return track.Left + (int)Math.Round(track.Width * (maximum == minimum ? 0 : (value - minimum) / (double)(maximum - minimum)));
        }
    }

    // Windows 11 slider: accent fill up to the thumb, a ring thumb whose dot grows while hovered and shrinks while dragged.
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics graphics = e.Graphics;
        graphics.Clear(Parent != null ? Parent.BackColor : Theme.Background);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle track = TrackBounds;
        int thumbX = ThumbCenterX;
        Color fill = Enabled ? Theme.Accent : Theme.DisabledText;

        Theme.FillRounded(graphics, track, track.Height / 2f, Enabled ? Theme.SecondaryText : Theme.ControlBorder, Color.Transparent);
        var done = new Rectangle(track.Left, track.Top, Math.Max(track.Height, thumbX - track.Left), track.Height);
        Theme.FillRounded(graphics, done, track.Height / 2f, fill, Color.Transparent);

        int diameter = ThumbDiameter;
        var thumb = new Rectangle(thumbX - diameter / 2, (Height - diameter) / 2, diameter, diameter);
        using (var ring = new SolidBrush(Theme.Control))
            graphics.FillEllipse(ring, thumb);
        using (var border = new Pen(Theme.ControlBorder))
            graphics.DrawEllipse(border, thumb);
        float dot = diameter * (dragging ? 0.45f : isHovered ? 0.65f : 0.55f);
        using (var center = new SolidBrush(fill))
            graphics.FillEllipse(center, thumbX - dot / 2f, (Height - dot) / 2f, dot, dot);

        if (Focused && ShowFocusCues)
            using (var focus = new Pen(Theme.Text, 1.5f))
            using (GraphicsPath path = Theme.RoundedRectangle(new RectangleF(1, 1, Width - 3, Height - 3), DisplayScale.Scale(4)))
                graphics.DrawPath(focus, path);
    }

    int ValueAt(int x)
    {
        Rectangle track = TrackBounds;
        double fraction = Math.Max(0, Math.Min(1, (x - track.Left) / (double)track.Width));
        return minimum + (int)Math.Round(fraction * (maximum - minimum));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || !Enabled) return;
        Focus();
        dragging = true;
        Capture = true;
        SetByUser(ValueAt(e.X));
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragging) SetByUser(ValueAt(e.X));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        dragging = false;
        Capture = false;
        Invalidate();
    }

    protected override bool IsInputKey(Keys keyData)
    {
        switch (keyData & Keys.KeyCode)
        {
            case Keys.Left:
            case Keys.Right:
            case Keys.Up:
            case Keys.Down:
                return true;
        }
        return base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.KeyCode)
        {
            case Keys.Left:
            case Keys.Down: StepBy(-1); break;
            case Keys.Right:
            case Keys.Up: StepBy(1); break;
            case Keys.PageDown: StepBy(-PageStep); break;
            case Keys.PageUp: StepBy(PageStep); break;
            case Keys.Home: SetByUser(minimum); break;
            case Keys.End: SetByUser(maximum); break;
            default: return;
        }
        e.Handled = true;
    }

    protected override void OnMouseEnter(EventArgs e) { isHovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { isHovered = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override AccessibleObject CreateAccessibilityInstance()
    {
        return new SliderAccessibleObject(this);
    }

    class SliderAccessibleObject : ControlAccessibleObject
    {
        readonly UnitSlider slider;

        public SliderAccessibleObject(UnitSlider owner) : base(owner)
        {
            slider = owner;
        }

        public override string Value
        {
            get { return slider.Value + " / " + slider.Maximum; }
        }
    }
}
