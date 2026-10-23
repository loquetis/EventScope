namespace EventScope;

internal readonly record struct BarItem(string Label, int Value, Color Color);

internal sealed class BarChart : Control
{
    private IReadOnlyList<BarItem> _items = Array.Empty<BarItem>();

    public BarChart()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
        Height = 48;
    }

    public void SetItems(IReadOnlyList<BarItem> items)
    {
        _items = items ?? Array.Empty<BarItem>();
        var row = RowHeight();
        Height = Math.Max(row + 8, (_items.Count == 0 ? 1 : _items.Count) * row + 8);
        Invalidate();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (_items.Count > 0)
            SetItems(_items);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        if (_items.Count == 0)
        {
            TextRenderer.DrawText(g, "No events in this result set.", Font, ClientRectangle, ScopeTheme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            return;
        }

        var row = RowHeight();
        var max = Math.Max(1, _items.Max(item => item.Value));
        var labelWidth = Math.Max(80, (int)(ClientSize.Width * 0.42));
        var countWidth = Math.Max(48, TextRenderer.MeasureText(g, max.ToString("N0"), Font).Width + 8);
        var barLeft = labelWidth + 8;
        var barRight = ClientSize.Width - countWidth - 8;
        var barMax = Math.Max(8, barRight - barLeft);

        for (var i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            var top = 4 + i * row;
            var labelRect = new Rectangle(0, top, labelWidth, row);
            TextRenderer.DrawText(g, item.Label, Font, labelRect, ScopeTheme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            var barHeight = Math.Max(8, row - 10);
            var y = top + (row - barHeight) / 2;
            var width = (int)Math.Round(barMax * (item.Value / (double)max));
            using var track = new SolidBrush(Color.FromArgb(241, 245, 249));
            using var fill = new SolidBrush(item.Color);
            g.FillRectangle(track, barLeft, y, barMax, barHeight);
            if (width > 0)
                g.FillRectangle(fill, barLeft, y, Math.Max(2, width), barHeight);

            var countRect = new Rectangle(barRight + 8, top, countWidth, row);
            TextRenderer.DrawText(g, item.Value.ToString("N0"), Font, countRect, ScopeTheme.Muted,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    private int RowHeight() => Math.Max(24, Font?.Height + 12 ?? 28);
}
