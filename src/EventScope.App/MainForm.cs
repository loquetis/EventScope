using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using EventScope.Core;

namespace EventScope;

internal sealed class MainForm : Form
{
    private const int CueBanner = 0x1501;

    private readonly LaunchOptions _options;
    private readonly IEventLogSource _source;
    private readonly List<string> _logs = ["System", "Application", "Security", "Setup"];
    private readonly Dictionary<EventLevel, CheckBox> _levels = new();
    private readonly List<Control> _filterItems = new();
    private readonly ToolTip _tips = new();
    private readonly List<EventRecord> _results = new();
    private readonly Dictionary<string, Button> _quickButtons = new(StringComparer.OrdinalIgnoreCase);

    private IReadOnlyList<ChannelSpec>? _plan;
    private EventSortColumn _sort = EventSortColumn.Time;
    private bool _sortDescending = true;
    private int _page;
    private int _generation;
    private bool _binding;
    private bool _suppressEventIds;
    private bool _searched;
    private CancellationTokenSource? _searchCts;

    private HeaderBar _header = null!;
    private Label _title = null!;
    private Label _tagline = null!;
    private Label _version = null!;
    private Button _about = null!;
    private SplitContainer _outer = null!;
    private bool _outerPlaced;
    private int _columnLayoutDepth;
    private FlowLayoutPanel _quick = null!;
    private Panel _scroll = null!;
    private FlowLayoutPanel _stack = null!;
    private TextBox _computer = null!;
    private CheckBox _useCredentials = null!;
    private TextBox _domain = null!;
    private TextBox _user = null!;
    private TextBox _password = null!;
    private Label _logSummary = null!;
    private ComboBox _timeRange = null!;
    private DateTimePicker _customStart = null!;
    private DateTimePicker _customEnd = null!;
    private TextBox _eventIds = null!;
    private Label _eventHint = null!;
    private TextBox _provider = null!;
    private TextBox _keyword = null!;
    private NumericUpDown _limit = null!;
    private Button _search = null!;
    private Button _cancel = null!;
    private Panel _pages = null!;
    private Panel _resultsPage = null!;
    private Panel _summaryPage = null!;
    private Button _resultsTab = null!;
    private Button _summaryTab = null!;
    private Panel _banner = null!;
    private Label _bannerText = null!;
    private Button _restart = null!;
    private SplitContainer _split = null!;
    private DataGridView _grid = null!;
    private Label _pageLabel = null!;
    private NumericUpDown _pageSize = null!;
    private Button _prev = null!;
    private Button _next = null!;
    private TextBox _message = null!;
    private TextBox _xml = null!;
    private Button _copyMessage = null!;
    private Button _copyXml = null!;
    private Button _copyRow = null!;
    private Button _lookup = null!;
    private Label _summaryIntro = null!;
    private FlowLayoutPanel _summaryFlow = null!;
    private BarChart _levelChart = null!;
    private BarChart _sourceChart = null!;
    private BarChart _idChart = null!;
    private Panel _levelCard = null!;
    private Panel _sourceCard = null!;
    private Panel _idCard = null!;
    private Panel _errorCard = null!;
    private DataGridView _errorGrid = null!;
    private Label _noErrors = null!;
    private Label _status = null!;
    private Label _count = null!;
    private ProgressBar _progress = null!;
    private bool _chromeReady;

    public MainForm(LaunchOptions options)
    {
        _options = options;
        _source = options.Demo
            ? new DemoEventLogSource(DateTimeOffset.Now)
            : new WindowsEventLogSource();

        Font = ScopeTheme.Ui(9f);
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = AppInfo.Name;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = ScopeTheme.Canvas;
        MinimumSize = new Size(1024, 680);
        Size = new Size(1280, 800);
        KeyPreview = true;

        BuildHeader();
        BuildQuickViews();
        BuildSidebar();
        BuildTabs();
        BuildStatus();

        var body = new Panel { Dock = DockStyle.Fill, BackColor = ScopeTheme.Canvas, Padding = new Padding(0) };
        _outer = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterWidth = 6,
            BackColor = ScopeTheme.Line,
            FixedPanel = FixedPanel.Panel1
        };
        var side = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        side.Controls.Add(_scroll);
        side.Controls.Add(_actions);
        _outer.Panel1.Controls.Add(side);
        _outer.Panel2.Controls.Add(_pages);
        _outer.Panel2.BackColor = ScopeTheme.Canvas;
        _outer.SplitterMoved += (_, _) =>
        {
            FitFilters();
            ApplyColumnWidths();
        };
        body.Controls.Add(_outer);

        Controls.Add(body);
        Controls.Add(_statusBar);
        Controls.Add(_quick);
        Controls.Add(_header);

