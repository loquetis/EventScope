using System.Drawing.Drawing2D;

namespace EventScope;

internal static class ScopeTheme
{
    public static readonly Color Navy = Color.FromArgb(11, 31, 58);
    public static readonly Color Teal = Color.FromArgb(13, 148, 136);
    public static readonly Color TealDark = Color.FromArgb(15, 118, 110);
    public static readonly Color TealSoft = Color.FromArgb(204, 251, 241);
    public static readonly Color Canvas = Color.FromArgb(241, 245, 249);
    public static readonly Color Ink = Color.FromArgb(15, 23, 42);
    public static readonly Color Muted = Color.FromArgb(71, 85, 105);
    public static readonly Color Line = Color.FromArgb(226, 232, 240);
    public static readonly Color Tagline = Color.FromArgb(186, 210, 232);
    public static readonly Color DangerBack = Color.FromArgb(254, 242, 242);
    public static readonly Color DangerText = Color.FromArgb(153, 27, 27);
    public static readonly Color WarnBack = Color.FromArgb(255, 251, 235);
    public static readonly Color WarnText = Color.FromArgb(146, 64, 14);
    public static readonly Color HeaderInk = Color.FromArgb(15, 39, 68);

    private static string? _sans;
    private static string? _mono;

    public static Font Ui(float size, FontStyle style = FontStyle.Regular) =>
        new(Sans(), size, style, GraphicsUnit.Point);

    public static Font Mono(float size) =>
        new(MonoFamily(), size, FontStyle.Regular, GraphicsUnit.Point);

    public static Color LevelColor(string displayName) => displayName switch
    {
        "Critical" => Color.FromArgb(159, 18, 57),
        "Error" => Color.FromArgb(220, 38, 38),
        "Warning" => Color.FromArgb(217, 119, 6),
        "Verbose" => Color.FromArgb(100, 116, 139),
        _ => Color.FromArgb(2, 132, 199)
    };

    private static string Sans()
    {
        if (_sans is not null)
            return _sans;
        foreach (var name in new[] { "Segoe UI", "Tahoma", "Microsoft Sans Serif", "Arial", "Liberation Sans", "DejaVu Sans" })
        {
            if (FamilyExists(name))
                return _sans = name;
        }

        return _sans = FontFamily.GenericSansSerif.Name;
    }

    private static string MonoFamily()
    {
        if (_mono is not null)
            return _mono;
        foreach (var name in new[] { "Cascadia Mono", "Consolas", "Courier New", "Liberation Mono", "DejaVu Sans Mono" })
        {
            if (FamilyExists(name))
                return _mono = name;
        }

        return _mono = FontFamily.GenericMonospace.Name;
    }

    private static bool FamilyExists(string name)
    {
        try
        {
            using var font = new Font(name, 9f, FontStyle.Regular, GraphicsUnit.Point);
            return font.Name.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                   font.FontFamily.Name.Equals(name, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}

internal class TealButton : Button
{
    public TealButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 1;
        FlatAppearance.BorderColor = ScopeTheme.Teal;
        FlatAppearance.MouseOverBackColor = ScopeTheme.TealDark;
        FlatAppearance.MouseDownBackColor = Color.FromArgb(17, 94, 89);
        BackColor = ScopeTheme.Teal;
        ForeColor = Color.White;
        Cursor = Cursors.Hand;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        MinimumSize = new Size(96, 34);
        Padding = new Padding(12, 6, 12, 6);
        UseVisualStyleBackColor = false;
    }
}

internal class GhostButton : Button
{
    public GhostButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderColor = ScopeTheme.Teal;
        FlatAppearance.BorderSize = 1;
        FlatAppearance.MouseOverBackColor = ScopeTheme.TealSoft;
        BackColor = Color.White;
        ForeColor = ScopeTheme.TealDark;
        Cursor = Cursors.Hand;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        MinimumSize = new Size(72, 32);
        Padding = new Padding(10, 5, 10, 5);
        UseVisualStyleBackColor = false;
    }
}

internal sealed class HeaderBar : Panel
{
    public HeaderBar()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        BackColor = ScopeTheme.Navy;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var thickness = Math.Max(3, Height / 22);
        using var brush = new SolidBrush(ScopeTheme.Teal);
        e.Graphics.FillRectangle(brush, 0, Height - thickness, Width, thickness);
    }
}

internal sealed class HeaderMark : Control
{
    public HeaderMark()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Size = new Size(36, 36);
        BackColor = ScopeTheme.Navy;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
        using var background = new SolidBrush(ScopeTheme.Teal);
        using var path = Rounded(rect, Math.Max(4, Width / 5));
        g.FillPath(background, path);
        using var pen = new Pen(Color.White, Math.Max(1.5f, Width / 16f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        var left = Width * 0.22f;
        g.DrawLine(pen, left, Height * 0.32f, Width * 0.78f, Height * 0.32f);
        g.DrawLine(pen, left, Height * 0.50f, Width * 0.62f, Height * 0.50f);
        g.DrawLine(pen, left, Height * 0.68f, Width * 0.48f, Height * 0.68f);
    }

    private static GraphicsPath Rounded(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        var d = radius * 2;
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
