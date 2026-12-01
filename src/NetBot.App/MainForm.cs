using System.Reflection;
using NetBot.App.Ui;
using NetBot.Core.Config;
using NetBot.Core.Game;
using NetBot.Core.Launch;
using NetBot.Core.Network;

namespace NetBot.App;

/// <summary>
/// Project Natanz v2.2 kabuğu: daraltılabilir sol menü + üst durum çubuğu + kaydırılabilir sayfa alanı +
/// alt dock (log konsolu ve aksiyon düğmeleri). Sayfa kurucuları <c>MainForm.Pages.cs</c> içindedir.
/// </summary>
public sealed partial class MainForm : Form
{
    private const string SettingsFile = "settings.json";
    private const int MaxLogEntries = 5000;

    private static string AppTitle => L.T("app.title");

    private readonly BotSettings _settings = BotSettings.Load(SettingsFile);
    private readonly GameState _game = new();
    private readonly BotEngine _engine = new();
    private readonly AlertSoundPlayer _soundPlayer = new();
    private readonly ProtectionController _protection;
    private readonly GmRadarController _gmRadar;
    private readonly PartyCommandController _partyCommand;
    private readonly AutoResController _autoRes;
    private readonly TargetSupportController _targetSupport;
    private readonly AttackController _attack;
    private readonly PickupController _pickup;
    private readonly TownLoopController _townLoop;
    private readonly ExtraController _extra;
    private readonly AlertController _alerts;
    private readonly ClientWindowHelper _clientWindow = new();
    private readonly List<Action> _syncUiFromSettings = new();
    private readonly System.Windows.Forms.Timer _uiTimer = new() { Interval = 700 };

    private bool _suppressAutoSave;
    private string? _loadedProfileChar;
    private ItemDatabase? _itemDb;
    private string? _itemDbPath;
    private BotProxy? _proxy;
    private PortProxyRedirector? _portProxy;
    private HostsRedirector? _hostsRedirect;
    private TcpPortMonitor? _portMonitor;
    private ExternalConnectionAuditor? _netAuditor;
    private Icon? _appIcon;
    private DateTime? _botStartedAt;
    private DateTime? _clientStartedAt;
    private DateTime? _inGameSince;
    private string _connectionText = L.T("conn.waiting");
    private Color _connectionColor = Theme.OnSurfaceVariant;
    private volatile bool _entitiesDirty = true;
    private volatile bool _inventoryDirty = true;
    private volatile bool _skillsDirty = true;

    // Sistem tepsisi: gizli durum yalnızca tepsiden "Botu Göster" / çift tıkla kaldırılır.
    private readonly NotifyIcon _trayIcon;
    private readonly ToolStripMenuItem _trayToggleBot = new(L.T("tray.hideBot"));
    private readonly ToolStripMenuItem _trayToggleClient = new(L.T("tray.hideClient"));
    private bool _isBotHidden;

    // Kabuk
    private readonly NSidebar _sidebar = new(L.T("app.title"), L.T("app.tagline"), L.T("app.version"));
    private readonly NStatusBar _statusBar = new() { Dock = DockStyle.Top };
    private readonly NFill _pageHost = new() { Dock = DockStyle.Fill, BackColor = Theme.Background };
    private readonly List<NScrollHost> _pages = new();

    // Alt dock: log
    private enum LogKind { Normal, Warning, Alarm, Network, NetAudit }
    private sealed record LogEntry(DateTime Time, string Text, LogKind Kind);
    private readonly List<LogEntry> _logEntries = new();
    private readonly NListView _log = new()
    {
        Dividers = false,
        StickToBottom = true,
        Font = Theme.Mono,
    };
    private readonly NTextBox _logSearch = new("", L.T("log.search"), Glyphs.Search) { Width = Theme.Px(190) };
    private readonly List<NChip> _logChips = new();
    private int _logFilter; // 0 tümü, 1 uyarı, 2 alarm, 3 ağ

    // Alt dock: aksiyonlar
    private readonly NButton _clientStartButton = new(L.T("act.startClient"), Glyphs.Launch);
    private readonly NButton _clientKillButton = new(L.T("act.closeClient"), Glyphs.Close, ButtonKind.DangerOutline);
    private readonly NButton _clientHideButton = new(L.T("act.hideClient"), Glyphs.Hide);
    private readonly NButton _townButton = new(L.T("act.town"), Glyphs.Home);
    private readonly NButton _botStartButton = new(L.T("act.startBot"), Glyphs.Play, ButtonKind.Success);
    private readonly NButton _botStopButton = new(L.T("act.stopBot"), Glyphs.Stop, ButtonKind.Danger);
    private readonly NButton _saveSettingsButton = new(L.T("act.save"), Glyphs.Save, ButtonKind.Primary);

