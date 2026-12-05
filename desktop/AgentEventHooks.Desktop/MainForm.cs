using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace AgentEventHooks.Desktop
{
    internal sealed class MainForm : Form
    {
        private new static readonly string[] Events = new[]
        {
            "system-prompt/assemble", "llm/stream", "agent/pre-step",
            "tools/pre-execute", "tools/post-execute", "agent/request", "session/event"
        };
        private static readonly string[] Actions = new[]
        {
            "log", "append", "replace", "drop", "block", "inject", "induce", "guard"
        };

        private readonly string _projectRoot;
        private string _codexTargetRoot;
        private HookConfiguration _config = new HookConfiguration();
        private string _configPath;
        private bool _loadingGrid;
        private bool _busy;

        private TabControl _tabs;
        private ToolStripStatusLabel _status;
        private Label _nodeState;
        private Label _ruleCount;
        private Label _enabledCount;
        private Label _eventCount;

        private DataGridView _grid;
        private CheckBox _ruleEnabled;
        private CheckBox _ruleOnce;
        private CheckBox _ruleOncePerSession;
        private CheckBox _denyNet;
        private TextBox _ruleId;
        private ComboBox _ruleEvent;
        private ComboBox _ruleAction;
        private NumericUpDown _priority;
        private TextBox _toolRegex;
        private TextBox _textRegex;
        private TextBox _value;
        private TextBox _atTurn;
        private TextBox _atAfterMs;
        private TextBox _atText;
        private TextBox _atSession;
        private TextBox _atEvery;
        private TextBox _replaceFind;
        private TextBox _replaceTo;
        private TextBox _replaceFlags;
        private TextBox _allowPaths;
        private TextBox _allowNet;
        private NumericUpDown _maxOps;
        private TextBox _contractReason;
        private NumericUpDown _cooldownMs;
        private NumericUpDown _maxPerSession;
        private FlowLayoutPanel _metricCards;

        private CheckBox _trace;
        private CheckBox _streamFold;
        private NumericUpDown _maxInjectChars;
        private TextBox _nodeExecutable;
        private TextBox _configPathBox;

        private ComboBox _previewEvent;
        private TextBox _previewTool;
        private TextBox _previewText;
        private TextBox _previewArguments;
        private TextBox _previewOutput;
        private Button _checkButton;
        private Button _simulateButton;
        private Label _codexHookState;
        private DataGridView _codexEventsGrid;
        private TextBox _codexTargetPath;
        private Button _codexInstallButton;

        public MainForm()
        {
            _projectRoot = NodeBridge.FindProjectRoot();
            _codexTargetRoot = _projectRoot;
            _configPath = Path.Combine(_projectRoot, "desktop", "agent-event-hooks.config.json");
            InitializeWindow();
            BuildShell();
            LoadDefaultConfig();
            RefreshGrid(null);
            UpdateOverview();
            Shown += OnShown;
        }

        private void InitializeWindow()
        {
            Text = "Agent Event Hooks | 配置控制台";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(960, 640);
            Size = new Size(1080, 720);
            BackColor = Color.FromArgb(242, 245, 247);
            Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
        }

        private void BuildShell()
        {
            var shell = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = BackColor
            };
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 78F));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var header = new Panel
            {
                Dock = DockStyle.Fill,
                Height = 78,
                BackColor = Color.White,
                Padding = new Padding(22, 12, 22, 8)
            };
            var mark = new Label
            {
                Text = "AE",
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.FromArgb(24, 105, 100),
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 12F, FontStyle.Bold),
                Bounds = new Rectangle(22, 17, 42, 42)
            };
            var title = new Label
            {
                Text = "Agent Event Hooks",
                Font = new Font("Segoe UI Semibold", 15F, FontStyle.Bold),
                ForeColor = Color.FromArgb(27, 39, 48),
                AutoSize = true,
                Location = new Point(76, 12)
            };
            var subtitle = new Label
            {
                Text = "规则配置 · 本地模拟 · Codex 事件审计",
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(101, 115, 126),
                AutoSize = true,
                Location = new Point(78, 42)
            };
            var mode = new Label
            {
                Text = "LOCAL PREVIEW",
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI Semibold", 8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(24, 105, 100),
                BackColor = Color.FromArgb(229, 243, 241),
                Size = new Size(116, 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(Width - 160, 24)
            };
            header.Controls.Add(mark);
            header.Controls.Add(title);
            header.Controls.Add(subtitle);
            header.Controls.Add(mode);
            shell.Controls.Add(header, 0, 0);

            _tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Padding = new Point(18, 7),
                Font = new Font("Segoe UI", 9F)
            };
            _tabs.TabPages.Add(BuildOverviewPage());
            _tabs.TabPages.Add(BuildRulesPage());
            _tabs.TabPages.Add(BuildPreviewPage());
            _tabs.TabPages.Add(BuildCodexPage());
            _tabs.TabPages.Add(BuildSettingsPage());
            shell.Controls.Add(_tabs, 0, 1);

            var statusStrip = new StatusStrip
            {
                BackColor = Color.White,
                SizingGrip = false
            };
            _status = new ToolStripStatusLabel("就绪");
            statusStrip.Items.Add(_status);
            statusStrip.Dock = DockStyle.Fill;
            shell.Controls.Add(statusStrip, 0, 2);
            Controls.Add(shell);
        }

        private TabPage BuildOverviewPage()
        {
            var page = NewPage("总览");
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24), AutoScroll = true };
            var heading = new Label
            {
                Text = "运行概况",
                Font = new Font("Segoe UI Semibold", 18F, FontStyle.Bold),
                ForeColor = Color.FromArgb(27, 39, 48),
                AutoSize = true,
                Location = new Point(24, 20)
            };
            var description = new Label
            {
                Text = "管理规则、运行本地模拟，并查看 Codex 项目 Hook 收集的脱敏事件。",
                ForeColor = Color.FromArgb(91, 106, 117),
                AutoSize = true,
                Location = new Point(26, 58)
            };
            body.Controls.Add(heading);
            body.Controls.Add(description);

            var cards = new FlowLayoutPanel
            {
                Location = new Point(24, 102),
                Size = new Size(1050, 122),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                WrapContents = false,
                BackColor = Color.Transparent
            };
            _metricCards = cards;
            cards.SizeChanged += delegate { FitMetricCards(cards); };
            cards.Controls.Add(CreateMetricCard("规则总数", "0", Color.FromArgb(24, 105, 100), out _ruleCount));
            cards.Controls.Add(CreateMetricCard("已启用", "0", Color.FromArgb(60, 106, 143), out _enabledCount));
            cards.Controls.Add(CreateMetricCard("规范事件", "7", Color.FromArgb(190, 121, 45), out _eventCount));
            cards.Controls.Add(CreateMetricCard("Node 桥接", "检查中", Color.FromArgb(95, 112, 122), out _nodeState));
            body.Controls.Add(cards);
            FitMetricCards(cards);

            var notice = new Panel
            {
                Location = new Point(24, 254),
                Size = new Size(1050, 114),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(18)
            };
            var noticeTitle = new Label
            {
                Text = "连接状态",
                Font = new Font("Segoe UI Semibold", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(27, 39, 48),
                AutoSize = true,
                Location = new Point(18, 15)
            };
            var noticeText = new Label
            {
                Text = "Codex 接入只记录事件名、工具名和时间戳，不读取提示正文、工具参数或结果，也不改变宿主行为。规则仍只在本地模拟中运行。",
                ForeColor = Color.FromArgb(91, 106, 117),
                AutoSize = true,
                MaximumSize = new Size(980, 0),
                Location = new Point(18, 48)
            };
            notice.Controls.Add(noticeTitle);
            notice.Controls.Add(noticeText);
            body.Controls.Add(notice);

            var actions = new FlowLayoutPanel
            {
                Location = new Point(24, 398),
                AutoSize = true,
                WrapContents = false
            };
            var edit = MakeButton("编辑规则", true);
            edit.Click += delegate { _tabs.SelectedIndex = 1; };
            var preview = MakeButton("运行本地演练", false);
            preview.Click += delegate { _tabs.SelectedIndex = 2; };
            var folder = MakeButton("打开项目目录", false);
            folder.Click += delegate { OpenProjectFolder(); };
            actions.Controls.Add(edit);
            actions.Controls.Add(preview);
            actions.Controls.Add(folder);
            body.Controls.Add(actions);

            page.Controls.Add(body);
            return page;
        }

        private Panel CreateMetricCard(string title, string value, Color accent, out Label valueLabel)
        {
            var panel = new Panel
            {
                Size = new Size(220, 94),
                Margin = new Padding(0, 0, 14, 0),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            var stripe = new Panel { Dock = DockStyle.Left, Width = 4, BackColor = accent };
            var titleLabel = new Label
            {
                Text = title,
                AutoSize = true,
                ForeColor = Color.FromArgb(91, 106, 117),
                Location = new Point(18, 16)
            };
            valueLabel = new Label
            {
                Text = value,
                AutoSize = true,
                Font = new Font("Segoe UI Semibold", 17F, FontStyle.Bold),
                ForeColor = Color.FromArgb(27, 39, 48),
                Location = new Point(18, 42)
            };
            panel.Controls.Add(stripe);
            panel.Controls.Add(titleLabel);
            panel.Controls.Add(valueLabel);
            return panel;
        }

        private static void FitMetricCards(FlowLayoutPanel cards)
        {
            if (cards.Controls.Count == 0) return;
            var margins = 0;
            foreach (Control card in cards.Controls) margins += card.Margin.Horizontal;
            var width = Math.Max(170, (cards.ClientSize.Width - margins) / cards.Controls.Count);
            foreach (Control card in cards.Controls) card.Width = width;
        }

        private TabPage BuildRulesPage()
        {
            var page = NewPage("规则");
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                Size = new Size(1100, 650),
                SplitterDistance = 500,
                Panel1MinSize = 390,
                Panel2MinSize = 480,
                BackColor = Color.FromArgb(242, 245, 247)
            };
            page.Controls.Add(split);

            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 44,
                Padding = new Padding(8, 5, 4, 4),
                WrapContents = false,
                BackColor = Color.White
            };
            var add = MakeButton("新增", false, 72);
            add.Click += delegate { AddRule(); };
            var remove = MakeButton("删除", false, 72);
            remove.Click += delegate { RemoveRule(); };
            var apply = MakeButton("应用", true, 72);
            apply.Click += delegate { ApplyEditor(); };
            var load = MakeButton("载入 JSON", false, 96);
            load.Click += delegate { LoadConfigFromDialog(); };
            var save = MakeButton("保存 JSON", false, 96);
            save.Click += delegate { SaveConfig(); };
            toolbar.Controls.Add(add);
            toolbar.Controls.Add(remove);
            toolbar.Controls.Add(apply);
            toolbar.Controls.Add(load);
            toolbar.Controls.Add(save);
            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                GridColor = Color.FromArgb(228, 233, 236),
                EnableHeadersVisualStyles = false
            };
            _grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(246, 248, 249);
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(67, 82, 93);
            _grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold);
            _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(222, 239, 237);
            _grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(27, 39, 48);
            _grid.RowTemplate.Height = 32;
            _grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "enabled", HeaderText = "启用", FillWeight = 48 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "id", HeaderText = "规则 ID", FillWeight = 95 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "event", HeaderText = "事件", FillWeight = 145 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "action", HeaderText = "动作", FillWeight = 82 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "priority", HeaderText = "优先级", FillWeight = 58 });
            _grid.SelectionChanged += OnGridSelectionChanged;

            var listLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = Color.White
            };
            listLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            listLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
            listLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            listLayout.Controls.Add(toolbar, 0, 0);
            listLayout.Controls.Add(_grid, 0, 1);
            split.Panel1.Controls.Add(listLayout);

            var editor = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(14) };
            var editorTitle = new Label
            {
                Text = "规则详情",
                Dock = DockStyle.Top,
                Height = 30,
                Font = new Font("Segoe UI Semibold", 12F, FontStyle.Bold),
                ForeColor = Color.FromArgb(27, 39, 48)
            };
            var explanation = new Label
            {
                Text = "按项目引擎字段编辑。时间触发和契约字段留空时不会写入 JSON。",
                Dock = DockStyle.Top,
                Height = 34,
                ForeColor = Color.FromArgb(91, 106, 117)
            };
            var scroll = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Color.White,
                Padding = new Padding(0, 4, 4, 12)
            };
            _ruleEnabled = new CheckBox { Text = "启用", AutoSize = true };
            _ruleOnce = new CheckBox { Text = "仅执行一次", AutoSize = true };
            _ruleOncePerSession = new CheckBox { Text = "每会话一次", AutoSize = true };
            var flags = new FlowLayoutPanel { Width = 520, Height = 30, WrapContents = false, Margin = new Padding(4, 2, 4, 4) };
            flags.Controls.Add(_ruleEnabled);
            flags.Controls.Add(_ruleOnce);
            flags.Controls.Add(_ruleOncePerSession);
            scroll.Controls.Add(flags);

            _ruleId = CreateInput();
            _ruleEvent = CreateCombo(Events);
            _ruleAction = CreateCombo(Actions);
            _priority = CreateNumber(-100000, 100000, 100);
            _toolRegex = CreateInput();
            _textRegex = CreateInput();
            _value = CreateInput(true, 70);
            _atTurn = CreateInput();
            _atAfterMs = CreateInput();
            _atText = CreateInput();
            _atSession = CreateInput();
            _atEvery = CreateInput();
            _replaceFind = CreateInput();
            _replaceTo = CreateInput();
            _replaceFlags = CreateInput();
            _allowPaths = CreateInput(true, 50);
            _denyNet = new CheckBox { Text = "拒绝公网请求", AutoSize = true };
            _allowNet = CreateInput();
            _maxOps = CreateNumber(0, 1000000, 0);
            _contractReason = CreateInput();
            _cooldownMs = CreateNumber(0, 100000000, 0);
            _maxPerSession = CreateNumber(0, 1000000, 0);

            scroll.Controls.Add(EditorField("规则 ID", _ruleId));
            scroll.Controls.Add(EditorField("事件", _ruleEvent));
            scroll.Controls.Add(EditorField("动作", _ruleAction));
            scroll.Controls.Add(EditorField("优先级", _priority));
            scroll.Controls.Add(EditorField("工具名正则 when.tool", _toolRegex));
            scroll.Controls.Add(EditorField("文本正则 when.text", _textRegex));
            scroll.Controls.Add(EditorField("动作内容 value", _value, 102));
            scroll.Controls.Add(EditorField("触发轮次 at.turn", _atTurn));
            scroll.Controls.Add(EditorField("延迟毫秒 at.afterMs", _atAfterMs));
            scroll.Controls.Add(EditorField("未来文本正则 at.text", _atText));
            scroll.Controls.Add(EditorField("会话正则 at.session", _atSession));
            scroll.Controls.Add(EditorField("每 N 轮 at.every", _atEvery));
            scroll.Controls.Add(EditorField("替换查找 replace.find", _replaceFind));
            scroll.Controls.Add(EditorField("替换内容 replace.to", _replaceTo));
            scroll.Controls.Add(EditorField("替换标记 replace.flags", _replaceFlags));
            scroll.Controls.Add(EditorField("允许写入路径（每行一项）", _allowPaths, 82));
            scroll.Controls.Add(EditorField("网络契约", _denyNet));
            scroll.Controls.Add(EditorField("网络白名单域名（每行一项）", _allowNet));
            scroll.Controls.Add(EditorField("最大操作数 contract.maxOps", _maxOps));
            scroll.Controls.Add(EditorField("拒绝原因 contract.reason", _contractReason));
            scroll.Controls.Add(EditorField("冷却毫秒 cooldownMs", _cooldownMs));
            scroll.Controls.Add(EditorField("每会话上限 maxPerSession", _maxPerSession));

            editor.Controls.Add(scroll);
            editor.Controls.Add(explanation);
            editor.Controls.Add(editorTitle);
            split.Panel2.Controls.Add(editor);
            return page;
        }

        private TabPage BuildPreviewPage()
        {
            var page = NewPage("本地演练");
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(22),
                ColumnCount = 2,
                RowCount = 5,
                BackColor = Color.FromArgb(242, 245, 247)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 138));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 116));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            page.Controls.Add(layout);

            var title = new Label
            {
                Text = "本地规则演练",
                Font = new Font("Segoe UI Semibold", 17F, FontStyle.Bold),
                ForeColor = Color.FromArgb(27, 39, 48),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            layout.Controls.Add(title, 0, 0);
            var warning = new Label
            {
                Text = "只运行本地 Node 核心；不会连接模型、Agent 宿主或执行工具。",
                ForeColor = Color.FromArgb(151, 91, 31),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };
            layout.Controls.Add(warning, 1, 0);

            var eventBox = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(12) };
            var eventLabel = FieldLabel("事件");
            eventLabel.Location = new Point(12, 10);
            _previewEvent = CreateCombo(Events);
            _previewEvent.Location = new Point(12, 34);
            _previewEvent.Width = 300;
            _previewEvent.SelectedIndex = 3;
            var toolLabel = FieldLabel("工具名");
            toolLabel.Location = new Point(336, 10);
            _previewTool = CreateInput();
            _previewTool.Location = new Point(336, 34);
            _previewTool.Width = 250;
            _previewTool.Text = "bash";
            var argsLabel = FieldLabel("工具参数 JSON（仅用于样例）");
            argsLabel.Location = new Point(12, 76);
            _previewArguments = CreateInput(true, 42);
            _previewArguments.Location = new Point(12, 98);
            _previewArguments.Size = new Size(574, 38);
            _previewArguments.Text = "{\"command\":\"echo preview\"}";
            eventBox.Controls.Add(eventLabel);
            eventBox.Controls.Add(_previewEvent);
            eventBox.Controls.Add(toolLabel);
            eventBox.Controls.Add(_previewTool);
            eventBox.Controls.Add(argsLabel);
            eventBox.Controls.Add(_previewArguments);
            layout.Controls.Add(eventBox, 0, 1);
            layout.SetColumnSpan(eventBox, 2);

            var sampleBox = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(12) };
            var sampleLabel = FieldLabel("样例文本");
            sampleLabel.Location = new Point(12, 10);
            _previewText = CreateInput(true, 56);
            _previewText.Location = new Point(12, 34);
            _previewText.Size = new Size(574, 62);
            _previewText.Text = "sample event text";
            sampleBox.Controls.Add(sampleLabel);
            sampleBox.Controls.Add(_previewText);
            layout.Controls.Add(sampleBox, 0, 2);
            layout.SetColumnSpan(sampleBox, 2);

            var runBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                Padding = new Padding(0, 8, 0, 4)
            };
            _checkButton = MakeButton("检查匹配", true, 126);
            _checkButton.Click += async delegate { await RunBridgeAsync("check"); };
            _simulateButton = MakeButton("模拟事件", false, 126);
            _simulateButton.Click += async delegate { await RunBridgeAsync("simulate"); };
            runBar.Controls.Add(_checkButton);
            runBar.Controls.Add(_simulateButton);
            layout.Controls.Add(runBar, 0, 3);
            layout.SetColumnSpan(runBar, 2);

            _previewOutput = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Font = new Font("Consolas", 9F),
                BackColor = Color.FromArgb(26, 35, 42),
                ForeColor = Color.FromArgb(224, 234, 238)
            };
            layout.Controls.Add(_previewOutput, 0, 4);
            layout.SetColumnSpan(_previewOutput, 2);
            return page;
        }

        private TabPage BuildCodexPage()
        {
            var page = NewPage("Codex 接入");
            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20),
                ColumnCount = 1,
                RowCount = 4,
                BackColor = Color.FromArgb(242, 245, 247)
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            page.Controls.Add(body);

            var title = new Label
            {
                Text = "Codex 项目事件",
                Font = new Font("Segoe UI Semibold", 17F, FontStyle.Bold),
                ForeColor = Color.FromArgb(27, 39, 48),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            body.Controls.Add(title, 0, 0);

            var targetBar = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.White,
                Padding = new Padding(10, 7, 10, 7)
            };
            targetBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78F));
            targetBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            targetBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 116F));
            var targetLabel = new Label
            {
                Text = "目标项目",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(91, 106, 117)
            };
            _codexTargetPath = new TextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                Text = _codexTargetRoot,
                Margin = new Padding(0, 2, 8, 2)
            };
            var browseTarget = MakeButton("选择目录", false, 104);
            browseTarget.Dock = DockStyle.Fill;
            browseTarget.Click += delegate { ChooseCodexTarget(); };
            targetBar.Controls.Add(targetLabel, 0, 0);
            targetBar.Controls.Add(_codexTargetPath, 1, 0);
            targetBar.Controls.Add(browseTarget, 2, 0);
            body.Controls.Add(targetBar, 0, 1);

            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                BackColor = Color.White,
                Padding = new Padding(10, 8, 10, 6)
            };
            _codexHookState = new Label
            {
                AutoSize = true,
                Text = "只记录事件元数据，不读取提示或工具内容",
                ForeColor = Color.FromArgb(91, 106, 117),
                Margin = new Padding(4, 8, 12, 0)
            };
            _codexInstallButton = MakeButton("一键接入", true, 108);
            _codexInstallButton.Click += async delegate { await InstallCodexHooksAsync(); };
            var refresh = MakeButton("刷新事件", true, 112);
            refresh.Click += delegate { RefreshCodexEvents(); };
            var openHooks = MakeButton("打开 hooks.json", false, 132);
            openHooks.Click += delegate { OpenCodexPath("hooks"); };
            var openFolder = MakeButton("打开日志目录", false, 124);
            openFolder.Click += delegate { OpenCodexPath("folder"); };
            toolbar.Controls.Add(_codexHookState);
            toolbar.Controls.Add(_codexInstallButton);
            toolbar.Controls.Add(refresh);
            toolbar.Controls.Add(openHooks);
            toolbar.Controls.Add(openFolder);
            body.Controls.Add(toolbar, 0, 2);

            _codexEventsGrid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false
            };
            _codexEventsGrid.Columns.Add("timestamp", "时间");
            _codexEventsGrid.Columns.Add("codexEvent", "Codex 事件");
            _codexEventsGrid.Columns.Add("mappedEvent", "项目映射");
            _codexEventsGrid.Columns.Add("tool", "工具");
            body.Controls.Add(_codexEventsGrid, 0, 3);
            RefreshCodexEvents();
            return page;
        }

        private void ChooseCodexTarget()
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择要接入 Codex 项目级审计 Hook 的项目根目录。";
                dialog.SelectedPath = Directory.Exists(_codexTargetRoot) ? _codexTargetRoot : _projectRoot;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                _codexTargetRoot = Path.GetFullPath(dialog.SelectedPath);
                _codexTargetPath.Text = _codexTargetRoot;
                RefreshCodexEvents();
            }
        }

        private async Task InstallCodexHooksAsync()
        {
            if (_busy) return;
            if (String.IsNullOrWhiteSpace(_codexTargetRoot) || !Directory.Exists(_codexTargetRoot))
            {
                MessageBox.Show(this, "请选择有效的项目根目录。", "Codex 接入", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _busy = true;
            _codexInstallButton.Enabled = false;
            SetStatus("正在合并项目 Hook 配置并安装只读采集器...");
            var request = new Dictionary<string, object>();
            request["command"] = "installCodex";
            request["targetRoot"] = _codexTargetRoot;
            try
            {
                var result = await Task.Run(() => NodeBridge.Send(_nodeExecutable == null ? "node" : _nodeExecutable.Text, _projectRoot, request));
                var data = JsonUtil.Create().DeserializeObject(result) as Dictionary<string, object>;
                object okValue;
                if (data == null || !data.TryGetValue("ok", out okValue) || !(okValue is bool) || !(bool)okValue)
                {
                    object error;
                    var message = data != null && data.TryGetValue("error", out error) ? Convert.ToString(error) : "安装器返回了无效响应。";
                    throw new InvalidOperationException(message);
                }
                SetStatus("Codex Hook 已接入：" + _codexTargetRoot + "。请在该机器的 Codex 中审阅并信任项目 Hook。");
                RefreshCodexEvents();
            }
            catch (Exception ex)
            {
                SetStatus("Codex 接入失败。");
                MessageBox.Show(this, "接入失败：" + ex.Message, "Codex 接入", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _busy = false;
                _codexInstallButton.Enabled = true;
            }
        }

        private void RefreshCodexEvents()
        {
            if (_codexEventsGrid == null) return;
            _codexEventsGrid.Rows.Clear();

            var codexDirectory = Path.Combine(_codexTargetRoot, ".codex");
            var hooksPath = Path.Combine(codexDirectory, "hooks.json");
            var scriptPath = Path.Combine(codexDirectory, "codex-audit.mjs");
            var eventsPath = Path.Combine(codexDirectory, "codex-events.jsonl");
            var configured = File.Exists(hooksPath) && File.Exists(scriptPath);
            _codexHookState.Text = configured
                ? "Hook 已配置；Codex 信任状态由宿主管理"
                : "尚未接入此项目";

            if (!File.Exists(eventsPath))
            {
                SetStatus(configured ? "等待 Codex 产生事件。" : "未找到完整的 Codex Hook 配置。");
                return;
            }

            try
            {
                var lines = File.ReadAllLines(eventsPath);
                var first = Math.Max(0, lines.Length - 300);
                for (var i = first; i < lines.Length; i++)
                {
                    try
                    {
                        var row = JsonUtil.Create().DeserializeObject(lines[i]) as Dictionary<string, object>;
                        if (row == null) continue;
                        _codexEventsGrid.Rows.Add(
                            ReadCodexField(row, "timestamp"),
                            ReadCodexField(row, "codexEvent"),
                            ReadCodexField(row, "mappedEvent"),
                            ReadCodexField(row, "tool"));
                    }
                    catch { }
                }
                SetStatus("已载入最近 " + _codexEventsGrid.Rows.Count + " 条脱敏事件；日志：" + eventsPath);
            }
            catch (Exception ex)
            {
                SetStatus("读取 Codex 事件失败：" + ex.Message);
            }
        }

        private static string ReadCodexField(Dictionary<string, object> row, string key)
        {
            object value;
            return row.TryGetValue(key, out value) && value != null
                ? Convert.ToString(value) : "";
        }

        private void OpenCodexPath(string target)
        {
            var codexDirectory = Path.Combine(_codexTargetRoot, ".codex");
            var path = target == "hooks"
                ? Path.Combine(codexDirectory, "hooks.json")
                : codexDirectory;
            try
            {
                if (target == "hooks" && !File.Exists(path))
                    throw new FileNotFoundException("Codex Hook 配置不存在。", path);
                Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法打开路径：" + ex.Message, "Codex 接入", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private TabPage BuildSettingsPage()
        {
            var page = NewPage("设置");
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24), AutoScroll = true, BackColor = Color.White };
            var title = new Label
            {
                Text = "运行设置",
                Font = new Font("Segoe UI Semibold", 17F, FontStyle.Bold),
                ForeColor = Color.FromArgb(27, 39, 48),
                AutoSize = true,
                Location = new Point(24, 20)
            };
            body.Controls.Add(title);

            _trace = new CheckBox { Text = "启用引擎事件日志 trace", AutoSize = true, Location = new Point(28, 76) };
            _streamFold = new CheckBox { Text = "启用 streamFold 配置", AutoSize = true, Location = new Point(28, 108) };
            _maxInjectChars = CreateNumber(1, 1000000, 1200);
            _maxInjectChars.Location = new Point(28, 168);
            _maxInjectChars.Width = 180;
            var maxLabel = FieldLabel("最大注入字符数");
            maxLabel.Location = new Point(28, 142);

            var nodeLabel = FieldLabel("Node.js 可执行文件（默认从 PATH 查找）");
            nodeLabel.Location = new Point(28, 218);
            _nodeExecutable = CreateInput();
            _nodeExecutable.Location = new Point(28, 242);
            _nodeExecutable.Width = 520;
            _nodeExecutable.Text = "node";
            var browseNode = MakeButton("浏览", false, 74);
            browseNode.Location = new Point(560, 239);
            browseNode.Click += delegate { BrowseNode(); };
            var verifyNode = MakeButton("检查 Node 桥接", true, 138);
            verifyNode.Location = new Point(648, 239);
            verifyNode.Click += async delegate { await RefreshRuntimeAsync(); };

            var rootLabel = FieldLabel("项目根目录");
            rootLabel.Location = new Point(28, 298);
            var rootValue = new TextBox
            {
                Location = new Point(28, 322),
                Width = 650,
                ReadOnly = true,
                Text = _projectRoot,
                BackColor = Color.FromArgb(246, 248, 249)
            };
            var openRoot = MakeButton("打开目录", false, 100);
            openRoot.Location = new Point(690, 319);
            openRoot.Click += delegate { OpenProjectFolder(); };

            var configLabel = FieldLabel("JSON 配置文件");
            configLabel.Location = new Point(28, 376);
            _configPathBox = CreateInput();
            _configPathBox.Location = new Point(28, 400);
            _configPathBox.Width = 650;
            _configPathBox.Text = _configPath;
            var browseConfig = MakeButton("选择路径", false, 100);
            browseConfig.Location = new Point(690, 397);
            browseConfig.Click += delegate { BrowseConfigPath(); };
            var saveConfig = MakeButton("保存当前配置", true, 138);
            saveConfig.Location = new Point(28, 448);
            saveConfig.Click += delegate { SaveConfig(); };

            var note = new Label
            {
                Text = "本应用使用 JSON 保存配置。Codex 项目 Hook 仅采集脱敏事件；规则仍在本地模拟中运行，不会干预 Codex 提示或工具调用。",
                ForeColor = Color.FromArgb(91, 106, 117),
                MaximumSize = new Size(830, 0),
                AutoSize = true,
                Location = new Point(28, 504)
            };

            body.Controls.Add(_trace);
            body.Controls.Add(_streamFold);
            body.Controls.Add(maxLabel);
            body.Controls.Add(_maxInjectChars);
            body.Controls.Add(nodeLabel);
            body.Controls.Add(_nodeExecutable);
            body.Controls.Add(browseNode);
            body.Controls.Add(verifyNode);
            body.Controls.Add(rootLabel);
            body.Controls.Add(rootValue);
            body.Controls.Add(openRoot);
            body.Controls.Add(configLabel);
            body.Controls.Add(_configPathBox);
            body.Controls.Add(browseConfig);
            body.Controls.Add(saveConfig);
            body.Controls.Add(note);
            page.Controls.Add(body);
            return page;
        }

        private TabPage NewPage(string title)
        {
            var page = new TabPage(title);
            page.BackColor = Color.FromArgb(242, 245, 247);
            return page;
        }

        private static Button MakeButton(string text, bool primary, int width)
        {
            var button = new Button
            {
                Text = text,
                Width = width,
                Height = 30,
                Margin = new Padding(3),
                FlatStyle = FlatStyle.Flat,
                BackColor = primary ? Color.FromArgb(24, 105, 100) : Color.FromArgb(245, 247, 248),
                ForeColor = primary ? Color.White : Color.FromArgb(45, 59, 69),
                Font = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderColor = primary ? Color.FromArgb(24, 105, 100) : Color.FromArgb(213, 221, 225);
            return button;
        }

        private static Button MakeButton(string text, bool primary)
        {
            return MakeButton(text, primary, 100);
        }

        private static Label FieldLabel(string text)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                ForeColor = Color.FromArgb(77, 91, 101),
                Font = new Font("Segoe UI", 8.5F)
            };
        }

        private static TextBox CreateInput(bool multiline, int height)
        {
            return new TextBox
            {
                Multiline = multiline,
                Height = height,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font(multiline ? "Consolas" : "Segoe UI", multiline ? 9F : 9F),
                ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None
            };
        }

        private static TextBox CreateInput()
        {
            return CreateInput(false, 27);
        }

        private static ComboBox CreateCombo(string[] values)
        {
            var combo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Height = 27,
                Font = new Font("Segoe UI", 9F)
            };
            combo.Items.AddRange(values);
            if (combo.Items.Count > 0) combo.SelectedIndex = 0;
            return combo;
        }

        private static NumericUpDown CreateNumber(decimal min, decimal max, decimal initial)
        {
            var number = new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                Value = Math.Max(min, Math.Min(max, initial)),
                Width = 490,
                ThousandsSeparator = false
            };
            return number;
        }

        private static Panel EditorField(string title, Control control)
        {
            var height = control is TextBox && ((TextBox)control).Multiline ? control.Height + 28 : 60;
            return EditorField(title, control, height);
        }

        private static Panel EditorField(string title, Control control, int height)
        {
            var panel = new Panel { Width = 520, Height = height, Margin = new Padding(4, 2, 4, 3) };
            var label = FieldLabel(title);
            label.Location = new Point(2, 0);
            control.Location = new Point(2, 22);
            control.Width = 490;
            control.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            panel.Controls.Add(label);
            panel.Controls.Add(control);
            return panel;
        }

        private void LoadDefaultConfig()
        {
            _configPathBox.Text = _configPath;
            if (!File.Exists(_configPath)) return;
            try
            {
                _config = HookConfiguration.FromJson(File.ReadAllText(_configPath));
                UpdateGlobalControls();
                SetStatus("已载入 " + _configPath);
            }
            catch (Exception ex)
            {
                SetStatus("配置载入失败：" + ex.Message);
            }
        }

        private void UpdateGlobalControls()
        {
            if (_trace != null) _trace.Checked = _config.Trace;
            if (_streamFold != null) _streamFold.Checked = _config.StreamFold;
            if (_maxInjectChars != null)
                _maxInjectChars.Value = Math.Max(_maxInjectChars.Minimum, Math.Min(_maxInjectChars.Maximum, _config.MaxInjectChars));
        }

        private void RefreshGrid(string selectedId)
        {
            if (_grid == null) return;
            _loadingGrid = true;
            _grid.Rows.Clear();
            var selectedIndex = -1;
            for (var i = 0; i < _config.Rules.Count; i++)
            {
                var rule = _config.Rules[i];
                var index = _grid.Rows.Add(rule.Enabled, rule.Id, rule.Event, rule.Action, rule.Priority);
                _grid.Rows[index].Tag = rule;
                if (!String.IsNullOrEmpty(selectedId) && rule.Id == selectedId) selectedIndex = index;
            }
            if (_grid.Rows.Count > 0)
            {
                if (selectedIndex < 0) selectedIndex = 0;
                _grid.Rows[selectedIndex].Selected = true;
                _grid.CurrentCell = _grid.Rows[selectedIndex].Cells[1];
            }
            _loadingGrid = false;
            if (_grid.CurrentRow != null)
            {
                var rule = _grid.CurrentRow.Tag as HookRule;
                if (rule != null) LoadRule(rule);
            }
            UpdateOverview();
        }

        private void OnGridSelectionChanged(object sender, EventArgs e)
        {
            if (_loadingGrid || _grid.CurrentRow == null) return;
            var rule = _grid.CurrentRow.Tag as HookRule;
            if (rule != null) LoadRule(rule);
        }

        private void LoadRule(HookRule rule)
        {
            _ruleEnabled.Checked = rule.Enabled;
            _ruleOnce.Checked = rule.Once;
            _ruleOncePerSession.Checked = rule.OncePerSession;
            _ruleId.Text = rule.Id;
            SelectCombo(_ruleEvent, rule.Event);
            SelectCombo(_ruleAction, rule.Action);
            _priority.Value = Math.Max(_priority.Minimum, Math.Min(_priority.Maximum, rule.Priority));
            _toolRegex.Text = rule.ToolPattern;
            _textRegex.Text = rule.TextPattern;
            _value.Text = rule.Value;
            _atTurn.Text = rule.AtTurn;
            _atAfterMs.Text = rule.AtAfterMs;
            _atText.Text = rule.AtText;
            _atSession.Text = rule.AtSession;
            _atEvery.Text = rule.AtEvery;
            _replaceFind.Text = rule.ReplaceFind;
            _replaceTo.Text = rule.ReplaceTo;
            _replaceFlags.Text = rule.ReplaceFlags;
            _allowPaths.Text = rule.AllowPaths;
            _denyNet.Checked = rule.DenyNet;
            _allowNet.Text = rule.AllowNet;
            _maxOps.Value = Math.Max(_maxOps.Minimum, Math.Min(_maxOps.Maximum, rule.MaxOps));
            _contractReason.Text = rule.ContractReason;
            _cooldownMs.Value = Math.Max(_cooldownMs.Minimum, Math.Min(_cooldownMs.Maximum, rule.CooldownMs));
            _maxPerSession.Value = Math.Max(_maxPerSession.Minimum, Math.Min(_maxPerSession.Maximum, rule.MaxPerSession));
        }

        private static void SelectCombo(ComboBox combo, string value)
        {
            var index = combo.Items.IndexOf(value);
            combo.SelectedIndex = index >= 0 ? index : 0;
        }

        private HookRule SelectedRule()
        {
            if (_grid == null || _grid.CurrentRow == null) return null;
            return _grid.CurrentRow.Tag as HookRule;
        }

        private void AddRule()
        {
            var n = _config.Rules.Count + 1;
            var id = "rule-" + n;
            while (FindRule(id) != null) { n++; id = "rule-" + n; }
            var rule = new HookRule { Id = id, Enabled = false, TextPattern = "(?!)" };
            _config.Rules.Add(rule);
            RefreshGrid(id);
            SetStatus("已新增禁用规则；编辑后点击应用。");
        }

        private HookRule FindRule(string id)
        {
            foreach (var rule in _config.Rules)
                if (String.Equals(rule.Id, id, StringComparison.Ordinal)) return rule;
            return null;
        }

        private void RemoveRule()
        {
            var selected = SelectedRule();
            if (selected == null) return;
            _config.Rules.Remove(selected);
            RefreshGrid(null);
            SetStatus("规则已移除。");
        }

        private bool ApplyEditor()
        {
            var selected = SelectedRule();
            if (selected == null)
            {
                MessageBox.Show(this, "先新增或选择一条规则。", "规则", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            var id = _ruleId.Text.Trim();
            if (id.Length == 0)
            {
                MessageBox.Show(this, "规则 ID 不能为空。", "规则", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            foreach (var other in _config.Rules)
            {
                if (!Object.ReferenceEquals(other, selected) && String.Equals(other.Id, id, StringComparison.Ordinal))
                {
                    MessageBox.Show(this, "规则 ID 已存在。", "规则", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }

            selected.Enabled = _ruleEnabled.Checked;
            selected.Id = id;
            selected.Event = ComboValue(_ruleEvent, "agent/pre-step");
            selected.Action = ComboValue(_ruleAction, "inject");
            selected.Priority = Decimal.ToInt32(_priority.Value);
            selected.ToolPattern = _toolRegex.Text.Trim();
            selected.TextPattern = _textRegex.Text.Trim();
            selected.Value = _value.Text;
            selected.Once = _ruleOnce.Checked;
            selected.OncePerSession = _ruleOncePerSession.Checked;
            selected.AtTurn = _atTurn.Text.Trim();
            selected.AtAfterMs = _atAfterMs.Text.Trim();
            selected.AtText = _atText.Text.Trim();
            selected.AtSession = _atSession.Text.Trim();
            selected.AtEvery = _atEvery.Text.Trim();
            selected.ReplaceFind = _replaceFind.Text;
            selected.ReplaceTo = _replaceTo.Text;
            selected.ReplaceFlags = _replaceFlags.Text.Trim();
            selected.AllowPaths = _allowPaths.Text;
            selected.DenyNet = _denyNet.Checked;
            selected.AllowNet = _allowNet.Text;
            selected.MaxOps = Decimal.ToInt32(_maxOps.Value);
            selected.ContractReason = _contractReason.Text;
            selected.CooldownMs = Decimal.ToInt32(_cooldownMs.Value);
            selected.MaxPerSession = Decimal.ToInt32(_maxPerSession.Value);
            RefreshGrid(id);
            SetStatus("规则已应用到当前配置。");
            return true;
        }

        private static string ComboValue(ComboBox combo, string fallback)
        {
            return combo.SelectedItem == null ? fallback : Convert.ToString(combo.SelectedItem);
        }

        private void SaveConfig()
        {
            if (_grid != null && SelectedRule() != null && !ApplyEditor()) return;
            if (_trace != null) _config.Trace = _trace.Checked;
            if (_streamFold != null) _config.StreamFold = _streamFold.Checked;
            if (_maxInjectChars != null) _config.MaxInjectChars = Decimal.ToInt32(_maxInjectChars.Value);
            if (_configPathBox != null && !String.IsNullOrWhiteSpace(_configPathBox.Text))
                _configPath = _configPathBox.Text.Trim();
            try
            {
                var directory = Path.GetDirectoryName(_configPath);
                if (!String.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                File.WriteAllText(_configPath, JsonUtil.Create().Serialize(_config.ToDictionary()));
                _configPathBox.Text = _configPath;
                SetStatus("配置已保存：" + _configPath);
                UpdateOverview();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "保存失败：" + ex.Message, "配置", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadConfigFromDialog()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Filter = "JSON 配置 (*.json)|*.json|所有文件 (*.*)|*.*";
                dialog.InitialDirectory = Directory.Exists(Path.GetDirectoryName(_configPath))
                    ? Path.GetDirectoryName(_configPath) : _projectRoot;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    _config = HookConfiguration.FromJson(File.ReadAllText(dialog.FileName));
                    _configPath = dialog.FileName;
                    _configPathBox.Text = _configPath;
                    UpdateGlobalControls();
                    RefreshGrid(null);
                    SetStatus("已载入 " + _configPath);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "载入失败：" + ex.Message, "配置", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private async Task RunBridgeAsync(string command)
        {
            if (_busy) return;
            if (SelectedRule() != null && !ApplyEditor()) return;
            var request = new Dictionary<string, object>();
            request["command"] = command;
            request["config"] = CurrentConfig();
            request["event"] = ComboValue(_previewEvent, Events[0]);
            request["tool"] = _previewTool.Text.Trim();
            request["text"] = _previewText.Text;

            if (command == "simulate")
            {
                try
                {
                    var argsText = _previewArguments.Text.Trim();
                    request["arguments"] = String.IsNullOrEmpty(argsText)
                        ? new Dictionary<string, object>()
                        : JsonUtil.Create().DeserializeObject(argsText);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "工具参数不是有效 JSON：" + ex.Message, "本地演练", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            await ExecuteBridgeAsync(request);
        }

        private Dictionary<string, object> CurrentConfig()
        {
            if (_trace != null) _config.Trace = _trace.Checked;
            if (_streamFold != null) _config.StreamFold = _streamFold.Checked;
            if (_maxInjectChars != null) _config.MaxInjectChars = Decimal.ToInt32(_maxInjectChars.Value);
            return _config.ToDictionary();
        }

        private async Task ExecuteBridgeAsync(Dictionary<string, object> request)
        {
            _busy = true;
            if (_checkButton != null) _checkButton.Enabled = false;
            if (_simulateButton != null) _simulateButton.Enabled = false;
            SetStatus("正在调用本地 Node 桥接...");
            try
            {
                var result = await Task.Run(() => NodeBridge.Send(_nodeExecutable == null ? "node" : _nodeExecutable.Text, _projectRoot, request));
                _previewOutput.Text = result;
                _nodeState.Text = "Node 桥接正常";
                SetStatus("本地演练完成。");
                UpdateOverview();
            }
            catch (Exception ex)
            {
                _previewOutput.Text = ex.ToString();
                _nodeState.Text = "Node 桥接失败";
                SetStatus("本地桥接失败。");
            }
            finally
            {
                _busy = false;
                if (_checkButton != null) _checkButton.Enabled = true;
                if (_simulateButton != null) _simulateButton.Enabled = true;
            }
        }

        private async void OnShown(object sender, EventArgs e)
        {
            if (_metricCards != null) FitMetricCards(_metricCards);
            await RefreshRuntimeAsync();
        }

        private async Task RefreshRuntimeAsync()
        {
            var request = new Dictionary<string, object>();
            request["command"] = "inspect";
            request["config"] = CurrentConfig();
            try
            {
                var result = await Task.Run(() => NodeBridge.Send(_nodeExecutable == null ? "node" : _nodeExecutable.Text, _projectRoot, request));
                var data = JsonUtil.Create().DeserializeObject(result) as Dictionary<string, object>;
                object version;
                if (data != null && data.TryGetValue("nodeVersion", out version))
                    _nodeState.Text = "可用 " + Convert.ToString(version);
                else
                    _nodeState.Text = "Node 桥接正常";
                SetStatus("Node 桥接已就绪。");
            }
            catch (Exception ex)
            {
                _nodeState.Text = "不可用";
                SetStatus("检查失败：" + ex.Message);
            }
            UpdateOverview();
        }

        private void UpdateOverview()
        {
            if (_ruleCount != null) _ruleCount.Text = _config.Rules.Count.ToString();
            if (_enabledCount != null)
            {
                var count = 0;
                foreach (var rule in _config.Rules) if (rule.Enabled) count++;
                _enabledCount.Text = count.ToString();
            }
            if (_eventCount != null) _eventCount.Text = Events.Length.ToString();
        }

        private void BrowseNode()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Filter = "Node executable (node.exe)|node.exe|Executable (*.exe)|*.exe|All files (*.*)|*.*";
                if (dialog.ShowDialog(this) == DialogResult.OK) _nodeExecutable.Text = dialog.FileName;
            }
        }

        private void BrowseConfigPath()
        {
            using (var dialog = new SaveFileDialog())
            {
                dialog.Filter = "JSON 配置 (*.json)|*.json";
                dialog.DefaultExt = "json";
                dialog.FileName = Path.GetFileName(_configPath);
                dialog.InitialDirectory = Directory.Exists(Path.GetDirectoryName(_configPath))
                    ? Path.GetDirectoryName(_configPath) : _projectRoot;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _configPath = dialog.FileName;
                    _configPathBox.Text = _configPath;
                }
            }
        }

        private void OpenProjectFolder()
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = _projectRoot, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法打开目录：" + ex.Message, "项目目录", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SetStatus(string value)
        {
            if (_status != null) _status.Text = value;
        }
    }
}
