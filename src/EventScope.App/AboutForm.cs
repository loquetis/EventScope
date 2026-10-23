using EventScope.Core;

namespace EventScope;

internal sealed class AboutForm : Form
{
    public AboutForm()
    {
        Text = "About EventScope";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        Font = ScopeTheme.Ui(9f);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        BackColor = Color.White;
        MinimumSize = new Size(440, 300);
        Padding = new Padding(20);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Dock = DockStyle.Fill
        };

        var mark = new HeaderMark { Size = new Size(36, 36), Margin = new Padding(0, 0, 0, 8) };
        var title = new Label
        {
            Text = AppInfo.Name,
            AutoSize = true,
            Font = ScopeTheme.Ui(18f, FontStyle.Bold),
            ForeColor = ScopeTheme.Navy,
            Margin = new Padding(0, 0, 0, 2)
        };
        var version = new Label
        {
            Text = "Version " + AppInfo.Version,
            AutoSize = true,
            ForeColor = ScopeTheme.Muted,
            Margin = new Padding(0, 0, 0, 12)
        };
        var body = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(420, 0),
            Text =
                "Search Windows event logs on this computer or a remote one.\r\n\r\n" +
                "EventScope is part of the Scope family, with " + AppInfo.Family + ".\r\n\r\n" +
                "Filters are sent to the event log service as XPath, so large logs stay responsive. " +
                "Reading stops at the limit you set. The Security log requires an administrator.\r\n\r\n" +
                "This build is a self-contained .NET 8 application for 64-bit Windows 10 and Windows 11. No installer."
        };
        var ok = new TealButton { Text = "OK", DialogResult = DialogResult.OK, Margin = new Padding(0, 16, 0, 0) };
        stack.Controls.Add(mark);
        stack.Controls.Add(title);
        stack.Controls.Add(version);
        stack.Controls.Add(body);
        stack.Controls.Add(ok);
        Controls.Add(stack);
        AcceptButton = ok;
        CancelButton = ok;
    }
}

internal static class Prompt
{
    public static string? Ask(IWin32Window owner, string title, string label, string initial)
    {
        using var form = new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.CenterParent,
            Font = ScopeTheme.Ui(9f),
            AutoScaleMode = AutoScaleMode.Dpi,
            AutoScaleDimensions = new SizeF(96f, 96f),
            MinimumSize = new Size(420, 180),
            ClientSize = new Size(440, 168),
            BackColor = Color.White
        };
        var text = new Label
        {
            Text = label,
            AutoSize = true,
            MaximumSize = new Size(400, 0),
            Location = new Point(16, 16)
        };
        var box = new TextBox { Text = initial, Location = new Point(16, 48), Width = 400, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
        var ok = new TealButton { Text = "Save", DialogResult = DialogResult.OK, Location = new Point(236, 96) };
        var cancel = new GhostButton { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(324, 96) };
        form.Controls.Add(text);
        form.Controls.Add(box);
        form.Controls.Add(ok);
        form.Controls.Add(cancel);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        form.Shown += (_, _) => box.SelectAll();
        return form.ShowDialog(owner) == DialogResult.OK ? box.Text.Trim() : null;
    }
}