    public MainForm()
    {
        SuspendLayout();
        DoubleBuffered = true;
        Text = AppTitle;
        MinimumSize = new Size(Theme.Px(1000), Theme.Px(720));
        ClientSize = new Size(Theme.Px(1280), Theme.Px(860));
        BackColor = Theme.Background;
        ForeColor = Theme.OnSurface;
        Font = Theme.Body;
        StartPosition = FormStartPosition.CenterScreen;
        if (Theme.Rtl)
        {
            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = true;
        }

        _appIcon = LoadAppIcon();
        if (_appIcon != null)
            Icon = _appIcon;

        _soundPlayer.MasterVolume = () => _settings.Alerts.MasterVolumePercent;

        _protection = new ProtectionController(_game, _settings.Protection, () => _proxy, _soundPlayer, AppendLog);
        _partyCommand = new PartyCommandController(_game, _settings.PartyCommand, () => _proxy, AppendLog);
        _autoRes = new AutoResController(_game, _settings.PartyCommand, () => _proxy, AppendLog);
        _targetSupport = new TargetSupportController(_game, _settings.TargetSupport, () => _proxy, AppendLog);
        _targetSupport.StatusChanged += s => RunOnUi(() => RefreshTargetSupportStatus(s));
        _attack = new AttackController(_game, _settings.Attack, () => _proxy, AppendLog);
        _pickup = new PickupController(_game, _settings.Pickup, () => _proxy, AppendLog);
        _townLoop = new TownLoopController(_game, _settings.Pickup, () => _proxy, AppendLog);
        _extra = new ExtraController(_game, _settings.Extra, () => _proxy, AppendLog);
        _alerts = new AlertController(_game, _settings.Alerts, _soundPlayer, AppendLog);
        _attack.IsPaused = () => _pickup.IsCharacterBusy || _townLoop.IsBusy;
        _pickup.IsPaused = () => _townLoop.IsBusy;
        _townLoop.Finished += _ => RunOnUi(() => _engine.StopAutomation());

        _gmRadar = new GmRadarController(
            _game,
            _settings.GmRadar,
            _settings.Protection,
            _soundPlayer,
            onAutoStopTargetSupport: StopTargetSupportFromGmRadar,
            log: AppendLog);

        _engine.Log += AppendLog;
        _engine.RunningChanged += running => RunOnUi(() => RefreshBotControls(running));
        _engine.RegisterModule(_protection);
        _engine.RegisterModule(_gmRadar);
        _engine.RegisterModule(_alerts);
        _engine.RegisterModule(_partyCommand);
        _engine.RegisterModule(_autoRes);
        _engine.RegisterModule(_targetSupport);
        _engine.RegisterModule(_attack);
        _engine.RegisterModule(_pickup);
        _engine.RegisterModule(_townLoop);
        _engine.RegisterModule(_extra);

        _trayIcon = BuildTrayIcon();

        _suppressAutoSave = true;
        try
        {
            BuildLayout();
        }
        finally
        {
            _suppressAutoSave = false;
            ResumeLayout(true);
        }

        _game.CharacterChanged += () => RunOnUi(RefreshCharacter);
        _game.InventoryChanged += () => _inventoryDirty = true;
        _game.SkillsChanged += () => _skillsDirty = true;
        _game.EntitiesChanged += () => _entitiesDirty = true;
        _game.PartyChanged += () => RunOnUi(RefreshParty);
        _game.ChatReceived += m => RunOnUi(() => AddChatMessage(m));

        _uiTimer.Tick += (_, _) => OnUiTimer();
        _uiTimer.Start();

        Shown += (_, _) =>
        {
            string savedClient = _settings.Login.ClientPath;
            if (!string.IsNullOrWhiteSpace(savedClient) && File.Exists(savedClient))
                Task.Run(() => EnsureItemDatabaseLoaded(savedClient));
        };

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            _clientWindow.EnsureVisible();
            _portMonitor?.Dispose();
            _hostsRedirect?.Dispose();
            _portProxy?.Dispose();
        };
        FormClosing += (_, _) =>
        {
            SaveSettings(manual: false);
            _uiTimer.Stop();
            _clientWindow.EnsureVisible();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _appIcon?.Dispose();
            _engine.Dispose();
            _soundPlayer.Dispose();
            _portMonitor?.Dispose();
            _netAuditor?.Dispose();
            _hostsRedirect?.Dispose();
            _portProxy?.Dispose();
            _proxy?.Dispose();
        };

