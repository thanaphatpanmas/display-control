using System.Drawing;
using System.Windows.Forms;

// A rounded card that holds other controls (details table, match-point list), for content that isn't one SettingCard row.
class CardPanel : Panel
{
    const int CornerRadius = 6;

    public CardPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        int padding = DisplayScale.Scale(16);
        Padding = new Padding(padding, DisplayScale.Scale(10), padding, DisplayScale.Scale(10));
        Margin = new Padding(0, 0, 0, DisplayScale.Scale(4));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Background);
        Theme.FillRounded(e.Graphics, new Rectangle(0, 0, Width, Height), DisplayScale.Scale(CornerRadius), Theme.Card, Theme.CardBorder);
    }
}