        Resize += (_, _) => LayoutChrome();
        KeyDown += OnKeyDown;
    }

    private FlowLayoutPanel _actions = null!;
    private Panel _statusBar = null!;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (string.Equals(Environment.GetEnvironmentVariable("EVENTSCOPE_FIT"), "1", StringComparison.Ordinal))
        {
            StartPosition = FormStartPosition.Manual;
            var area = Screen.PrimaryScreen?.WorkingArea ?? Bounds;
            Bounds = area;
            WindowState = FormWindowState.Maximized;
        }

        BeginInvoke(new Action(() =>
        {
            _chromeReady = true;
            PositionOuterSplit();
            LayoutChrome();
            ApplyColumnWidths();
            PositionSplitter();
            if (_options.Demo)
                _ = RunSearchAsync();
        }));
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        PositionOuterSplit();
        LayoutChrome();
        ApplyColumnWidths();
    }

    private void BuildHeader()
    {
        _header = new HeaderBar { Dock = DockStyle.Top, Height = 68 };
        var mark = new HeaderMark { Size = new Size(36, 36), Location = new Point(16, 14) };
        _title = new Label
        {
            Text = AppInfo.Name,
            AutoSize = true,
            ForeColor = Color.White,
            BackColor = ScopeTheme.Navy,
            Font = ScopeTheme.Ui(16f, FontStyle.Bold),
            Location = new Point(62, 10)
        };
        _tagline = new Label
        {
            Text = _options.Demo
                ? "Demo mode · fictional events, no live logs were read"
                : AppInfo.Tagline,
            AutoSize = false,
            AutoEllipsis = true,
            ForeColor = ScopeTheme.Tagline,
            BackColor = ScopeTheme.Navy,
            Location = new Point(64, 38),
            Size = new Size(420, 22)
        };
        _version = new Label
        {
            Text = "v" + AppInfo.Version,
            AutoSize = true,
            ForeColor = Color.White,
            BackColor = ScopeTheme.Navy,
            Font = ScopeTheme.Ui(10f, FontStyle.Bold)
        };
        _about = new Button
        {
            Text = "About",
            FlatStyle = FlatStyle.Flat,
            ForeColor = Color.White,
            BackColor = ScopeTheme.Navy,
            Font = ScopeTheme.Ui(9f),
            Cursor = Cursors.Hand,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(76, 32),
            Padding = new Padding(12, 4, 12, 4),
            UseVisualStyleBackColor = false
        };
        _about.FlatAppearance.BorderSize = 1;
        _about.FlatAppearance.BorderColor = ScopeTheme.Teal;
        _about.FlatAppearance.MouseOverBackColor = Color.FromArgb(17, 55, 96);
        _about.FlatAppearance.MouseDownBackColor = ScopeTheme.TealDark;
        _about.Click += (_, _) =>
        {
            using var dialog = new AboutForm();
            dialog.ShowDialog(this);
        };
        _header.Controls.Add(mark);
        _header.Controls.Add(_title);
        _header.Controls.Add(_tagline);
        _header.Controls.Add(_version);
        _header.Controls.Add(_about);
        _header.Resize += (_, _) => LayoutHeader();
    }

    private void BuildQuickViews()
    {
        _quick = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            WrapContents = true,
            AutoSize = false,
            Height = 84,
            Padding = new Padding(10, 8, 10, 4),
            BackColor = ScopeTheme.Canvas
        };
        foreach (var view in QuickViewCatalog.All)
        {
            var button = new GhostButton { Text = view.Name, Margin = new Padding(4), Tag = view.Id };
            button.Click += (_, _) => ApplyQuickView(view);
            _tips.SetToolTip(button, view.Description);
            _quick.Controls.Add(button);
            _quickButtons[view.Id] = button;
        }
    }

    private void BuildSidebar()
    {
        _scroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.White,
            Padding = new Padding(12, 8, 12, 8)
        };
        _scroll.HorizontalScroll.Enabled = false;
        _stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        _scroll.Controls.Add(_stack);
        _scroll.Resize += (_, _) => FitFilters();

        AddFieldLabel("Computer");
        _computer = AddBox();
        _computer.Text = _options.Demo ? "NW-DC01" : Environment.MachineName;
        _tips.SetToolTip(_computer, "Leave this as this PC, or type a remote computer name. The app uses your Windows credentials unless you enter different ones.");

        _useCredentials = new CheckBox
        {
            Text = "Alternate credentials",
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 0)
        };
        _useCredentials.CheckedChanged += (_, _) => ToggleCredentials();
        AddItem(_useCredentials);

        AddFieldLabel("Domain");
        _domain = AddBox();
        AddFieldLabel("User");
        _user = AddBox();
        _tips.SetToolTip(_user, "DOMAIN\\user or user@domain");
        AddFieldLabel("Password");
        _password = AddBox();
        _password.UseSystemPasswordChar = true;
        ToggleCredentials();

        AddFieldLabel("Logs");
        var choose = new GhostButton { Text = "Choose logs…", Margin = new Padding(0, 2, 0, 0) };
        choose.Click += async (_, _) => await ChooseLogsAsync();
        AddItem(choose);
        _logSummary = new Label
        {
            AutoSize = true,
            ForeColor = ScopeTheme.Ink,
            Margin = new Padding(0, 4, 0, 0)
        };
        AddItem(_logSummary);
        UpdateLogSummary();

        AddFieldLabel("Time range");
        _timeRange = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Margin = new Padding(0, 2, 0, 0)
        };
        foreach (var choice in TimeChoices())
            _timeRange.Items.Add(choice);
        _timeRange.DisplayMember = nameof(TimeChoice.Label);
        _timeRange.SelectedIndex = _options.Demo ? 2 : 1;
        _timeRange.SelectedIndexChanged += (_, _) => ToggleCustomTime();
        AddItem(_timeRange);

        _customStart = NewPicker("From");
        _customEnd = NewPicker("Through");
        AddItem(_customStart);
        AddItem(_customEnd);
        ToggleCustomTime();

        AddFieldLabel("Levels");
        var levelFlow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoSize = false,
            Margin = new Padding(0, 2, 0, 4),
            Padding = new Padding(0)
        };
        AddLevel(levelFlow, EventLevel.Critical, "Critical");
        AddLevel(levelFlow, EventLevel.Error, "Error");
        AddLevel(levelFlow, EventLevel.Warning, "Warning");
        AddLevel(levelFlow, EventLevel.Information, "Info");
        AddLevel(levelFlow, EventLevel.Verbose, "Verbose");
        _tips.SetToolTip(_levels[EventLevel.Information], "Information also includes Security audit events, which Windows stores at level 0.");
        AddItem(levelFlow);

        AddFieldLabel("Event IDs");
        _eventIds = AddBox();
        Cue(_eventIds, "4625, 7000-7034, -4634");
        _eventHint = new Label
        {
            AutoSize = true,
            ForeColor = ScopeTheme.Muted,
            Margin = new Padding(0, 4, 0, 0),
            Text = "IDs, ranges, and exclusions. Example: 4625, 7000-7034, -4634"
        };
        AddItem(_eventHint);
        _eventIds.TextChanged += (_, _) =>
        {
            if (_suppressEventIds)
                return;
            _plan = null;
            HighlightQuick(null);
        };

        AddFieldLabel("Provider / source");
        _provider = AddBox();
        Cue(_provider, "Contains, for example Disk or Kernel");

        AddFieldLabel("Keyword");
        _keyword = AddBox();
        Cue(_keyword, "Text in the event message");
        _tips.SetToolTip(_keyword, "Matched on the server with an XPath contains() query against the event.");

        AddFieldLabel("Result limit");
        _limit = new NumericUpDown
        {
            Minimum = 1,
            Maximum = QueryValidator.MaxAllowedResults,
            Value = 2000,
            ThousandsSeparator = true,
            Margin = new Padding(0, 2, 0, 0)
        };
        AddItem(_limit);

        _actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(12, 8, 4, 8),
            BackColor = Color.White
        };
        _search = ActionButton(new TealButton { Text = "Search" });
        _cancel = ActionButton(new GhostButton { Text = "Cancel", Enabled = false });
        ActionButton(new GhostButton { Text = "Export CSV" }).Click += (_, _) => Export(csv: true);
        ActionButton(new GhostButton { Text = "Export JSON" }).Click += (_, _) => Export(csv: false);
        ActionButton(new GhostButton { Text = "Save preset" }).Click += (_, _) => SavePreset();
        ActionButton(new GhostButton { Text = "Load preset" }).Click += (_, _) => LoadPreset();
        _search.Click += async (_, _) => await RunSearchAsync();
        _cancel.Click += (_, _) => _searchCts?.Cancel();
    }

    private void BuildTabs()
    {
        _resultsPage = new Panel { Dock = DockStyle.Fill, BackColor = ScopeTheme.Canvas, Padding = new Padding(8) };
        _summaryPage = new Panel { Dock = DockStyle.Fill, BackColor = ScopeTheme.Canvas, Padding = new Padding(12), AutoScroll = true, Visible = false };
        var results = _resultsPage;
        var summary = _summaryPage;
        _resultsTab = PageTab("Results");
        _summaryTab = PageTab("Summary");
        _resultsTab.Click += (_, _) => ShowPage(results: true);
        _summaryTab.Click += (_, _) => ShowPage(results: false);
        var strip = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = ScopeTheme.Canvas };
        var stripFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = ScopeTheme.Canvas,
            Padding = new Padding(8, 4, 8, 0)
        };
        stripFlow.Controls.Add(_resultsTab);
        stripFlow.Controls.Add(_summaryTab);
        strip.Controls.Add(stripFlow);
        _pages = new Panel { Dock = DockStyle.Fill, BackColor = ScopeTheme.Canvas };
        _pages.Controls.Add(results);
        _pages.Controls.Add(summary);
        _pages.Controls.Add(strip);
        ShowPage(results: true);

        _banner = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Visible = false,
            Padding = new Padding(10),
            Margin = new Padding(0, 0, 0, 8),
            BackColor = ScopeTheme.DangerBack
        };
        _bannerText = new Label { AutoSize = true, Dock = DockStyle.Fill, MaximumSize = new Size(640, 0) };
        _restart = new TealButton { Text = "Restart as administrator", Visible = false, Dock = DockStyle.Right, AutoSize = true };
        _restart.Click += (_, _) => RestartElevated();
        _banner.Controls.Add(_bannerText);
        _banner.Controls.Add(_restart);
        _banner.Resize += (_, _) =>
        {
            _bannerText.MaximumSize = new Size(Math.Max(180, _banner.Width - LogicalToDeviceUnits(230)), 0);
        };

        _split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterWidth = 6,
            BackColor = ScopeTheme.Canvas
        };

        _grid = new DataGridView { Dock = DockStyle.Fill };
        StyleGrid(_grid);
        AddColumn("Time", "Time", 146);
        AddColumn("Level", "Level", 112);
        AddColumn("EventId", "Event ID", 88);
        AddColumn("Source", "Source", 140);
        AddColumn("Log", "Log", 100);
        AddColumn("Computer", "Computer", 116);
        AddColumn("Task", "Task Category", 128);
        var messageColumn = AddColumn("Message", "Message", 160);
        messageColumn.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        messageColumn.MinimumWidth = 48;
        _grid.Resize += (_, _) =>
        {
            if (_chromeReady)
                ApplyColumnWidths();
        };
        _grid.CellPainting += PaintLevel;
        _grid.ColumnHeaderMouseClick += SortByColumn;
        _grid.SelectionChanged += (_, _) =>
        {
            if (!_binding)
                ShowDetails();
        };

        var pager = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = false,
            Height = 44,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.White,
            Padding = new Padding(8, 6, 8, 6)
        };
        pager.Controls.Add(new Label { Text = "Page size", AutoSize = true, Margin = new Padding(0, 8, 6, 0), ForeColor = ScopeTheme.Muted });
        _pageSize = new NumericUpDown { Minimum = 25, Maximum = 500, Value = 100, Width = 70, Margin = new Padding(0, 4, 12, 0) };
        _pageSize.ValueChanged += (_, _) =>
        {
            _page = 0;
            if (_searched)
                RefreshPage();
        };
        _prev = new GhostButton { Text = "Previous", Margin = new Padding(0, 0, 6, 0) };
        _next = new GhostButton { Text = "Next", Margin = new Padding(6, 0, 8, 0) };
        _pageLabel = new Label { AutoSize = true, Margin = new Padding(4, 8, 4, 0), Text = "Page 1 of 1" };
        _prev.Click += (_, _) => ChangePage(-1);
        _next.Click += (_, _) => ChangePage(1);
        pager.Controls.Add(_pageSize);
        pager.Controls.Add(_prev);
        pager.Controls.Add(_pageLabel);
        pager.Controls.Add(_next);

        var gridHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(1) };
        gridHost.Controls.Add(_grid);
        _split.Panel1.Controls.Add(gridHost);
        _split.Panel1.Controls.Add(pager);

        var detail = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(8) };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(0, 0, 0, 6)
        };
        _copyMessage = new GhostButton { Text = "Copy message", Margin = new Padding(0, 0, 6, 6) };
        _copyXml = new GhostButton { Text = "Copy XML", Margin = new Padding(0, 0, 6, 6) };
        _copyRow = new GhostButton { Text = "Copy row", Margin = new Padding(0, 0, 6, 6) };
        _lookup = new TealButton { Text = "Look up event", Margin = new Padding(0, 0, 6, 6) };
        _copyMessage.Click += (_, _) => CopyText(_message.Text, "Copied the message.");
        _copyXml.Click += (_, _) => CopyText(_xml.Text, "Copied the XML.");
        _copyRow.Click += (_, _) => CopyRow();
        _lookup.Click += (_, _) => LookUp();
        buttons.Controls.Add(_copyMessage);
        buttons.Controls.Add(_copyXml);
        buttons.Controls.Add(_copyRow);
        buttons.Controls.Add(_lookup);

        var messageTab = PageTab("Message");
        var xmlTab = PageTab("XML");
        var detailSwitch = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = false,
            BackColor = Color.White,
            Padding = new Padding(0, 0, 0, 4)
        };
        detailSwitch.Controls.Add(messageTab);
        detailSwitch.Controls.Add(xmlTab);
        var detailBody = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        _message = ReadOnlyText(wrap: true);
        _xml = ReadOnlyText(wrap: false);
        _xml.Font = ScopeTheme.Mono(9f);
        _xml.Visible = false;
        detailBody.Controls.Add(_xml);
        detailBody.Controls.Add(_message);
        void ShowMessage(bool message)
        {
            _message.Visible = message;
            _xml.Visible = !message;
            PaintPageTab(messageTab, message);
            PaintPageTab(xmlTab, !message);
        }
        messageTab.Click += (_, _) => ShowMessage(true);
        xmlTab.Click += (_, _) => ShowMessage(false);
        ShowMessage(true);
        detail.Controls.Add(detailBody);
        detail.Controls.Add(detailSwitch);
        detail.Controls.Add(buttons);
        _split.Panel2.Controls.Add(detail);

        results.Controls.Add(_split);
        results.Controls.Add(_banner);

        _summaryIntro = new Label
        {
            AutoSize = true,
            ForeColor = ScopeTheme.Muted,
            Margin = new Padding(0, 0, 0, 12),
            Text = "Search to summarize the events that match."
        };
        _levelChart = new BarChart { Margin = new Padding(12) };
        _sourceChart = new BarChart { Margin = new Padding(12) };
        _idChart = new BarChart { Margin = new Padding(12) };
        _levelCard = Card("By level", _levelChart);
        _sourceCard = Card("By source", _sourceChart);
        _idCard = Card("By event ID", _idChart);
        _errorGrid = new DataGridView { Height = 220, Margin = new Padding(12) };
        StyleGrid(_errorGrid);
        _errorGrid.Columns.Add(TextColumn("Count", "Count", 80));
        _errorGrid.Columns.Add(TextColumn("Event", "Event", 280));
        var sample = TextColumn("Sample", "Sample", 320);
        sample.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        _errorGrid.Columns.Add(sample);
        _noErrors = new Label
        {
            AutoSize = true,
            ForeColor = ScopeTheme.Muted,
            Text = "No critical or error events in this result set.",
            Margin = new Padding(12),
            Visible = false
        };
        _errorCard = new Panel { BackColor = Color.White, Margin = new Padding(0, 0, 0, 12), Padding = new Padding(4), Height = 280 };
        var errorTitle = new Label
        {
            Text = "Top errors",
            AutoSize = true,
            Dock = DockStyle.Top,
            Font = ScopeTheme.Ui(11f, FontStyle.Bold),
            ForeColor = ScopeTheme.Ink,
            Padding = new Padding(8, 8, 8, 4)
        };
        _errorGrid.Dock = DockStyle.Fill;
        _noErrors.Dock = DockStyle.Top;
        _errorCard.Controls.Add(_errorGrid);
        _errorCard.Controls.Add(_noErrors);
        _errorCard.Controls.Add(errorTitle);

        _summaryFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true
        };
        _summaryFlow.Controls.Add(_summaryIntro);
        _summaryFlow.Controls.Add(_levelCard);
        _summaryFlow.Controls.Add(_sourceCard);
        _summaryFlow.Controls.Add(_idCard);
        _summaryFlow.Controls.Add(_errorCard);
        summary.Controls.Add(_summaryFlow);
        summary.Resize += (_, _) => FitSummary();
        _message.Text = "Select an event to read the full message.";
    }

    private void ShowPage(bool results)
    {
        _resultsPage.Visible = results;
        _summaryPage.Visible = !results;
        PaintPageTab(_resultsTab, results);
        PaintPageTab(_summaryTab, !results);
        if (!results)
            FitSummary();
        else if (_chromeReady)
            ApplyColumnWidths();
    }

    private static GhostButton PageTab(string text) => new()
    {
        Text = text,
        Margin = new Padding(0, 0, 6, 0),
        MinimumSize = new Size(92, 30)
    };

    private static void PaintPageTab(Button button, bool active)
    {
        button.BackColor = active ? ScopeTheme.Teal : Color.White;
        button.ForeColor = active ? Color.White : ScopeTheme.TealDark;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = ScopeTheme.Teal;
        button.FlatAppearance.MouseOverBackColor = active ? ScopeTheme.TealDark : ScopeTheme.TealSoft;
        button.Invalidate();
    }

    private void BuildStatus()
    {
        _statusBar = new Panel { Dock = DockStyle.Bottom, Height = 32, BackColor = ScopeTheme.Navy };
        _status = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = Color.White,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 8, 0),
            AutoEllipsis = true,
            Text = _options.Demo
                ? "Demo mode is on. Search uses fictional events only."
                : "Choose logs and search, or open a quick view."
        };
        _count = new Label
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            ForeColor = ScopeTheme.Tagline,
            TextAlign = ContentAlignment.MiddleRight,
            Padding = new Padding(8, 8, 12, 0),
            Text = "0 events"
        };
        _progress = new ProgressBar
        {
            Dock = DockStyle.Right,
            Width = 140,
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 30,
            Visible = false,
            Margin = new Padding(0, 8, 8, 8)
        };
        _statusBar.Controls.Add(_status);
        _statusBar.Controls.Add(_progress);
        _statusBar.Controls.Add(_count);
    }

    private async Task RunSearchAsync()
    {
        var generation = ++_generation;
        _searchCts?.Cancel();
        _searchCts = new CancellationTokenSource();
        var token = _searchCts.Token;
        ClearBanner();
        SetBusy(true);
        try
        {
            var request = BuildRequest();
            var query = SearchRequestCompiler.Compile(request);
            QueryValidator.Validate(query);
            var session = BuildSession();
            var remote = !ComputerName.IsLocal(session.Computer, Environment.MachineName);
            var progress = new Progress<ReadProgress>(update =>
            {
                if (!IsDisposed && generation == _generation)
                    _status.Text = update.Message;
            });
            var result = await Task.Run(() => _source.Query(query, session, progress, token), token);
            if (generation != _generation || IsDisposed)
                return;

            _results.Clear();
            _results.AddRange(result.Events);
            _searched = true;
            _page = 0;
            _sort = EventSortColumn.Time;
            _sortDescending = true;
            RefreshPage();
            BindSummary();

            if (result.Errors.Count > 0)
            {
                var problem = result.Errors.Any(error => error.Problem == AccessProblem.NeedsAdministrator)
                    ? AccessProblem.NeedsAdministrator
                    : result.Errors.Any(error => error.Problem == AccessProblem.RemoteBlocked)
                        ? AccessProblem.RemoteBlocked
                        : AccessProblem.Other;
                var text = string.Join(Environment.NewLine + Environment.NewLine, result.Errors.Select(error => error.LogName + ": " + error.Message));
                ShowBanner(text, problem);
                ShowPage(results: true);
            }

            var noun = _results.Count == 1 ? "event" : "events";
            var prefix = _options.Demo ? "Demo data · " : remote ? session.Computer + " · " : "";
            var limitNote = _results.Count >= query.MaxResults ? " Result limit reached." : "";
            var cancelNote = result.Cancelled ? " Search cancelled." : "";
            _status.Text = prefix + $"{_results.Count:N0} {noun}.{limitNote}{cancelNote}";
        }
        catch (OperationCanceledException)
        {
            if (generation == _generation)
                _status.Text = "Search cancelled.";
        }
        catch (InvalidQueryException ex)
        {
            if (generation == _generation)
                ShowBanner(ex.Message, AccessProblem.Other);
        }
        catch (EventIdParseException ex)
        {
            if (generation == _generation)
                ShowBanner(ex.Message, AccessProblem.Other);
        }
        catch (EventLogAccessException ex)
        {
            if (generation == _generation)
            {
                ShowBanner(ex.Message, ex.Problem);
                ShowPage(results: true);
                _status.Text = "The search could not start.";
            }
        }
        catch (Exception ex)
        {
            if (generation != _generation)
                return;
            var sessionText = _computer.Text;
            var remote = !ComputerName.IsLocal(sessionText, Environment.MachineName);
            var problem = EventAccessClassifier.Classify(ex.ToString(), remote);
            var security = _logs.Any(log => log.Equals("Security", StringComparison.OrdinalIgnoreCase));
            ShowBanner(EventAccessMessages.For(problem, security, sessionText, ex.Message), problem);
            ShowPage(results: true);
            _status.Text = "The search failed.";
        }
        finally
        {
            if (generation == _generation)
                SetBusy(false);
        }
    }

    private SearchRequest BuildRequest()
    {
        var range = SelectedRange();
        return new SearchRequest
        {
            Logs = _logs.ToList(),
            SharedEventIdText = _eventIds.Text,
            ChannelPlan = _plan,
            TimeRange = range,
            CustomStart = range == TimeRangeKind.Custom ? new DateTimeOffset(_customStart.Value) : null,
            CustomEnd = range == TimeRangeKind.Custom ? new DateTimeOffset(_customEnd.Value) : null,
            Levels = SelectedLevels(),
            Provider = _provider.Text,
            Keyword = _keyword.Text,
            MaxResults = (int)_limit.Value,
            Now = DateTimeOffset.Now
        };
    }

    private SessionRequest BuildSession()
    {
        if (!_useCredentials.Checked)
            return new SessionRequest { Computer = _computer.Text.Trim() };

        var parts = CredentialUser.Split(_domain.Text, _user.Text);
        return new SessionRequest
        {
            Computer = _computer.Text.Trim(),
            Domain = parts.Domain,
            User = parts.User,
            Password = _password.Text
        };
    }

    private void ApplyQuickView(QuickView view)
    {
        _suppressEventIds = true;
        var shared = view.Channels.Count > 0 &&
                     view.Channels.All(channel => channel.DataMatches.Count == 0) &&
                     view.Channels.Select(channel => channel.EventIdText.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1;
        _eventIds.Text = shared ? view.Channels[0].EventIdText : view.EventIdDisplay;
        _suppressEventIds = false;
        _plan = view.Channels;
        _logs.Clear();
        _logs.AddRange(view.Channels.Select(channel => channel.LogName));
        UpdateLogSummary();
        SelectRange(view.TimeRange);
        foreach (var pair in _levels)
            pair.Value.Checked = view.Levels.Count == 0 || view.Levels.Contains(pair.Key);
        _provider.Text = view.Provider ?? "";
        _keyword.Text = view.Keyword ?? "";
        _eventHint.Text = view.Description;
        HighlightQuick(view.Id);
        _ = RunSearchAsync();
    }

    private void RefreshPage()
    {
        var sorted = EventSorter.Sort(_results, _sort, _sortDescending);
        _results.Clear();
        _results.AddRange(sorted);
        var window = ResultPager.Page(_results, _page, (int)_pageSize.Value);
        _page = window.PageIndex;
        _binding = true;
        _grid.Rows.Clear();
        foreach (var record in window.Items)
        {
            var index = _grid.Rows.Add(
                record.TimeCreated.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"),
                EventLevelFormatter.DisplayName(record.Level),
                record.EventId.ToString(),
                record.Source,
                record.LogName,
                record.Computer,
                record.TaskCategory,
                MessageText.FirstLine(record.Message));
            _grid.Rows[index].Tag = record;
        }

        ApplySortGlyph();
        if (_grid.Rows.Count > 0)
        {
            _grid.Rows[0].Selected = true;
            _grid.CurrentCell = _grid.Rows[0].Cells[0];
        }

        _binding = false;
        _pageLabel.Text = $"Page {window.PageIndex + 1} of {window.PageCount}";
        _prev.Enabled = window.PageIndex > 0;
        _next.Enabled = window.PageIndex + 1 < window.PageCount;
        _count.Text = window.TotalCount == 1 ? "1 event" : $"{window.TotalCount:N0} events";
        ShowDetails();
    }

    private void ShowDetails()
    {
        if (_grid.CurrentRow?.Tag is not EventRecord record)
        {
            _message.Text = _searched
                ? "No events matched this filter."
                : "Select an event to read the full message.";
            _xml.Text = "";
            EnableCopy(false);
            return;
        }

        _message.Text = string.IsNullOrEmpty(record.Message) ? "(This event has no rendered message.)" : record.Message;
        _xml.Text = EventXml.FormatPretty(record.Xml);
        EnableCopy(true);
    }

    private void BindSummary()
    {
        var report = SummaryBuilder.Build(_results);
        _summaryIntro.Text = _searched
            ? $"Counts for the {_results.Count:N0} events currently loaded, after filters and the result limit."
            : "Search to summarize the events that match.";
        _levelChart.SetItems(report.ByLevel.Select(bucket => new BarItem(bucket.Key, bucket.Count, ScopeTheme.LevelColor(bucket.Key))).ToList());
        _sourceChart.SetItems(report.BySource.Take(8).Select(bucket => new BarItem(bucket.Key, bucket.Count, ScopeTheme.Teal)).ToList());
        _idChart.SetItems(report.ByEventId.Take(12).Select(bucket => new BarItem(bucket.Key, bucket.Count, ScopeTheme.TealDark)).ToList());
        SizeCard(_levelCard, _levelChart);
        SizeCard(_sourceCard, _sourceChart);
        SizeCard(_idCard, _idChart);

        _errorGrid.Rows.Clear();
        foreach (var bucket in report.TopErrors)
            _errorGrid.Rows.Add(bucket.Count.ToString("N0"), bucket.Key, bucket.Sample ?? "");
        _noErrors.Visible = report.TopErrors.Count == 0;
        _errorGrid.Visible = report.TopErrors.Count > 0;
        _errorCard.Height = report.TopErrors.Count == 0 ? LogicalToDeviceUnits(88) : LogicalToDeviceUnits(250);
        FitSummary();
    }

    private void ShowBanner(string message, AccessProblem problem)
    {
        var elevated = problem == AccessProblem.NeedsAdministrator && IsAdministrator();
        if (elevated)
            message += Environment.NewLine + Environment.NewLine + "EventScope is already running as administrator. The account may still not have the right to read this log.";

        _banner.BackColor = problem == AccessProblem.Other ? ScopeTheme.WarnBack : ScopeTheme.DangerBack;
        _bannerText.ForeColor = problem == AccessProblem.Other ? ScopeTheme.WarnText : ScopeTheme.DangerText;
        _bannerText.Text = message;
        _restart.Visible = problem == AccessProblem.NeedsAdministrator && !elevated;
        _banner.Visible = true;
        _status.Text = problem switch
        {
            AccessProblem.NeedsAdministrator => "Access denied. Administrator rights are required.",
            AccessProblem.RemoteBlocked => "Remote event log access was blocked.",
            _ => "The query needs attention."
        };
    }

    private void ClearBanner() => _banner.Visible = false;

    private async Task ChooseLogsAsync()
    {
        try
        {
            SetBusy(true);
            _status.Text = "Loading event log channels…";
            var session = BuildSession();
            var names = await Task.Run(() => _source.GetChannelNames(session, CancellationToken.None));
            using var dialog = new LogPickerForm(names, _logs);
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _logs.Clear();
                _logs.AddRange(dialog.Selected);
                _plan = null;
                HighlightQuick(null);
                if (!TryParseCurrentIds())
                    _eventIds.Text = "";
                UpdateLogSummary();
                _status.Text = _logs.Count == 0 ? "No logs selected." : "Updated the log selection.";
            }
            else
            {
                _status.Text = "Log selection unchanged.";
            }
        }
        catch (Exception ex)
        {
            var remote = !ComputerName.IsLocal(_computer.Text, Environment.MachineName);
            var problem = ex is EventLogAccessException access ? access.Problem : EventAccessClassifier.Classify(ex.ToString(), remote);
            var message = ex is EventLogAccessException accessEx
                ? accessEx.Message
                : EventAccessMessages.For(problem, false, _computer.Text, ex.Message);
            ShowBanner(message, problem);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void Export(bool csv)
    {
        if (!_searched)
        {
            _status.Text = "Search before exporting.";
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Filter = csv ? "CSV files (*.csv)|*.csv" : "JSON files (*.json)|*.json",
            FileName = csv ? "EventScope.csv" : "EventScope.json",
            Title = csv ? "Export CSV" : "Export JSON"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        var text = csv ? CsvExporter.Export(_results) : JsonExporter.Export(_results);
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: csv);
        File.WriteAllText(dialog.FileName, text, encoding);
        _status.Text = $"Exported {_results.Count:N0} events to {Path.GetFileName(dialog.FileName)}.";
    }

    private void SavePreset()
    {
        var name = Prompt.Ask(this, "Save filter preset", "Name this preset. Passwords are not stored.", "My filter");
        if (string.IsNullOrWhiteSpace(name))
            return;

        SearchRequest request;
        try
        {
            request = BuildRequest();
            SearchRequestCompiler.Compile(request);
        }
        catch (Exception ex) when (ex is InvalidQueryException or EventIdParseException)
        {
            ShowBanner(ex.Message, AccessProblem.Other);
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Filter = "EventScope preset (*.json)|*.json",
            FileName = name + ".json",
            Title = "Save filter preset"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        var preset = PresetSerializer.FromSearch(name, request, _computer.Text, (int)_pageSize.Value, _eventIds.Text);
        File.WriteAllText(dialog.FileName, PresetSerializer.Serialize(preset), new UTF8Encoding(false));
        _status.Text = "Saved preset " + name + ".";
    }

    private void LoadPreset()
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "EventScope preset (*.json)|*.json|JSON files (*.json)|*.json",
            Title = "Load filter preset"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            var preset = PresetSerializer.Deserialize(File.ReadAllText(dialog.FileName));
            ApplyPreset(preset);
            _status.Text = "Loaded preset " + preset.Name + ". Review it, then search.";
        }
        catch (PresetFormatException ex)
        {
            ShowBanner(ex.Message, AccessProblem.Other);
        }
        catch (Exception ex)
        {
            ShowBanner("Could not read that preset. " + ex.Message, AccessProblem.Other);
        }
    }

    private void ApplyPreset(FilterPreset preset)
    {
        _suppressEventIds = true;
        _computer.Text = preset.Computer ?? _computer.Text;
        _eventIds.Text = preset.EventIds ?? "";
        _provider.Text = preset.Provider ?? "";
        _keyword.Text = preset.Keyword ?? "";
        if (preset.MaxResults >= _limit.Minimum && preset.MaxResults <= _limit.Maximum)
            _limit.Value = preset.MaxResults;
        if (preset.PageSize >= _pageSize.Minimum && preset.PageSize <= _pageSize.Maximum)
            _pageSize.Value = preset.PageSize;
        if (Enum.TryParse<TimeRangeKind>(preset.TimeRange, true, out var range))
            SelectRange(range);
        if (preset.CustomStart is not null)
            _customStart.Value = preset.CustomStart.Value.LocalDateTime;
        if (preset.CustomEnd is not null)
            _customEnd.Value = preset.CustomEnd.Value.LocalDateTime;

        var levels = new HashSet<EventLevel>();
        foreach (var name in preset.Levels)
        {
            if (Enum.TryParse<EventLevel>(name, true, out var level))
                levels.Add(level == EventLevel.LogAlways ? EventLevel.Information : level);
        }

        foreach (var pair in _levels)
            pair.Value.Checked = levels.Count == 0 || levels.Contains(pair.Key);

        if (preset.Channels is { Count: > 0 })
        {
            _plan = preset.Channels.Select(channel => new ChannelSpec
            {
                LogName = channel.LogName,
                EventIdText = channel.EventIds ?? "",
                DataMatches = channel.DataMatches?.Select(match => new DataMatch(match.FieldName, match.Value)).ToList()
                              ?? new List<DataMatch>()
            }).ToList();
            _logs.Clear();
            _logs.AddRange(_plan.Select(channel => channel.LogName));
        }
        else
        {
            _plan = null;
            _logs.Clear();
            _logs.AddRange(preset.Logs.Where(log => !string.IsNullOrWhiteSpace(log)));
        }

        _suppressEventIds = false;
        HighlightQuick(null);
        UpdateLogSummary();
        _eventHint.Text = _plan is null
            ? "IDs, ranges, and exclusions. Example: 4625, 7000-7034, -4634"
            : "This preset uses a per-log event ID plan. Editing the event ID box switches back to one shared list.";
    }

    private void RestartElevated()
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exe))
        {
            _status.Text = "Could not find EventScope.exe to restart.";
            return;
        }

        try
        {
            var args = string.Join(" ", Environment.GetCommandLineArgs().Skip(1).Select(QuoteArg));
            Process.Start(new ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                Verb = "runas",
                Arguments = args
            });
            Close();
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            _status.Text = "Elevation was cancelled.";
        }
        catch (Exception ex)
        {
            _status.Text = ex.Message;
        }
    }

    private void LookUp()
    {
        if (_grid.CurrentRow?.Tag is not EventRecord record)
            return;
        var uri = EventLookup.BuildSearchUri(record.EventId, record.Source);
        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            _status.Text = "Opened a web search for event " + record.EventId + ".";
        }
        catch (Exception ex)
        {
            _status.Text = "Could not open the browser. " + ex.Message;
        }
    }

    private void CopyRow()
    {
        if (_grid.CurrentRow?.Tag is not EventRecord record)
            return;
        var line = string.Join("\t",
            record.TimeCreated.ToString("o"),
            EventLevelFormatter.DisplayName(record.Level),
            record.EventId.ToString(),
            record.Source,
            record.LogName,
            record.Computer,
            record.TaskCategory,
            MessageText.FirstLine(record.Message));
        CopyText(line, "Copied the row.");
    }

    private void CopyText(string? text, string success)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            _status.Text = "There is nothing to copy.";
            return;
        }

        try
        {
            Clipboard.SetText(text);
            _status.Text = success;
        }
        catch (Exception)
        {
            _status.Text = "Could not copy to the clipboard.";
        }
    }

    private void SortByColumn(object? sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.ColumnIndex < 0 || _results.Count == 0)
            return;
        var column = ColumnToSort(_grid.Columns[e.ColumnIndex].Name);
        if (column == _sort)
            _sortDescending = !_sortDescending;
        else
        {
            _sort = column;
            _sortDescending = column == EventSortColumn.Time;
        }

        _page = 0;
        RefreshPage();
    }

    private void PaintLevel(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || _grid.Columns[e.ColumnIndex].Name != "Level")
            return;
        e.PaintBackground(e.CellBounds, true);
        var text = e.FormattedValue?.ToString() ?? "";
        var diameter = Math.Max(8, e.CellBounds.Height / 3);
        var x = e.CellBounds.Left + 8;
        var y = e.CellBounds.Top + (e.CellBounds.Height - diameter) / 2;
        e.Graphics!.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(ScopeTheme.LevelColor(text));
        e.Graphics.FillEllipse(brush, x, y, diameter, diameter);
        var textRect = new Rectangle(x + diameter + 6, e.CellBounds.Top, Math.Max(0, e.CellBounds.Width - diameter - 16), e.CellBounds.Height);
        var selected = (e.State & DataGridViewElementStates.Selected) != 0;
        var color = selected ? e.CellStyle!.SelectionForeColor : e.CellStyle!.ForeColor;
        TextRenderer.DrawText(e.Graphics, text, e.CellStyle.Font, textRect, color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        e.Handled = true;
    }

    private void LayoutChrome()
    {
        if (!_chromeReady && !IsHandleCreated)
            return;
        LayoutHeader();
        PositionOuterSplit();
        var preferred = _quick.GetPreferredSize(new Size(Math.Max(200, ClientSize.Width - _quick.Padding.Horizontal), 0));
        var height = Math.Max(LogicalToDeviceUnits(44), preferred.Height + 4);
        if (_quick.Height != height)
            _quick.Height = height;
        FitFilters();
        FitSummary();
    }

    private void LayoutHeader()
    {
        if (_about is null || _version is null || _header is null)
            return;
        var margin = LogicalToDeviceUnits(16);
        _about.Top = Math.Max(8, (_header.Height - _about.Height) / 2 - 2);
        _about.Left = Math.Max(_title.Right + margin, _header.ClientSize.Width - _about.Width - margin);
        _version.Top = Math.Max(8, (_header.Height - _version.Height) / 2 - 2);
        _version.Left = Math.Max(_title.Right + 8, _about.Left - _version.Width - LogicalToDeviceUnits(12));
        var tagWidth = Math.Max(40, _version.Left - _tagline.Left - 12);
        _tagline.Width = tagWidth;
        _tagline.Height = Math.Max(18, _tagline.Font.Height + 4);
    }

    private void PositionOuterSplit()
    {
        if (_outer is null || !_outer.IsHandleCreated || _outer.Width < 80)
            return;
        try
        {
            var minLeft = LogicalToDeviceUnits(300);
            var splitter = Math.Max(4, _outer.SplitterWidth);
            var minRight = Math.Min(LogicalToDeviceUnits(520), Math.Max(LogicalToDeviceUnits(240), _outer.Width - minLeft - splitter));
            if (_outer.Width <= minLeft + splitter + 40)
                return;

            var max = _outer.Width - minRight - splitter;
            if (max < minLeft)
                return;

            if (_outer.Panel1MinSize != minLeft)
                _outer.Panel1MinSize = minLeft;
            if (_outer.Panel2MinSize != minRight)
                _outer.Panel2MinSize = minRight;

            max = _outer.Width - _outer.Panel2MinSize - splitter;
            if (max < _outer.Panel1MinSize)
                return;

            if (!_outerPlaced)
            {
                _outer.SplitterDistance = Math.Clamp(LogicalToDeviceUnits(360), _outer.Panel1MinSize, max);
                _outerPlaced = true;
            }
            else if (_outer.SplitterDistance < _outer.Panel1MinSize || _outer.SplitterDistance > max)
            {
                _outer.SplitterDistance = Math.Clamp(_outer.SplitterDistance, _outer.Panel1MinSize, max);
            }
        }
        catch (InvalidOperationException)
        {
            // The split container rejects a distance until it has a real size.
        }
    }

    private void PositionSplitter()
    {
        try
        {
            var topMin = LogicalToDeviceUnits(120);
            var bottomMin = LogicalToDeviceUnits(140);
            if (_split.Height < topMin + bottomMin + _split.SplitterWidth + 8)
                return;
            _split.Panel1MinSize = topMin;
            _split.Panel2MinSize = bottomMin;
            var desired = _split.Height - LogicalToDeviceUnits(230);
            var max = _split.Height - _split.Panel2MinSize - _split.SplitterWidth;
            if (max > _split.Panel1MinSize)
                _split.SplitterDistance = Math.Clamp(desired, _split.Panel1MinSize, max);
        }
        catch (InvalidOperationException)
        {
            // The split container is not ready yet.
        }
    }

    private void FitFilters()
    {
        if (_scroll is null || _stack is null)
            return;
        var width = Math.Max(LogicalToDeviceUnits(240), _scroll.ClientSize.Width - _scroll.Padding.Horizontal);
        _stack.SuspendLayout();
        _stack.MaximumSize = new Size(width, int.MaxValue);
        _stack.Width = width;
        foreach (var control in _filterItems)
        {
            switch (control)
            {
                case FlowLayoutPanel flow:
                    LayoutWrappingFlow(flow, width);
                    break;
                case Label label:
                    label.MaximumSize = new Size(width, 0);
                    break;
                case Button:
                    break;
                default:
                    control.Width = width;
                    break;
            }
        }

        _stack.ResumeLayout(true);
        _scroll.HorizontalScroll.Enabled = false;
        _scroll.HorizontalScroll.Visible = false;
        _scroll.AutoScrollMinSize = new Size(0, _stack.Height + _stack.Margin.Vertical);
    }

    private static void LayoutWrappingFlow(FlowLayoutPanel flow, int width)
    {
        flow.FlowDirection = FlowDirection.LeftToRight;
        flow.WrapContents = true;
        flow.AutoSize = false;
        flow.MaximumSize = new Size(width, int.MaxValue);
        flow.Width = width;
        flow.Height = Math.Max(28, MeasureWrappedHeight(flow, width));
    }

    private static int MeasureWrappedHeight(FlowLayoutPanel flow, int width)
    {
        var inner = Math.Max(1, width - flow.Padding.Horizontal);
        var x = 0;
        var y = flow.Padding.Top;
        var line = 0;
        foreach (Control child in flow.Controls)
        {
            if (!child.Visible)
                continue;
            var childWidth = Math.Min(inner, child.PreferredSize.Width + child.Margin.Horizontal);
            var childHeight = child.PreferredSize.Height + child.Margin.Vertical;
            if (x > 0 && x + childWidth > inner)
            {
                y += line;
                x = 0;
                line = 0;
            }

            x += childWidth;
            line = Math.Max(line, childHeight);
        }

        return y + line + flow.Padding.Bottom;
    }

    private void FitSummary()
    {
        if (_summaryFlow is null || _summaryFlow.Parent is null)
            return;
        var width = Math.Max(200, _summaryFlow.Parent.ClientSize.Width - 8);
        _summaryFlow.Width = width;
        _summaryIntro.MaximumSize = new Size(width - 8, 0);
        foreach (var card in new[] { _levelCard, _sourceCard, _idCard, _errorCard })
        {
            if (card is null)
                continue;
            card.Width = width - 8;
        }
    }

    private void ApplyColumnWidths()
    {
        if (_grid is null || !_grid.IsHandleCreated || _columnLayoutDepth > 1)
            return;
        _columnLayoutDepth++;
        try
        {
            UseSingleLineHeaders(_grid);
            UseSingleLineHeaders(_errorGrid);
            var scrollbar = SystemInformation.VerticalScrollBarWidth;
            var available = _grid.ClientSize.Width - scrollbar;
            if (available < 80)
                return;

            var specs = new (string Name, int Preferred, int Floor)[]
            {
                ("Time", 150, 136),
                ("Level", 118, 108),
                ("EventId", 100, 92),
                ("Source", 150, 96),
                ("Log", 108, 78),
                ("Computer", 124, 104),
                ("Task", 142, 132)
            };
            int Scale(int logical) => Math.Max(1, LogicalToDeviceUnits(logical));
            var messageFloor = Scale(120);
            var preferred = specs.Sum(spec => Scale(spec.Preferred));
            var floor = specs.Sum(spec => Scale(spec.Floor));
            var budget = Math.Max(0, available - messageFloor);
            var widths = new int[specs.Length];
            if (preferred <= budget)
            {
                for (var i = 0; i < specs.Length; i++)
                    widths[i] = Scale(specs[i].Preferred);
            }
            else if (floor <= budget && preferred > floor)
            {
                var extra = budget - floor;
                var stretch = preferred - floor;
                var used = 0;
                for (var i = 0; i < specs.Length; i++)
                {
                    var share = (int)Math.Round(extra * (Scale(specs[i].Preferred) - Scale(specs[i].Floor)) / (double)stretch);
                    widths[i] = Scale(specs[i].Floor) + share;
                    used += widths[i];
                }

                widths[^1] = Math.Max(Scale(specs[^1].Floor), widths[^1] + budget - used);
            }
            else
            {
                for (var i = 0; i < specs.Length; i++)
                    widths[i] = Scale(specs[i].Floor);
            }

            _grid.SuspendLayout();
            for (var i = 0; i < specs.Length; i++)
            {
                if (!_grid.Columns.Contains(specs[i].Name))
                    continue;
                var column = _grid.Columns[specs[i].Name]!;
                var width = Math.Max(Scale(48), widths[i]);
                column.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                column.MinimumWidth = 2;
                column.Width = width;
                column.MinimumWidth = Math.Min(width, Scale(specs[i].Floor));
            }

            if (_grid.Columns.Contains("Message"))
            {
                var message = _grid.Columns["Message"]!;
                message.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                message.MinimumWidth = Scale(48);
            }

            _grid.ResumeLayout();
            _grid.RowTemplate.Height = Math.Max(28, _grid.Font.Height + LogicalToDeviceUnits(12));
            foreach (DataGridViewRow row in _grid.Rows)
                row.Height = _grid.RowTemplate.Height;
        }
        finally
        {
            _columnLayoutDepth--;
        }
    }

    private void UseSingleLineHeaders(DataGridView? grid)
    {
        if (grid is null || grid.IsDisposed)
            return;
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        var font = grid.ColumnHeadersDefaultCellStyle.Font ?? grid.Font;
        var height = Math.Max(28, font.Height + LogicalToDeviceUnits(12));
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        if (grid.ColumnHeadersHeight != height)
            grid.ColumnHeadersHeight = height;
        foreach (DataGridViewColumn column in grid.Columns)
        {
            column.HeaderCell.Style.BackColor = ScopeTheme.HeaderInk;
            column.HeaderCell.Style.ForeColor = Color.White;
            column.HeaderCell.Style.Font = font;
            column.HeaderCell.Style.WrapMode = DataGridViewTriState.False;
            column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }
    }

    private void SetBusy(bool busy)
    {
        _search.Enabled = !busy;
        _cancel.Enabled = busy;
        _progress.Visible = busy;
        UseWaitCursor = busy;
    }

    private void ToggleCredentials()
    {
        var show = _useCredentials.Checked;
        foreach (var control in _filterItems)
        {
            if (ReferenceEquals(control, _domain) || ReferenceEquals(control, _user) || ReferenceEquals(control, _password))
                control.Visible = show;
        }

        SetLabelVisible("Domain", show);
        SetLabelVisible("User", show);
        SetLabelVisible("Password", show);
    }

    private void SetLabelVisible(string text, bool visible)
    {
        foreach (var control in _filterItems)
        {
            if (control is Label label && label.Text == text)
                label.Visible = visible;
        }
    }

    private void ToggleCustomTime()
    {
        var custom = SelectedRange() == TimeRangeKind.Custom;
        _customStart.Visible = custom;
        _customEnd.Visible = custom;
    }

    private TimeRangeKind SelectedRange() =>
        _timeRange.SelectedItem is TimeChoice choice ? choice.Kind : TimeRangeKind.Last24Hours;

    private void SelectRange(TimeRangeKind kind)
    {
        for (var i = 0; i < _timeRange.Items.Count; i++)
        {
            if (_timeRange.Items[i] is TimeChoice choice && choice.Kind == kind)
            {
                _timeRange.SelectedIndex = i;
                return;
            }
        }
    }

    private List<EventLevel> SelectedLevels() =>
        _levels.Where(pair => pair.Value.Checked).Select(pair => pair.Key).ToList();

    private void UpdateLogSummary() => _logSummary.Text = ChannelCatalog.Summarize(_logs);

    private bool TryParseCurrentIds()
    {
        try
        {
            EventIdFilter.Parse(_eventIds.Text);
            return true;
        }
        catch (EventIdParseException)
        {
            return false;
        }
    }

    private void HighlightQuick(string? id)
    {
        foreach (var pair in _quickButtons)
        {
            var active = pair.Key.Equals(id, StringComparison.OrdinalIgnoreCase);
            pair.Value.BackColor = active ? ScopeTheme.Teal : Color.White;
            pair.Value.ForeColor = active ? Color.White : ScopeTheme.TealDark;
            pair.Value.FlatAppearance.BorderSize = active ? 0 : 1;
        }
    }

    private void ChangePage(int delta)
    {
        _page += delta;
        RefreshPage();
    }

    private void EnableCopy(bool enabled)
    {
        _copyMessage.Enabled = enabled;
        _copyXml.Enabled = enabled;
        _copyRow.Enabled = enabled;
        _lookup.Enabled = enabled;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape && _cancel.Enabled)
        {
            _searchCts?.Cancel();
            e.Handled = true;
        }
    }

    private void ApplySortGlyph()
    {
        foreach (DataGridViewColumn column in _grid.Columns)
            column.HeaderCell.SortGlyphDirection = SortOrder.None;
        var name = _sort switch
        {
            EventSortColumn.Time => "Time",
            EventSortColumn.Level => "Level",
            EventSortColumn.EventId => "EventId",
            EventSortColumn.Source => "Source",
            EventSortColumn.Log => "Log",
            EventSortColumn.Computer => "Computer",
            EventSortColumn.TaskCategory => "Task",
            EventSortColumn.Message => "Message",
            _ => "Time"
        };
        _grid.Columns[name]!.HeaderCell.SortGlyphDirection = _sortDescending ? SortOrder.Descending : SortOrder.Ascending;
    }

    private static EventSortColumn ColumnToSort(string name) => name switch
    {
        "Time" => EventSortColumn.Time,
        "Level" => EventSortColumn.Level,
        "EventId" => EventSortColumn.EventId,
        "Source" => EventSortColumn.Source,
        "Log" => EventSortColumn.Log,
        "Computer" => EventSortColumn.Computer,
        "Task" => EventSortColumn.TaskCategory,
        "Message" => EventSortColumn.Message,
        _ => EventSortColumn.Time
    };

    private void AddLevel(FlowLayoutPanel flow, EventLevel level, string text)
    {
        var box = new CheckBox { Text = text, AutoSize = true, Checked = true, Margin = new Padding(0, 2, 14, 4) };
        _levels[level] = box;
        flow.Controls.Add(box);
    }

    private void AddFieldLabel(string text)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = ScopeTheme.Muted,
            Font = ScopeTheme.Ui(8.25f, FontStyle.Bold),
            Margin = new Padding(0, 10, 0, 0)
        };
        AddItem(label);
    }

    private TextBox AddBox()
    {
        var box = new TextBox { Margin = new Padding(0, 2, 0, 0) };
        AddItem(box);
        return box;
    }

    private void AddItem(Control control)
    {
        _stack.Controls.Add(control);
        _filterItems.Add(control);
    }

    private DateTimePicker NewPicker(string _)
    {
        return new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "yyyy-MM-dd HH:mm",
            Margin = new Padding(0, 6, 0, 0)
        };
    }

    private Button ActionButton(Button button)
    {
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.Dock = DockStyle.None;
        button.Anchor = AnchorStyles.Left | AnchorStyles.Top;
        button.Margin = new Padding(0, 0, 8, 0);
        button.MinimumSize = new Size(128, 34);
        button.FlatAppearance.BorderSize = 1;
        button.EnabledChanged += (_, _) => PaintAction(button);
        PaintAction(button);
        _actions.Controls.Add(button);
        return button;
    }

    private static void PaintAction(Button button)
    {
        var filled = button is TealButton;
        if (!button.Enabled)
        {
            button.BackColor = Color.FromArgb(241, 245, 249);
            button.ForeColor = Color.FromArgb(100, 116, 139);
            button.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            return;
        }

        button.FlatAppearance.BorderColor = ScopeTheme.Teal;
        if (filled)
        {
            button.BackColor = ScopeTheme.Teal;
            button.ForeColor = Color.White;
        }
        else
        {
            button.BackColor = Color.White;
            button.ForeColor = ScopeTheme.TealDark;
        }
    }

    private DataGridViewTextBoxColumn AddColumn(string name, string header, int width)
    {
        var column = TextColumn(name, header, width);
        _grid.Columns.Add(column);
        return column;
    }

    private static DataGridViewTextBoxColumn TextColumn(string name, string header, int width) => new()
    {
        Name = name,
        HeaderText = header,
        Width = width,
        MinimumWidth = 64,
        SortMode = DataGridViewColumnSortMode.Programmatic,
        ReadOnly = true
    };

    private static void StyleGrid(DataGridView grid)
    {
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = ScopeTheme.Line;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.ColumnHeadersDefaultCellStyle.BackColor = ScopeTheme.HeaderInk;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.Font = ScopeTheme.Ui(9f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 4, 6, 4);
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = 34;
        grid.DefaultCellStyle.BackColor = Color.White;
        grid.DefaultCellStyle.ForeColor = ScopeTheme.Ink;
        grid.DefaultCellStyle.SelectionBackColor = ScopeTheme.TealSoft;
        grid.DefaultCellStyle.SelectionForeColor = ScopeTheme.Ink;
        grid.DefaultCellStyle.Padding = new Padding(4, 2, 4, 2);
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
        grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = ScopeTheme.TealSoft;
        grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = ScopeTheme.Ink;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        grid.ScrollBars = ScrollBars.Both;
        typeof(DataGridView).InvokeMember(
            "DoubleBuffered",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.SetProperty,
            null,
            grid,
            [true]);
    }

    private static TextBox ReadOnlyText(bool wrap) => new()
    {
        Multiline = true,
        ReadOnly = true,
        Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.None,
        ScrollBars = wrap ? ScrollBars.Vertical : ScrollBars.Both,
        WordWrap = wrap,
        BackColor = Color.White,
        ForeColor = ScopeTheme.Ink,
        HideSelection = false
    };

    private static void Cue(TextBox box, string text)
    {
        void Apply(object? sender, EventArgs e)
        {
            try
            {
                SendMessage(box.Handle, CueBanner, (IntPtr)1, text);
            }
            catch (Exception)
            {
                // Cue banners are a convenience. The label under the field still explains the format.
            }
        }

        box.HandleCreated += Apply;
        if (box.IsHandleCreated)
            Apply(box, EventArgs.Empty);
    }

    private static IEnumerable<TimeChoice> TimeChoices() =>
    [
        new("Last hour", TimeRangeKind.LastHour),
        new("Last 24 hours", TimeRangeKind.Last24Hours),
        new("Last 7 days", TimeRangeKind.Last7Days),
        new("Last 30 days", TimeRangeKind.Last30Days),
        new("Custom range", TimeRangeKind.Custom),
        new("Any time", TimeRangeKind.AnyTime)
    ];

    private static bool IsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    private static string QuoteArg(string value) =>
        value.Contains(' ') || value.Contains('"') ? "\"" + value.Replace("\"", "\\\"") + "\"" : value;

    private static void SizeCard(Panel card, BarChart chart) =>
        card.Height = chart.Height + 48;

    private static Panel Card(string title, Control body)
    {
        var card = new Panel
        {
            BackColor = Color.White,
            Margin = new Padding(0, 0, 0, 12),
            Padding = new Padding(12),
            Height = 160
        };
        var label = new Label
        {
            Text = title,
            AutoSize = true,
            Dock = DockStyle.Top,
            Font = ScopeTheme.Ui(11f, FontStyle.Bold),
            ForeColor = ScopeTheme.Ink,
            Padding = new Padding(0, 0, 0, 6)
        };
        body.Dock = DockStyle.Fill;
        card.Controls.Add(body);
        card.Controls.Add(label);
        return card;
    }

    private sealed record TimeChoice(string Label, TimeRangeKind Kind);
}