        RefreshGmWatchList();
        RefreshCommandersList();
        RefreshResSkillsCombo();
        RefreshTargetMasters();
        RefreshSkillLists();
        RefreshPotCombos();
        RefreshTargetSupportStatus(_targetSupport.CurrentStatus);
        RefreshBotControls(_engine.IsRunning);
        SetConnectionStatus(_connectionText, Theme.OnSurfaceVariant);
        RefreshCharacter();
        StartDemoIfRequested();
    }

    /// <summary>DEBUG derlemesinde <c>--demo</c> örnek verisi (MainForm.Demo.cs); Release'te boş.</summary>
    partial void StartDemoIfRequested();

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED: sayfa geçişlerinde sıfır beyaz parlama
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.ApplyDarkTitleBar(Handle);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var b = new SolidBrush(Theme.Background);
        e.Graphics.FillRectangle(b, ClientRectangle);
    }

    /// <summary>
    /// Bot tepsiye gizlendiyse hiçbir arka plan olayı (log, UI yenileme, Show çağrısı) pencereyi geri açamaz;
    /// yalnızca tepsiden "Botu Göster" veya çift tıklama <see cref="_isBotHidden"/> bayrağını kaldırır.
    /// </summary>
    protected override void SetVisibleCore(bool value)
    {
        if (_isBotHidden && value)
            value = false;
        base.SetVisibleCore(value);
    }

    private static Icon? LoadAppIcon()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            string? resName = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith("app.ico", StringComparison.OrdinalIgnoreCase));
            if (resName != null)
            {
                using var stream = asm.GetManifestResourceStream(resName);
                if (stream != null)
                    return new Icon(stream);
            }
        }
        catch { }

        try
        {
            return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch
        {
            return null;
        }
    }

    // ---------------- Düzen: Sol menü + üst durum + sayfa + alt dock ----------------
    private void BuildLayout()
    {
        var pages = new List<(NavEntry Nav, Control Page)>
        {
            (new(Glyphs.Dashboard, L.T("nav.dashboard")), BuildStatsPage()),
            (new(Glyphs.Connection, L.T("nav.connection")), BuildConnectionPage()),
            (new(Glyphs.Shield, L.T("nav.protection")), BuildProtectionPage()),
            (new(Glyphs.Attack, L.T("nav.attack")), BuildAttackPage()),
            (new(Glyphs.Pickup, L.T("nav.pickup")), BuildPickupPage()),
            (new(Glyphs.Party, L.T("nav.party")), BuildPartyPage()),
            (new(Glyphs.Target, L.T("nav.target")), BuildTargetSupportPage()),
            (new(Glyphs.Chat, L.T("nav.chat")), BuildChatPage()),
            (new(Glyphs.Alert, L.T("nav.sounds")), BuildSoundPage()),
            (new(Glyphs.Extra, L.T("nav.extra")), BuildExtraPage()),
            (new(Glyphs.Settings, L.T("nav.settings")), BuildSettingsPage()),
        };

        foreach (var (nav, page) in pages)
        {
            var host = new NScrollHost { BackColor = Theme.Background, Padding = Padding.Empty };
            host.Content = page;
            host.Visible = false;
            _pages.Add(host);
            _pageHost.Controls.Add(host);
            _sidebar.AddItem(nav);
        }

        _sidebar.Dock = Theme.Rtl ? DockStyle.Right : DockStyle.Left;
        _sidebar.Width = NSidebar.ExpandedWidth;
        _sidebar.CollapseTooltip = L.T("nav.collapse");
        _sidebar.ExpandTooltip = L.T("nav.expand");
        _sidebar.Language.SelectedIndex = 0;
        _sidebar.Language.DisabledOptions.Add(1);
        _sidebar.Language.DisabledOptions.Add(2);
        _sidebar.SelectedIndexChanged += (_, _) => ShowPage(_sidebar.SelectedIndex);
        _sidebar.CollapsedChanged += (_, _) => _sidebarCollapsedToggle?.Invoke();

        _statusBar.HpLabel = L.T("status.hp");
        _statusBar.MpLabel = L.T("status.mp");
        _statusBar.ZerkLabel = L.T("status.zerk");

        int startPage = 0;
        var args = Environment.GetCommandLineArgs();
        int pageArg = Array.IndexOf(args, "--page");
        if (pageArg >= 0 && pageArg + 1 < args.Length && int.TryParse(args[pageArg + 1], out int pg))
            startPage = Math.Clamp(pg, 0, pages.Count - 1);
        if (args.Contains("--collapsed")) _sidebar.Collapsed = true;

        var main = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        main.Controls.Add(_pageHost);
        main.Controls.Add(BuildBottomDock());
        main.Controls.Add(_statusBar);

        Controls.Add(main);
        Controls.Add(_sidebar);

        _sidebar.SelectedIndex = startPage;
        ShowPage(startPage);
    }

    private Action? _sidebarCollapsedToggle;

    private void ShowPage(int index)
    {
        if (index < 0 || index >= _pages.Count) return;
        _pageHost.SuspendLayout();
        for (int i = 0; i < _pages.Count; i++)
            _pages[i].Visible = i == index;
        _pageHost.ResumeLayout(true);
        _pages[index].PerformLayout();
        if (index == ChatPageIndex) _chatList.Invalidate();
    }

    private Control BuildBottomDock()
    {
        var dock = new NRow
        {
            Dock = DockStyle.Bottom,
            Height = Theme.Px(212),
            BackColor = Theme.SurfaceLow,
            Padding = new Padding(Theme.Px(12)),
            Spacing = Theme.Px(12),
            FillHeight = true,
            AutoHeight = false,
        };
        dock.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.OutlineVariant);
            e.Graphics.DrawLine(pen, 0, 0, dock.Width, 0);
        };

        // ---- Log ----
        var toolbar = new NFlow { SpacingX = Theme.Px(6) };
        string[] chipKeys = { "log.all", "log.warning", "log.alarm", "log.network" };
        Color[] chipColors = { Theme.Primary, Theme.Warning, Theme.Error, Theme.Network };
        for (int i = 0; i < chipKeys.Length; i++)
        {
            int idx = i;
            var chip = new NChip(L.T(chipKeys[i]), chipColors[i], i == 0) { AutoCheck = false };
            chip.Click += (_, _) =>
            {
                _logFilter = idx;
                for (int j = 0; j < _logChips.Count; j++) _logChips[j].Checked = j == idx;
                RebuildLogView();
            };
            _logChips.Add(chip);
            toolbar.Controls.Add(chip);
        }
        toolbar.Controls.Add(new NLabel("").Fill(10));
        _logSearch.TextChanged += (_, _) => RebuildLogView();
        toolbar.Controls.Add(_logSearch);
        var clearLog = new NButton(L.T("log.clear"), Glyphs.Clear) { Compact = true };
        clearLog.Click += (_, _) =>
        {
            _logEntries.Clear();
            _log.Clear();
        };
        toolbar.Controls.Add(clearLog);

        _log.RowHeight = Theme.Px(19);
        _log.DrawRow = DrawLogRow;
        _log.ContextMenuStrip = BuildCopyMenu(_log, o => FormatLog((LogEntry)o));
        _log.KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.C && _log.SelectedItem is LogEntry le)
                Clipboard.SetText(FormatLog(le));
        };

        var logPanel = new NFillLast { Spacing = Theme.Px(8), MinFillHeight = Theme.Px(60) };
        logPanel.Controls.Add(toolbar);
        logPanel.Controls.Add(_log);
        logPanel.Weight(2.1f, 380);

        // ---- Aksiyonlar ----
        var actions = new NStack { Spacing = Theme.Px(6) };
        actions.Controls.Add(ButtonRow(_clientStartButton, _clientKillButton));
        actions.Controls.Add(ButtonRow(_clientHideButton, _townButton));
        actions.Controls.Add(ButtonRow(_botStartButton, _botStopButton));
        actions.Controls.Add(ButtonRow(_saveSettingsButton));
        actions.Weight(1f, 280);

        _clientStartButton.Click += (_, _) => StartBot();
        _botStartButton.Click += (_, _) => _engine.StartAutomation();
        _botStopButton.Click += (_, _) => _engine.StopAutomation();
        _clientKillButton.Click += (_, _) =>
        {
            if (NDialog.Confirm(this, AppTitle, L.T("dlg.killClient"), L.T("dlg.yes"), L.T("dlg.no"), danger: true))
                _clientWindow.Kill(AppendLog);
        };
        _clientHideButton.Click += (_, _) => ToggleClientVisibility();
        _townButton.Click += (_, _) =>
        {
            if (_proxy?.Agent == null) { AppendLog(L.T("log.townNotConnected")); return; }
            _townLoop.UseReturnScroll();
        };
        _saveSettingsButton.Click += (_, _) => SaveSettings(manual: true);

        dock.Controls.Add(logPanel);
        dock.Controls.Add(actions);
        return dock;
    }

    private static NRow ButtonRow(params Control[] buttons)
    {
        var row = new NRow { Spacing = Theme.Px(6) };
        foreach (var b in buttons) row.Controls.Add(b.Weight(1f, 60));
        return row;
    }

    private ContextMenuStrip BuildCopyMenu(NListView list, Func<object, string> format)
    {
        var menu = new ContextMenuStrip { Renderer = new NMenuRenderer(), BackColor = Theme.Surface, ForeColor = Theme.OnSurface };
        var copy = new ToolStripMenuItem(L.T("menu.copy"));
        copy.Click += (_, _) => { if (list.SelectedItem is { } o) Clipboard.SetText(format(o)); };
        var copyAll = new ToolStripMenuItem(L.T("menu.copyAll"));
        copyAll.Click += (_, _) =>
        {
            if (list.Count == 0) return;
            Clipboard.SetText(string.Join(Environment.NewLine, list.Items.Select(format)));
        };
        menu.Items.Add(copy);
        menu.Items.Add(copyAll);
        menu.Opening += (_, _) => copy.Enabled = list.SelectedItem != null;
        return menu;
    }

    // ---------------- Sistem Tepsisi ----------------
    private NotifyIcon BuildTrayIcon()
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new NMenuRenderer(),
            BackColor = Theme.Surface,
            ForeColor = Theme.OnSurface,
        };
        _trayToggleBot.Click += (_, _) => { if (_isBotHidden) ShowBotWindow(); else HideBotWindow(); };
        _trayToggleClient.Click += (_, _) => ToggleClientVisibility();
        var exitItem = new ToolStripMenuItem(L.T("tray.exit"));
        exitItem.Click += (_, _) => { _isBotHidden = false; Close(); };

        menu.Items.Add(_trayToggleBot);
        menu.Items.Add(_trayToggleClient);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        var tray = new NotifyIcon
        {
            Icon = _appIcon ?? Icon ?? SystemIcons.Application,
            Text = AppTitle,
            ContextMenuStrip = menu,
            Visible = true,
        };
        tray.DoubleClick += (_, _) => ShowBotWindow();
        return tray;
    }

    private void HideBotWindow()
    {
        // ShowInTaskbar değiştirilmez: bu özellik pencere tutamacını yeniden oluşturup formu kendiliğinden geri gösterebiliyordu.
        _isBotHidden = true;
        _trayToggleBot.Text = L.T("tray.showBot");
        _trayToggleBot.Checked = true;
        Hide();
    }

    private void ShowBotWindow()
    {
        _isBotHidden = false;
        _trayToggleBot.Text = L.T("tray.hideBot");
        _trayToggleBot.Checked = false;
        Show();
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        Activate();
        _entitiesDirty = _inventoryDirty = _skillsDirty = true;
    }

    private void ToggleClientVisibility()
    {
        bool hidden = _clientWindow.Toggle(AppendLog);
        _trayToggleClient.Checked = hidden;
        _trayToggleClient.Text = hidden ? L.T("tray.showClient") : L.T("tray.hideClient");
        _clientHideButton.Text = hidden ? L.T("act.showClient") : L.T("act.hideClient");
        _clientHideButton.Glyph = hidden ? Glyphs.View : Glyphs.Hide;
    }

    private void RefreshBotControls(bool running)
    {
        _botStartButton.Enabled = !running;
        _botStopButton.Enabled = running;
        if (running && _botStartedAt == null) _botStartedAt = DateTime.Now;
        if (!running) _botStartedAt = null;
        _statusBar.SetBot(running ? L.T("bot.running") : L.T("bot.stopped"), running ? Theme.Success : Theme.Error);
        UpdateTitle();
    }

    private void UpdateTitle()
    {
        string nick = string.IsNullOrEmpty(_game.Me.Name) ? "N/A" : _game.Me.Name;
        string text = $"{AppTitle} - {nick} - {_connectionText}";
        if (Text != text) Text = text;
        _trayIcon.Text = text.Length > 63 ? text[..63] : text;
    }

    private void StopTargetSupportFromGmRadar()
    {
        bool wasEnabledOrRunning = _settings.TargetSupport.Enabled;
        _settings.TargetSupport.Enabled = false;
        _targetSupport.Stop();

        RunOnUi(() =>
        {
            _suppressAutoSave = true;
            try
            {
                if (_targetSupportEnabledCheck != null)
                    _targetSupportEnabledCheck.Checked = false;
            }
            finally
            {
                _suppressAutoSave = false;
            }
            RefreshTargetSupportStatus(_targetSupport.CurrentStatus);
        });

        if (wasEnabledOrRunning)
            AppendLog(L.T("log.gmStoppedTs"));
    }

    // ---------------- Bağlantı / Client ----------------
    private void StartBot()
    {
        var l = _settings.Login;
        l.ClientPath = _clientPath.Text.Trim();
        if (!File.Exists(l.ClientPath))
        {
            NDialog.Info(this, AppTitle, L.T("dlg.clientNotFound"), L.T("dlg.ok"));
            return;
        }
        if (l.GatewayHost == "")
        {
            NDialog.Info(this, AppTitle, L.T("dlg.enterGateway"), L.T("dlg.ok"));
            return;
        }

        _engine.OnAgentDisconnected();
        _protection.ResetCooldowns();
        _gmRadar.ResetCooldowns();
        _game.InGame = false;
        _loadedProfileChar = null;
        _portMonitor?.Dispose();
        _portMonitor = null;
        _hostsRedirect?.Dispose();
        _hostsRedirect = null;
        _portProxy?.Dispose();
        _portProxy = null;
        _proxy?.Dispose();

        var agentHandler = new AgentPacketHandler(_game, () => _itemDb);
        agentHandler.Log += AppendLog;
        bool exitRequested = false;
        agentHandler.LogoutRequested += mode =>
        {
            exitRequested = mode == 1;
            AppendLog(mode == 1 ? L.T("log.exitRequested") : L.T("log.toCharSelect"));
        };

        int localGatewayPort = l.UsePortProxy ? l.LocalGatewayPort : l.GatewayPort;
        string? redirectedDomain = l.UseHostsRedirect ? l.GatewayDomain : null;

        _proxy = new BotProxy(l.GatewayHost, l.GatewayPort, localGatewayPort, l.LocalAgentPort, redirectedDomain)
        {
            AgentPacketHandler = agentHandler.Handle,
        };
        _proxy.Log += AppendLog;
        _proxy.AgentConnected += () =>
        {
            _engine.OnAgentConnected();
            RunOnUi(() => SetConnectionStatus(L.T("conn.connecting"), Theme.Warning));
        };
        _proxy.AgentDisconnected += () =>
        {
            _game.InGame = false;
            _inGameSince = null;
            _engine.OnAgentDisconnected();
            _protection.ResetCooldowns();
            _gmRadar.ResetCooldowns();
            agentHandler.Reset();
            RunOnUi(() => SetConnectionStatus(L.T("conn.disconnected"), Theme.Error));

            // Oyundan "Çıkış" sonrası client beyaz ekranda asılı kalırsa (görev çubuğunda kalıyor) 4 sn sonra kapat.
            if (exitRequested && _settings.Login.AutoCloseClientOnExit)
            {
                exitRequested = false;
                int pid = _clientWindow.ClientPid;
                Task.Run(async () =>
                {
                    await Task.Delay(4000);
                    if (_clientWindow.ClientPid == pid && _clientWindow.IsClientRunning())
                    {
                        AppendLog(L.T("log.clientStuck"));
                        _clientWindow.Kill(AppendLog);
                    }
                });
            }
        };
        try
        {
            _proxy.Start();
        }
        catch (Exception ex)
        {
            AppendLog(L.F("log.proxyFailed", ex.Message));
            return;
        }

        string listenIp = string.IsNullOrWhiteSpace(l.PortProxyListenAddress) ? "127.0.0.1" : l.PortProxyListenAddress.Trim();

        if (l.UsePortProxy)
        {
            if (listenIp.Equals(l.GatewayHost, StringComparison.OrdinalIgnoreCase))
                AppendLog(L.T("log.listenIpLoop"));

            try
            {
                _portProxy = new PortProxyRedirector(listenIp, l.GatewayPort, l.LocalGatewayPort, AppendLog);
                _portProxy.Start();
            }
            catch (Exception ex)
            {
                AppendLog(L.F("log.portProxyError", ex.Message));
                _portProxy?.Dispose();
                _portProxy = null;
                SetConnectionStatus(L.T("conn.error"), Theme.Error);
                return;
            }
        }

        if (l.UseHostsRedirect && !string.IsNullOrWhiteSpace(l.GatewayDomain))
        {
            if (l.GatewayHost.Equals(l.GatewayDomain, StringComparison.OrdinalIgnoreCase))
                AppendLog(L.T("log.gatewayIpHint"));

            try
            {
                _hostsRedirect = new HostsRedirector(l.GatewayDomain, listenIp, AppendLog);
                _hostsRedirect.Start();
            }
            catch (Exception ex)
            {
                AppendLog(L.F("log.hostsError", ex.Message));
                _hostsRedirect?.Dispose();
                _hostsRedirect = null;
                _portProxy?.Dispose();
                _portProxy = null;
                SetConnectionStatus(L.T("conn.error"), Theme.Error);
                return;
            }
        }

        SetConnectionStatus(L.T("conn.clientOpening"), Theme.Warning);
        _startButton.Enabled = false;
        _clientStartButton.Enabled = false;
        Task.Run(() =>
        {
            try
            {
                EnsureItemDatabaseLoaded(l.ClientPath);
                ApplyFakeConsoleSetting(l.ClientPath, quietIfUnchanged: true);

                if (l.MonitorClientPorts)
                {
                    _portMonitor = new TcpPortMonitor(listenIp, l.GatewayHost, AppendLog);
                    _portMonitor.StartSynCapture();
                }

                int pid = ClientLauncher.Launch(l.ClientPath, l.ClientArguments, AppendLog);
                _clientWindow.SetClientPid(pid);
                _clientStartedAt = DateTime.Now;
                _inGameSince = null;
                _netAuditor?.Dispose();
                _netAuditor = new ExternalConnectionAuditor(pid, new[] { localGatewayPort, l.LocalAgentPort }, AppendLog);
                RunOnUi(() =>
                {
                    _trayToggleClient.Checked = false;
                    _clientHideButton.Text = L.T("act.hideClient");
                    _clientHideButton.Glyph = Glyphs.Hide;
                });
                _portMonitor?.StartPidMonitor(pid);
                AppendLog(L.F("log.clientOpened", pid));
                RunOnUi(() => SetConnectionStatus(L.T("conn.clientOpen"), Theme.Warning));
            }
            catch (Exception ex)
            {
                AppendLog(L.F("log.clientFailed", ex.Message));
                RunOnUi(() => SetConnectionStatus(L.T("conn.error"), Theme.Error));
            }
            finally
            {
                RunOnUi(() =>
                {
                    _startButton.Enabled = true;
                    _clientStartButton.Enabled = true;
                });
            }
        });
    }

    private void SetConnectionStatus(string text, Color color)
    {
        _connectionText = text;
        _connectionColor = color;
        _status.Text = L.F("conn.statusLine", text);
        _status.Accent = color;
        _statusBar.SetConnection(text, color);
        UpdateTitle();
    }

    // ---------------- Log ----------------
    private static LogKind ClassifyLog(string message)
    {
        if (message.StartsWith("[AĞ DENETİMİ]", StringComparison.Ordinal)) return LogKind.NetAudit;
        if (message.Contains("[ALARM]", StringComparison.OrdinalIgnoreCase)) return LogKind.Alarm;
        if (message.Contains("[Uyarı]", StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("Uyarı:", StringComparison.OrdinalIgnoreCase)) return LogKind.Warning;
        if (message.Contains("Proxy", StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("[Port", StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("hosts", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("SYN", StringComparison.Ordinal)) return LogKind.Network;
        return LogKind.Normal;
    }

    private bool LogPassesFilter(LogEntry e)
    {
        bool kindOk = _logFilter switch
        {
            1 => e.Kind == LogKind.Warning,
            2 => e.Kind == LogKind.Alarm,
            3 => e.Kind is LogKind.Network or LogKind.NetAudit,
            _ => true,
        };
        if (!kindOk) return false;
        string q = _logSearch.Text.Trim();
        return q.Length == 0 || e.Text.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private void RebuildLogView()
    {
        _log.SetItems(_logEntries.Where(LogPassesFilter));
        _log.ScrollToBottom();
    }

    private static string FormatLog(LogEntry e) => $"[{e.Time:HH:mm:ss}] {e.Text}";

    private void DrawLogRow(Graphics g, object item, Rectangle row, RowState state)
    {
        var e = (LogEntry)item;
        Color color = e.Kind switch
        {
            LogKind.NetAudit => Theme.NetAudit,
            LogKind.Alarm => Theme.Error,
            LogKind.Warning => Theme.Warning,
            _ => Theme.OnSurfaceVariant,
        };
        var font = e.Kind is LogKind.Alarm or LogKind.NetAudit ? Theme.MonoBold : Theme.Mono;
        var r = Theme.Mirror(new Rectangle(row.X + Theme.Px(8), row.Y, row.Width - Theme.Px(12), row.Height), _log.Width);
        Theme.TextLeft(g, FormatLog(e), font, r, color);
    }

    private void AppendLog(string message) => RunOnUi(() =>
    {
        if (_log.IsDisposed) return;
        var entry = new LogEntry(DateTime.Now, message, ClassifyLog(message));
        _logEntries.Add(entry);
        if (_logEntries.Count > MaxLogEntries)
        {
            int drop = MaxLogEntries / 5;
            var dropped = _logEntries.Take(drop).ToHashSet();
            _logEntries.RemoveRange(0, drop);
            int viewDrop = 0;
            while (viewDrop < _log.Count && dropped.Contains((LogEntry)_log.Items[viewDrop])) viewDrop++;
            _log.RemoveFirst(viewDrop);
        }
        if (LogPassesFilter(entry)) _log.Add(entry);
    });

    private void OnUiTimer()
    {
        // Gizliyken arayüz listeleri yenilenmez (pencere asla kendiliğinden açılmaz); gösterilince kirli bayraklar işlenir.
        if (_isBotHidden || !Visible) return;

        RefreshStatsDynamic();
        if (_entitiesDirty)
        {
            _entitiesDirty = false;
            RefreshNearbyPlayers();
            RefreshNearbyMobs();
        }
        if (_inventoryDirty)
        {
            _inventoryDirty = false;
            RefreshProtectionInventory();
            RefreshPotCombos();
        }
        if (_skillsDirty)
        {
            _skillsDirty = false;
            RefreshResSkillsCombo();
            RefreshSkillLists();
        }
    }

    private void RefreshCharacter()
    {
        var me = _game.Me;
        if (!string.IsNullOrWhiteSpace(me.Name) &&
            !string.Equals(_loadedProfileChar, me.Name, StringComparison.OrdinalIgnoreCase))
        {
            LoadCharacterProfile(me.Name);
        }

        if (_game.InGame && _connectionText != L.T("conn.inGame"))
            SetConnectionStatus(L.T("conn.inGame"), Theme.Success);
        if (_game.InGame && _inGameSince == null)
            _inGameSince = DateTime.Now;

        string name = string.IsNullOrEmpty(me.Name) ? "-" : me.Name;
        _tileChar.Value = name;
        _tileLevel.Value = me.Level == 0 ? "-" : me.Level.ToString();
        _tileSp.Value = me.SkillPoints.ToString("N0");
        _tileGold.Value = me.Gold.ToString("N0");
        _tileKills.Value = _game.KilledMobCount.ToString("N0");
        _hpText.Text = $"{me.Hp:N0} / {me.MaxHp:N0} (%{me.HpPercent})";
        _hpBar.Value = Math.Clamp(me.HpPercent, 0, 100);
        _mpText.Text = $"{me.Mp:N0} / {me.MaxMp:N0} (%{me.MpPercent})";
        _mpBar.Value = Math.Clamp(me.MpPercent, 0, 100);
        _zerkText.Text = L.F("dash.zerkValue", me.Berserk);
        _zerkBar.Value = Math.Clamp((int)me.Berserk, 0, 5);
        _badStatusPill.Text = me.HasBadStatus ? L.T("dash.debuff") : L.T("dash.clean");
        _badStatusPill.Accent = me.HasBadStatus ? Theme.Warning : Theme.Success;

        _statusBar.CharName = name;
        _statusBar.LevelText = me.Level == 0 ? "" : L.F("status.level", me.Level);
        _statusBar.Hp = Math.Clamp(me.HpPercent, 0, 100);
        _statusBar.Mp = Math.Clamp(me.MpPercent, 0, 100);
        _statusBar.Berserk = Math.Clamp((int)me.Berserk, 0, 5);
        UpdateTitle();
    }

    private static string FormatSpan(DateTime? since)
    {
        if (since is not { } s) return "00:00:00";
        var span = DateTime.Now - s;
        return $"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}";
    }

    private void RefreshStatsDynamic()
    {
        var pos = _game.Me.Position;
        if (pos.IsValid)
        {
            var w = pos.ToWorld();
            _tilePos.Value = $"{w.X:0}, {w.Y:0}";
            _tilePos.Sub = L.F("dash.region", pos.XSector, pos.YSector);
        }
        else
        {
            _tilePos.Value = "-";
            _tilePos.Sub = L.T("dash.posUnknown");
        }

        _tileKills.Value = _game.KilledMobCount.ToString("N0");
        string uptime = FormatSpan(_botStartedAt);
        _tileUptime.Value = uptime;
        _statusBar.Uptime = uptime;
        bool clientAlive = _clientWindow.IsClientRunning();
        if (!clientAlive) _clientStartedAt = null;
        _tileClient.Value = clientAlive ? FormatSpan(_clientStartedAt) : L.T("dash.closed");
        _tileClient.Sub = clientAlive ? L.T("dash.clientRunning") : L.T("dash.clientNotRunning");
        _tileInGame.Value = _game.InGame ? FormatSpan(_inGameSince) : "-";
        _tileInGame.Sub = _connectionText;
        string botState = _engine.IsRunning ? (_townLoop.IsBusy ? L.T("bot.townLoop") : L.T("bot.running")) : L.T("bot.stopped");
        _tileUptime.Sub = botState;
        _botStatePill.Text = L.F("dash.botState", botState);
        _botStatePill.Accent = _engine.IsRunning ? (_townLoop.IsBusy ? Theme.Warning : Theme.Success) : Theme.Error;
        if (_engine.IsRunning)
            _statusBar.SetBot(_townLoop.IsBusy ? L.T("bot.townLoop") : L.T("bot.running"), _townLoop.IsBusy ? Theme.Warning : Theme.Success);
    }

    private void LoadCharacterProfile(string charName)
    {
        _loadedProfileChar = charName;
        try
        {
            bool existed = _settings.LoadOrCreateCharacterProfile(SettingsFile, charName, out string profilePath);
            if (existed)
            {
                SyncUiFromSettings();
                _settings.Save(SettingsFile);
                AppendLog(L.F("log.profileLoaded", profilePath));
            }
            else
            {
                AppendLog(L.F("log.profileCreated", profilePath));
            }
            RefreshSettingsPageInfo();
        }
        catch (Exception ex)
        {
            AppendLog(L.F("log.profileFailed", ex.Message));
        }
    }

    private void SyncUiFromSettings()
    {
        _suppressAutoSave = true;
        try
        {
            foreach (var sync in _syncUiFromSettings)
                sync();

            RefreshHotkeyUi();
            RefreshGmWatchList();
            RefreshCommandersList();
            RefreshResSkillsCombo();
            RefreshTargetMasters();
            RefreshSkillLists();
            RefreshPotCombos();
            SyncAreaUi();
            _targetSupport.NotifyHotkeyConfigChanged();
        }
        finally
        {
            _suppressAutoSave = false;
        }
    }

    private void AutoSaveSettings()
    {
        if (_suppressAutoSave) return;
        SaveSettings(manual: false);
    }

    private void SaveSettings(bool manual)
    {
        try
        {
            string? profilePath = _settings.SaveAll(SettingsFile, _game.Me.Name);
            if (manual)
            {
                string info = profilePath != null
                    ? $"{SettingsFile} + {Path.GetFileName(profilePath)}"
                    : SettingsFile;
                AppendLog(L.F("log.settingsSaved", info));
            }
        }
        catch (Exception ex)
        {
            AppendLog(L.F("log.settingsSaveFailed", ex.Message));
        }
    }

    private void EnsureItemDatabaseLoaded(string clientPath)
    {
        string mediaPath = Path.Combine(Path.GetDirectoryName(clientPath) ?? "", "Media.pk2");
        if (_itemDb != null && string.Equals(_itemDbPath, mediaPath, StringComparison.OrdinalIgnoreCase))
            return;
        if (!File.Exists(mediaPath))
        {
            AppendLog(L.F("log.mediaMissing", mediaPath));
            return;
        }

        try
        {
            _itemDb = ItemDatabase.LoadFromMediaPk2(mediaPath);
            _itemDbPath = mediaPath;
            var catalogRes = _itemDb.GetCatalogResSkills();
            _game.SetCatalogResSkills(catalogRes);
            AppendLog(L.F("log.mediaLoaded", _itemDb.Count, _itemDb.CharacterCount, _itemDb.SkillCount, _itemDb.ResSkillCount,
                _itemDb.SkillFilesParsed, _itemDb.SkillFilesFound));
            if (_itemDb.TryGetResSkill(8383, out var godly))
                AppendLog(L.F("log.skilldataDecrypted", godly.DisplayName));
        }
        catch (Exception ex)
        {
            AppendLog(L.F("log.mediaFailed", ex.Message));
        }
    }

    /// <summary>Fake Game Console ayarını Media.pk2'ye uygular (client kapalıyken).</summary>
    private bool ApplyFakeConsoleSetting(string clientPath, bool quietIfUnchanged)
    {
        string mediaPath = Path.Combine(Path.GetDirectoryName(clientPath) ?? "", "Media.pk2");
        if (!File.Exists(mediaPath))
        {
            AppendLog(L.F("log.fcMediaMissing", mediaPath));
            return false;
        }
        try
        {
            bool want = _settings.Extra.FakeConsoleEnabled;
            var state = FakeConsolePatcher.GetState(mediaPath);
            bool isOn = state is FakeConsolePatcher.State.Enabled or FakeConsolePatcher.State.EnabledManual;
            if (isOn == want)
            {
                if (!quietIfUnchanged)
                    AppendLog(want ? L.T("log.fcAlreadyOn") : L.T("log.fcAlreadyOff"));
                return true;
            }
            if (_clientWindow.IsClientRunning())
            {
                AppendLog(L.T("log.fcClientOpen"));
                return false;
            }
            string backupDir = Path.Combine(AppContext.BaseDirectory, "backup");
            return FakeConsolePatcher.SetEnabled(mediaPath, want, backupDir, AppendLog);
        }
        catch (Exception ex)
        {
            AppendLog(L.F("log.fcError", ex.Message));
            return false;
        }
    }

    // ---------------- Yardımcılar ----------------
    private void RunOnUi(Action action)
    {
        if (IsDisposed) return;
        try
        {
            if (InvokeRequired) BeginInvoke(action);
            else action();
        }
        catch (ObjectDisposedException) { }
        catch (InvalidOperationException) { }
    }
}
