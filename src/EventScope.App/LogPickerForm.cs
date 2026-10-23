using EventScope.Core;

namespace EventScope;

internal sealed class LogPickerForm : Form
{
    private readonly List<string> _all;
    private readonly HashSet<string> _checked;
    private readonly CheckedListBox _list = new();
    private readonly TextBox _search = new();
    private readonly Dictionary<string, CheckBox> _classic = new(StringComparer.OrdinalIgnoreCase);
    private bool _loading;

    public LogPickerForm(IEnumerable<string> channels, IEnumerable<string> selected)
    {
        var names = channels.Concat(selected).Concat(ChannelCatalog.ClassicLogs);
        _all = ChannelCatalog.Sort(names).ToList();
        _checked = new HashSet<string>(selected.Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name.Trim()), StringComparer.OrdinalIgnoreCase);

        Text = "Choose event logs";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = true;
        ShowInTaskbar = false;
        Font = ScopeTheme.Ui(9f);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        MinimumSize = new Size(520, 480);
        Size = new Size(640, 700);
        BackColor = Color.White;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(16)
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var intro = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(580, 0),
            ForeColor = ScopeTheme.Muted,
            Text = "System, Application, Security, and Setup are the usual starting point. Search the full channel list for Operational logs.",
            Margin = new Padding(0, 0, 0, 8)
        };

        _search.PlaceholderText = "Search channels";
        _search.Dock = DockStyle.Top;
        _search.Margin = new Padding(0, 0, 0, 8);
        _search.TextChanged += (_, _) => Rebuild();

        var classics = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = true,
            Dock = DockStyle.Top,
            Margin = new Padding(0, 0, 0, 8)
        };
        foreach (var name in ChannelCatalog.ClassicLogs)
        {
            var box = new CheckBox
            {
                Text = name,
                AutoSize = true,
                Margin = new Padding(0, 4, 16, 4),
                Checked = _checked.Contains(name)
            };
            box.CheckedChanged += (_, _) => ToggleClassic(name, box.Checked);
            _classic[name] = box;
            classics.Controls.Add(box);
        }

        _list.Dock = DockStyle.Fill;
        _list.CheckOnClick = true;
        _list.IntegralHeight = false;
        _list.BorderStyle = BorderStyle.FixedSingle;
        _list.ItemCheck += OnItemCheck;

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Fill,
            WrapContents = false,
            Margin = new Padding(0, 12, 0, 0)
        };
        var ok = new TealButton { Text = "Use selected logs", DialogResult = DialogResult.OK };
        var cancel = new GhostButton { Text = "Cancel", DialogResult = DialogResult.Cancel };
        var selectVisible = new GhostButton { Text = "Select visible" };
        var clearVisible = new GhostButton { Text = "Clear visible" };
        selectVisible.Click += (_, _) => SetVisible(true);
        clearVisible.Click += (_, _) => SetVisible(false);
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(clearVisible);
        buttons.Controls.Add(selectVisible);

        var top = new Panel { AutoSize = true, Dock = DockStyle.Top };
        top.Controls.Add(_search);
        top.Controls.Add(intro);
        intro.Dock = DockStyle.Top;
        _search.Dock = DockStyle.Top;

        root.Controls.Add(top, 0, 0);
        root.Controls.Add(classics, 0, 1);
        root.Controls.Add(_list, 0, 2);
        root.Controls.Add(buttons, 0, 3);
        Controls.Add(root);
        AcceptButton = ok;
        CancelButton = cancel;
        Rebuild();
    }

    public IReadOnlyList<string> Selected => ChannelCatalog.Sort(_checked);

    private void ToggleClassic(string name, bool check)
    {
        if (_loading)
            return;
        if (check)
            _checked.Add(name);
        else
            _checked.Remove(name);
        Rebuild();
    }

    private void OnItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (_loading)
            return;
        var name = (string)_list.Items[e.Index];
        if (e.NewValue == CheckState.Checked)
            _checked.Add(name);
        else
            _checked.Remove(name);
        if (_classic.TryGetValue(name, out var box))
        {
            _loading = true;
            box.Checked = e.NewValue == CheckState.Checked;
            _loading = false;
        }
    }

    private void SetVisible(bool check)
    {
        foreach (var name in _list.Items.Cast<string>())
        {
            if (check)
                _checked.Add(name);
            else
                _checked.Remove(name);
        }

        Rebuild();
    }

    private void Rebuild()
    {
        _loading = true;
        var visible = ChannelCatalog.Filter(_all, _search.Text);
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var name in visible)
            _list.Items.Add(name, _checked.Contains(name));
        _list.EndUpdate();
        foreach (var pair in _classic)
            pair.Value.Checked = _checked.Contains(pair.Key);
        _loading = false;
    }
}
