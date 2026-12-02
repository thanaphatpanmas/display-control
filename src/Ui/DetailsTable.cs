using System.Windows.Forms;

// A card of "label  value" rows, like Windows Settings → Display information. Values are selectable so they can be copied.
class DetailsTable
{
    const int LabelColumn = 180;
    const int RowHeight = 34;

    readonly TableLayoutPanel table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
    readonly CardPanel card = new CardPanel();

    public DetailsTable()
    {
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, DisplayScale.Scale(LabelColumn)));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        card.Controls.Add(table);
        FitCard();
    }

    public Control Card { get { return card; } }

    public void AddDetail(string labelKey, string value)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, DisplayScale.Scale(RowHeight)));
        int gap = DisplayScale.Scale(7);
        table.Controls.Add(new Label { Text = Loc.T(labelKey), AutoSize = true, ForeColor = Theme.SecondaryText, UseMnemonic = false, Margin = new Padding(0, gap, 0, 0) }, 0, row);
        table.Controls.Add(new TextBox
        {
            Text = value,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Card,
            ForeColor = Theme.Text,
            Font = Theme.Body,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, gap, 0, 0),
            TabStop = false
        }, 1, row);
        FitCard();
    }

    // Rows have a fixed height, so the card's height is known without waiting for a layout pass.
    void FitCard()
    {
        card.Height = table.RowCount * DisplayScale.Scale(RowHeight) + card.Padding.Vertical;
    }
}
