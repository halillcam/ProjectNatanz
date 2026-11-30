using System.Reflection;
using NetBot.Core.Config;
using NetBot.Core.Game;
using NetBot.Core.Launch;
using NetBot.Core.Network;

namespace NetBot.App;

public sealed class MainForm : Form
{
    private const string SettingsFile = "settings.json";
    private const string AppTitle = "CapCut Video Capture";

    private readonly BotSettings _settings = BotSettings.Load(SettingsFile);
    private readonly GameState _game = new();
    private readonly BotEngine _engine = new();
    private readonly AlertSoundPlayer _soundPlayer = new();
    private readonly ProtectionController _protection;
    private readonly GmRadarController _gmRadar;
    private readonly PartyCommandController _partyCommand;
    private readonly AutoResController _autoRes;
    private readonly TargetSupportController _targetSupport;
    private readonly ClientWindowHelper _clientWindow = new();
    private readonly List<Action> _syncUiFromSettings = new();

    private bool _suppressAutoSave;
    private string? _loadedProfileChar;
    private ItemDatabase? _itemDb;
    private string? _itemDbPath;
    private BotProxy? _proxy;
    private PortProxyRedirector? _portProxy;
    private HostsRedirector? _hostsRedirect;
    private TcpPortMonitor? _portMonitor;
    private Icon? _appIcon;

    // Sistem tepsisi
    private readonly NotifyIcon _trayIcon;
    private readonly ToolStripMenuItem _trayToggleBot = new("Botu Gizle");
    private readonly ToolStripMenuItem _trayToggleClient = new("Client'ı Gizle");

    // Sabit üst kontrol barı
    private readonly SroButton _saveSettingsButton = new() { Text = "Ayarları Kaydet", AutoSize = true };
    private readonly SroButton _botStartButton = new() { Text = "Botu Başlat", AutoSize = true, AccentIndicator = DarkTheme.Success };
    private readonly SroButton _botStopButton = new() { Text = "Botu Durdur", AutoSize = true, Enabled = false, AccentIndicator = DarkTheme.Danger };
    private readonly Label _botStatusLabel = new()
    {
        AutoSize = true,
        Text = "Bot: Durduruldu",
        ForeColor = DarkTheme.Danger,
        Font = DarkTheme.BoldFont,
        Margin = new Padding(14, 7, 6, 0),
    };

    // Alt konsol (kırmızı alarm vurgusu destekli RichTextBox)
    private readonly RichTextBox _log = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        DetectUrls = false,
        WordWrap = false,
        ScrollBars = RichTextBoxScrollBars.Vertical,
        BackColor = DarkTheme.LogBg,
        ForeColor = DarkTheme.Text,
        Font = DarkTheme.MonoFont,
    };

    // Giriş
    private readonly TextBox _clientPath = new() { Width = 335 };
    private readonly TextBox _clientArgs = new() { Width = 110 };
    private readonly TextBox _gatewayHost = new() { Width = 145 };
    private readonly TextBox _gatewayDomain = new() { Width = 225 };
    private readonly TextBox _portProxyListen = new() { Width = 125 };
    private readonly SroButton _startButton = new() { Text = "Oyunu Başlat / Bağlan", AutoSize = true, AccentIndicator = DarkTheme.TabActiveTop };
    private readonly Label _status = new() { AutoSize = true, Text = "Durum: Bekliyor", Font = DarkTheme.BoldFont, Margin = new Padding(8, 7, 0, 0) };
    private readonly Label _nick = new() { AutoSize = true, Text = "Nick: -", Font = DarkTheme.BoldFont };
    private readonly Label _level = new() { AutoSize = true, Text = "Level: -" };
    private readonly SroBar _hpBar = new() { Width = 355, Height = 24, FillColor = DarkTheme.HpFill, OverlayText = "HP: -" };
    private readonly SroBar _mpBar = new() { Width = 355, Height = 24, FillColor = DarkTheme.MpFill, OverlayText = "MP: -" };
    private readonly Label _badStatusLabel = new() { AutoSize = true, Text = "Durum Efekti: Temiz", ForeColor = DarkTheme.Muted };

    // Koruma + PvP Uyarı
    private readonly Label _protectionInventory = new()
    {
        AutoSize = true,
        ForeColor = DarkTheme.Muted,
        Text = "Envanter: Henüz yüklenmedi",
    };
    private readonly TextBox _alertSoundPath = new() { Width = 275 };
    private readonly TrackBar _alertVolumeTrack = new()
    {
        Minimum = 0,
        Maximum = 100,
        TickFrequency = 10,
        Width = 215,
        AutoSize = false,
        Height = 30,
    };
    private readonly Label _alertVolumeLabel = new() { AutoSize = true, Text = "%80", Margin = new Padding(4, 6, 0, 0) };

    // GM / GA / Event Radarı
    private readonly TextBox _gmSoundPath = new() { Width = 285 };
    private readonly TrackBar _gmVolumeTrack = new()
    {
        Minimum = 0,
        Maximum = 100,
        TickFrequency = 10,
        Width = 200,
        AutoSize = false,
        Height = 30,
    };
    private readonly Label _gmVolumeLabel = new() { AutoSize = true, Text = "%100", Margin = new Padding(4, 6, 0, 0) };
    private readonly TextBox _gmWhitelistBox = new() { Width = 345 };
    private readonly ListBox _gmWatchList = new() { Width = 235, Height = 102 };
    private readonly TextBox _gmWatchInput = new() { Width = 175 };

    // Party & CMD + Otomatik Res
    private readonly Label _partyNearbyHeader = new() { Text = "Çevredeki Oyuncular (0)", AutoSize = true, ForeColor = DarkTheme.GoldTitle, Font = DarkTheme.BoldFont };
    private readonly ListBox _nearbyPlayersList = new() { Width = 250, Height = 190 };
    private readonly ListBox _partyCmdList = new() { Width = 250, Height = 190 };
    private readonly ListBox _commandersList = new() { Width = 250, Height = 190 };
    private readonly TextBox _commanderInput = new() { Width = 220 };
    private readonly ComboBox _resSkillCombo = new() { Width = 330, DropDownStyle = ComboBoxStyle.DropDownList };

    // Target Support + Kısayol
    private readonly Label _targetNearbyHeader = new() { Text = "Çevredeki Oyuncular (0)", AutoSize = true, ForeColor = DarkTheme.GoldTitle, Font = DarkTheme.BoldFont };
    private readonly ListBox _partyList = new() { Width = 245, Height = 175 };
    private readonly ListBox _targetNearbyList = new() { Width = 245, Height = 175 };
    private readonly TextBox _targetMasterInput = new() { Width = 225 };
    private readonly Label _primaryLabel = new() { AutoSize = true };
    private readonly Label _backupLabel = new() { AutoSize = true };
    private readonly Label _activeMasterLabel = new()
    {
        AutoSize = true,
        Font = DarkTheme.BoldFont,
        ForeColor = DarkTheme.Muted,
        Text = "Aktif Master: - (Bekliyor)",
    };
    private readonly Label _lastTargetLabel = new()
    {
        AutoSize = true,
        Text = "Son Hedef: -",
    };
    private readonly Label _hotkeyStatusLabel = new()
    {
        AutoSize = true,
        ForeColor = DarkTheme.TabActiveTop,
        Font = DarkTheme.BoldFont,
        Text = "Kısayol: Yok (Sürekli Otomatik)",
    };
    private readonly TextBox _hotkeyBox = new()
    {
        Width = 155,
        ReadOnly = true,
        TextAlign = HorizontalAlignment.Center,
        Cursor = Cursors.Hand,
    };
    private readonly ComboBox _hotkeyModeCombo = new()
    {
        Width = 175,
        DropDownStyle = ComboBoxStyle.DropDownList,
    };
    private SroCheckBox? _targetSupportEnabledCheck;

    public MainForm()
    {
        SuspendLayout();
        DoubleBuffered = true;
        Text = AppTitle;
        MinimumSize = new Size(990, 730);
        ClientSize = new Size(1040, 770);
        BackColor = DarkTheme.Bg;
        ForeColor = DarkTheme.Text;
        Font = DarkTheme.UiFont;

        _appIcon = LoadAppIcon();
        if (_appIcon != null)
            Icon = _appIcon;

        _protection = new ProtectionController(_game, _settings.Protection, () => _proxy, _soundPlayer, AppendLog);
        _partyCommand = new PartyCommandController(_game, _settings.PartyCommand, () => _proxy, AppendLog);
        _autoRes = new AutoResController(_game, _settings.PartyCommand, () => _proxy, AppendLog);
        _targetSupport = new TargetSupportController(_game, _settings.TargetSupport, () => _proxy, AppendLog);
        _targetSupport.StatusChanged += s => RunOnUi(() => RefreshTargetSupportStatus(s));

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
        _engine.RegisterModule(_partyCommand);
        _engine.RegisterModule(_autoRes);
        _engine.RegisterModule(_targetSupport);

        _trayIcon = BuildTrayIcon();

        _suppressAutoSave = true;
        try
        {
            var tabs = new SroTabControl { Dock = DockStyle.Fill };
            tabs.TabPages.Add(BuildLoginTab());
            tabs.TabPages.Add(BuildProtectionTab());
            tabs.TabPages.Add(BuildPartyTab());
            tabs.TabPages.Add(BuildTargetSupportTab());

            Controls.Add(tabs);
            Controls.Add(BuildTopControlBar());
            Controls.Add(BuildConsolePanel());

            DarkTheme.ApplyRecursive(this);
            DarkTheme.EnableDoubleBufferRecursive(this);
        }
        finally
        {
            _suppressAutoSave = false;
            ResumeLayout(true);
        }

        _game.CharacterChanged += () => RunOnUi(RefreshCharacter);
        _game.InventoryChanged += () => RunOnUi(RefreshProtectionInventory);
        _game.SkillsChanged += () => RunOnUi(RefreshResSkillsCombo);
        _game.EntitiesChanged += () => RunOnUi(RefreshNearbyPlayers);
        _game.PartyChanged += () => RunOnUi(RefreshParty);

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
            _clientWindow.EnsureVisible();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _appIcon?.Dispose();
            _engine.Dispose();
            _soundPlayer.Dispose();
            _portMonitor?.Dispose();
            _hostsRedirect?.Dispose();
            _portProxy?.Dispose();
            _proxy?.Dispose();
        };

        RefreshGmWatchList();
        RefreshCommandersList();
        RefreshResSkillsCombo();
        RefreshTargetMasters();
        RefreshNearbyPlayers();
        RefreshTargetSupportStatus(_targetSupport.CurrentStatus);
        RefreshBotControls(_engine.IsRunning);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED: sekme geçişlerinde sıfır beyaz parlama
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        DarkTheme.ApplyDarkTitleBar(Handle);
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

    // ---------------- Sistem Tepsisi ----------------
    private NotifyIcon BuildTrayIcon()
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new SroMenuRenderer(),
            BackColor = DarkTheme.Surface,
            ForeColor = DarkTheme.Text,
        };
        _trayToggleBot.Click += (_, _) => ToggleBotVisibility();
        _trayToggleClient.Click += (_, _) => ToggleClientVisibility();
        var exitItem = new ToolStripMenuItem("Çıkış");
        exitItem.Click += (_, _) => Close();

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
        tray.DoubleClick += (_, _) => ToggleBotVisibility();
        return tray;
    }

    private void ToggleBotVisibility()
    {
        if (Visible)
        {
            Hide();
            ShowInTaskbar = false;
            _trayToggleBot.Checked = true;
        }
        else
        {
            ShowInTaskbar = true;
            Show();
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
            Activate();
            _trayToggleBot.Checked = false;
        }
    }

    private void ToggleClientVisibility()
    {
        bool hidden = _clientWindow.Toggle(AppendLog);
        _trayToggleClient.Checked = hidden;
    }

    // ---------------- Sabit Üst Kontrol Barı & Alt Konsol ----------------
    private Control BuildTopControlBar()
    {
        var bar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = DarkTheme.Surface,
            Padding = new Padding(10, 7, 10, 6),
        };
        bar.Paint += (_, e) =>
        {
            using var pen = new Pen(DarkTheme.Border);
            e.Graphics.DrawLine(pen, 0, bar.Height - 1, bar.Width, bar.Height - 1);
        };

        var row = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
        };

        _saveSettingsButton.Click += (_, _) => SaveSettings(manual: true);
        _botStartButton.Click += (_, _) => _engine.StartAutomation();
        _botStopButton.Click += (_, _) => _engine.StopAutomation();

        row.Controls.Add(_saveSettingsButton);
        row.Controls.Add(_botStartButton);
        row.Controls.Add(_botStopButton);
        row.Controls.Add(_botStatusLabel);
        bar.Controls.Add(row);
        return bar;
    }

    private Control BuildConsolePanel()
    {
        var wrap = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 148,
            BackColor = DarkTheme.Surface,
            Padding = new Padding(4, 5, 4, 4),
        };
        wrap.Paint += (_, e) =>
        {
            using var pen = new Pen(DarkTheme.Border);
            e.Graphics.DrawLine(pen, 0, 0, wrap.Width, 0);
            e.Graphics.DrawRectangle(pen, 3, 4, wrap.Width - 7, wrap.Height - 8);
        };
        wrap.Controls.Add(_log);
        return wrap;
    }

    private void RefreshBotControls(bool running)
    {
        _botStartButton.Enabled = !running;
        _botStopButton.Enabled = running;
        _botStatusLabel.Text = running ? "Bot: Çalışıyor" : "Bot: Durduruldu";
        _botStatusLabel.ForeColor = running ? DarkTheme.Success : DarkTheme.Danger;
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
            AppendLog("[ALARM] GM/Yetkili algılandığı için Target Support otomatik durduruldu!");
    }

    // ---------------- Giriş Sekmesi ----------------
    private TabPage BuildLoginTab()
    {
        var page = new SroTabPage("Giriş");
        var outer = NewStoneWrapFlow();

        var l = _settings.Login;
        _clientPath.Text = l.ClientPath;
        _clientPath.TextChanged += (_, _) => { l.ClientPath = _clientPath.Text.Trim(); AutoSaveSettings(); };
        var browse = new SroButton { Text = "Seç...", AutoSize = true };
        browse.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "sro_client.exe|sro_client.exe|Exe|*.exe" };
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _clientPath.Text = dlg.FileName;
                l.ClientPath = dlg.FileName;
                AutoSaveSettings();
                Task.Run(() => EnsureItemDatabaseLoaded(dlg.FileName));
            }
        };

        _startButton.Click += (_, _) => StartBot();
        _clientArgs.Text = l.ClientArguments;
        _clientArgs.TextChanged += (_, _) => { l.ClientArguments = _clientArgs.Text.Trim(); AutoSaveSettings(); };
        _gatewayHost.Text = l.GatewayHost;
        _gatewayHost.TextChanged += (_, _) => { l.GatewayHost = _gatewayHost.Text.Trim(); AutoSaveSettings(); };
        _gatewayDomain.Text = l.GatewayDomain;
        _gatewayDomain.TextChanged += (_, _) => { l.GatewayDomain = _gatewayDomain.Text.Trim(); AutoSaveSettings(); };
        _portProxyListen.Text = l.PortProxyListenAddress;
        _portProxyListen.TextChanged += (_, _) => { l.PortProxyListenAddress = _portProxyListen.Text.Trim(); AutoSaveSettings(); };

        var connBox = Card("Client & Proxy Bağlantısı", 565, 330);
        var cf = NewCardFlow();
        cf.Controls.Add(StripRow(Lbl("SRO Client:"), _clientPath, browse));
        cf.Controls.Add(StripRow(
            Lbl("Gateway IP:"), _gatewayHost,
            Lbl("Port:"), Number(() => l.GatewayPort, 1, 65535, v => l.GatewayPort = v),
            Lbl("Argüman:"), _clientArgs));
        cf.Controls.Add(StripRow(
            Lbl("Domain:"), _gatewayDomain,
            Check("hosts yönlendir", () => l.UseHostsRedirect, v => l.UseHostsRedirect = v)));
        cf.Controls.Add(StripRow(
            Check("netsh portproxy", () => l.UsePortProxy, v => l.UsePortProxy = v),
            Lbl("Listen IP:"), _portProxyListen));
        cf.Controls.Add(StripRow(
            Check("Port izle (SYN/TCP)", () => l.MonitorClientPorts, v => l.MonitorClientPorts = v)));

        cf.Controls.Add(Row(_startButton, _status));
        connBox.ContentPanel.Controls.Add(cf);

        var charBox = Card("Karakter Durumu", 415, 330);
        var chf = NewCardFlow();
        chf.Controls.Add(StripRow(_nick));
        chf.Controls.Add(StripRow(_level));
        chf.Controls.Add(_hpBar);
        chf.Controls.Add(_mpBar);
        chf.Controls.Add(StripRow(_badStatusLabel));
        charBox.ContentPanel.Controls.Add(chf);

        outer.Controls.Add(connBox);
        outer.Controls.Add(charBox);
        page.Controls.Add(outer);
        return page;
    }

    private void StartBot()
    {
        var l = _settings.Login;
        l.ClientPath = _clientPath.Text.Trim();
        if (!File.Exists(l.ClientPath))
        {
            MessageBox.Show(this, "sro_client.exe bulunamadı.", AppTitle);
            return;
        }
        if (l.GatewayHost == "")
        {
            MessageBox.Show(this, "Gateway adresini gir.", AppTitle);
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

        int localGatewayPort = l.UsePortProxy ? l.LocalGatewayPort : l.GatewayPort;
        string? redirectedDomain = l.UseHostsRedirect ? l.GatewayDomain : null;

        // Disk log kaydı kapalıdır: tüm loglar yalnızca arayüz altındaki konsol penceresinde gösterilir.
        _proxy = new BotProxy(l.GatewayHost, l.GatewayPort, localGatewayPort, l.LocalAgentPort, redirectedDomain)
        {
            AgentPacketHandler = agentHandler.Handle,
        };
        _proxy.Log += AppendLog;
        _proxy.AgentConnected += () =>
        {
            _engine.OnAgentConnected();
            RunOnUi(() => SetConnectionStatus("Durum: Oyuna bağlanıyor", DarkTheme.Warning));
        };
        _proxy.AgentDisconnected += () =>
        {
            _game.InGame = false;
            _engine.OnAgentDisconnected();
            _protection.ResetCooldowns();
            _gmRadar.ResetCooldowns();
            agentHandler.Reset();
            RunOnUi(() => SetConnectionStatus("Durum: Bağlantı koptu", DarkTheme.Danger));
        };
        try
        {
            _proxy.Start();
        }
        catch (Exception ex)
        {
            AppendLog($"Proxy başlatılamadı: {ex.Message}");
            return;
        }

        string listenIp = string.IsNullOrWhiteSpace(l.PortProxyListenAddress) ? "127.0.0.1" : l.PortProxyListenAddress.Trim();

        if (l.UsePortProxy)
        {
            if (listenIp.Equals(l.GatewayHost, StringComparison.OrdinalIgnoreCase))
                AppendLog("Uyarı: Listen IP, gerçek Gateway IP ile aynı. Bu durum BotProxy çıkışında döngü yaratabilir.");

            try
            {
                _portProxy = new PortProxyRedirector(listenIp, l.GatewayPort, l.LocalGatewayPort, AppendLog);
                _portProxy.Start();
            }
            catch (Exception ex)
            {
                AppendLog($"PortProxy hatası: {ex.Message}");
                _portProxy?.Dispose();
                _portProxy = null;
                SetConnectionStatus("Durum: Hata", DarkTheme.Danger);
                return;
            }
        }

        if (l.UseHostsRedirect && !string.IsNullOrWhiteSpace(l.GatewayDomain))
        {
            if (l.GatewayHost.Equals(l.GatewayDomain, StringComparison.OrdinalIgnoreCase))
                AppendLog("Uyarı: Gateway IP alanına alan adı yerine gerçek sunucu IP'sini yazmalısın.");

            try
            {
                _hostsRedirect = new HostsRedirector(l.GatewayDomain, listenIp, AppendLog);
                _hostsRedirect.Start();
            }
            catch (Exception ex)
            {
                AppendLog($"hosts hatası: {ex.Message}");
                _hostsRedirect?.Dispose();
                _hostsRedirect = null;
                _portProxy?.Dispose();
                _portProxy = null;
                SetConnectionStatus("Durum: Hata", DarkTheme.Danger);
                return;
            }
        }

        SetConnectionStatus("Durum: Client açılıyor", DarkTheme.Warning);
        _startButton.Enabled = false;
        Task.Run(() =>
        {
            try
            {
                EnsureItemDatabaseLoaded(l.ClientPath);

                if (l.MonitorClientPorts)
                {
                    _portMonitor = new TcpPortMonitor(listenIp, l.GatewayHost, AppendLog);
                    _portMonitor.StartSynCapture();
                }

                int pid = ClientLauncher.Launch(l.ClientPath, l.ClientArguments, AppendLog);
                _clientWindow.SetClientPid(pid);
                RunOnUi(() => _trayToggleClient.Checked = false);
                _portMonitor?.StartPidMonitor(pid);
                AppendLog($"Client açıldı (pid {pid}). Oyunda ID/PW ile giriş yap.");
                RunOnUi(() => SetConnectionStatus("Durum: Client açık, giriş bekleniyor", DarkTheme.Warning));
            }
            catch (Exception ex)
            {
                AppendLog($"Client başlatılamadı: {ex.Message}");
                RunOnUi(() => SetConnectionStatus("Durum: Hata", DarkTheme.Danger));
            }
            finally
            {
                RunOnUi(() => _startButton.Enabled = true);
            }
        });
    }

    private void SetConnectionStatus(string text, Color color)
    {
        _status.Text = text;
        _status.ForeColor = color;
    }

    private void AppendLog(string message) => RunOnUi(() =>
    {
        if (_log.IsDisposed) return;

        if (_log.TextLength > 60_000)
        {
            _log.ReadOnly = false;
            _log.Select(0, 20_000);
            _log.SelectedText = "";
            _log.ReadOnly = true;
        }

        bool isAlarm = message.Contains("[ALARM]", StringComparison.OrdinalIgnoreCase);
        bool isWarning = !isAlarm && (message.Contains("[Uyarı]", StringComparison.OrdinalIgnoreCase) ||
                                      message.StartsWith("Uyarı:", StringComparison.OrdinalIgnoreCase));

        string line = $"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}";
        _log.SelectionStart = _log.TextLength;
        _log.SelectionLength = 0;
        _log.SelectionColor = isAlarm ? DarkTheme.AlarmRed : (isWarning ? DarkTheme.Warning : DarkTheme.Text);
        _log.SelectionFont = isAlarm ? DarkTheme.MonoBoldFont : DarkTheme.MonoFont;
        _log.AppendText(line);
        _log.SelectionColor = DarkTheme.Text;
        _log.SelectionFont = DarkTheme.MonoFont;
        _log.ScrollToCaret();
    });

    private void RefreshCharacter()
    {
        var me = _game.Me;
        if (!string.IsNullOrWhiteSpace(me.Name) &&
            !string.Equals(_loadedProfileChar, me.Name, StringComparison.OrdinalIgnoreCase))
        {
            LoadCharacterProfile(me.Name);
        }

        if (_game.InGame)
            SetConnectionStatus("Durum: Oyunda (Bağlı)", DarkTheme.Success);

        _nick.Text = $"Nick: {(string.IsNullOrEmpty(me.Name) ? "-" : me.Name)}";
        _level.Text = $"Level: {(me.Level == 0 ? "-" : me.Level.ToString())}";
        _hpBar.OverlayText = $"HP: {me.Hp}/{me.MaxHp} (%{me.HpPercent})";
        _hpBar.Value = Math.Clamp(me.HpPercent, 0, 100);
        _mpBar.OverlayText = $"MP: {me.Mp}/{me.MaxMp} (%{me.MpPercent})";
        _mpBar.Value = Math.Clamp(me.MpPercent, 0, 100);
        _badStatusLabel.Text = me.HasBadStatus ? $"Durum Efekti: Debuff (0x{me.BadStatus:X})" : "Durum Efekti: Temiz";
        _badStatusLabel.ForeColor = me.HasBadStatus ? DarkTheme.Warning : DarkTheme.Muted;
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
                AppendLog($"Karakter profili yüklendi: {profilePath}");
            }
            else
            {
                AppendLog($"Karakter profili oluşturuldu: {profilePath}");
            }
        }
        catch (Exception ex)
        {
            AppendLog($"Profil yüklenemedi: {ex.Message}");
        }
    }

    private void SyncUiFromSettings()
    {
        _suppressAutoSave = true;
        try
        {
            foreach (var sync in _syncUiFromSettings)
                sync();

            _alertSoundPath.Text = _settings.Protection.PlayerAttackSoundPath;
            int vol = Math.Clamp(_settings.Protection.AlertVolumePercent, 0, 100);
            _alertVolumeTrack.Value = vol;
            _alertVolumeLabel.Text = $"%{vol}";

            _gmSoundPath.Text = _settings.GmRadar.AlarmSoundPath;
            int gmVol = Math.Clamp(_settings.GmRadar.AlarmVolumePercent, 0, 100);
            _gmVolumeTrack.Value = gmVol;
            _gmVolumeLabel.Text = $"%{gmVol}";
            _gmWhitelistBox.Text = _settings.GmRadar.WhitelistCsv;

            RefreshHotkeyUi();
            RefreshGmWatchList();
            RefreshCommandersList();
            RefreshResSkillsCombo();
            RefreshTargetMasters();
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
                    ? $"{SettingsFile} ve {Path.GetFileName(profilePath)}"
                    : SettingsFile;
                AppendLog($"Ayarlar kaydedildi: {info}");
            }
        }
        catch (Exception ex)
        {
            AppendLog($"Ayarlar kaydedilemedi: {ex.Message}");
        }
    }

    // ---------------- Koruma & GM Radarı Sekmesi ----------------
    private TabPage BuildProtectionTab()
    {
        var p = _settings.Protection;
        var g = _settings.GmRadar;
        var page = new SroTabPage("Koruma");
        var outer = NewStoneWrapFlow();

        var potBox = Card("Otomatik Pot, Pill & Gecikme (mBot)", 505, 315);
        var pf = NewCardFlow();
        pf.Controls.Add(StripRow(
            Check("HP pot kullan, HP % altında:", () => p.UseHpPotion, v => p.UseHpPotion = v),
            Number(() => p.HpPotionPercent, 1, 99, v => p.HpPotionPercent = v)));
        pf.Controls.Add(StripRow(
            Check("MP pot kullan, MP % altında:", () => p.UseMpPotion, v => p.UseMpPotion = v),
            Number(() => p.MpPotionPercent, 1, 99, v => p.MpPotionPercent = v)));
        pf.Controls.Add(StripRow(
            Check("Vigor kullan, HP %:", () => p.UseVigorPotion, v => p.UseVigorPotion = v),
            Number(() => p.VigorHpPercent, 1, 99, v => p.VigorHpPercent = v),
            Lbl("MP %:"),
            Number(() => p.VigorMpPercent, 1, 99, v => p.VigorMpPercent = v)));
        pf.Controls.Add(StripRow(
            Check("Universal pill kullan", () => p.UseUniversalPill, v => p.UseUniversalPill = v),
            Check("Purification pill kullan", () => p.UsePurificationPill, v => p.UsePurificationPill = v)));
        pf.Controls.Add(StripRow(
            Lbl("Pot bekleme süresi (ms):"),
            Number(() => p.PotionCooldownMs, 100, 10000, v => p.PotionCooldownMs = v)));
        pf.Controls.Add(StripRow(
            Lbl("Gecikme (ms):"),
            Number(() => p.UseDelayMs, 0, 5000, v => p.UseDelayMs = v),
            Lbl("+ Rastgele sapma (ms):"),
            Number(() => p.UseDelayJitterMs, 0, 2000, v => p.UseDelayJitterMs = v)));
        pf.Controls.Add(_protectionInventory);
        potBox.ContentPanel.Controls.Add(pf);

        var alertBox = Card("Oyuncu Saldırı Sesli Uyarısı (PvP)", 470, 315);
        var af = NewCardFlow();
        af.Controls.Add(StripRow(Check("Oyuncu saldırısında sesli uyar (Mob yoksay)", () => p.AlertOnPlayerAttack, v => p.AlertOnPlayerAttack = v)));

        _alertSoundPath.Text = p.PlayerAttackSoundPath;
        _alertSoundPath.TextChanged += (_, _) => { p.PlayerAttackSoundPath = _alertSoundPath.Text.Trim(); AutoSaveSettings(); };

        var browseSound = new SroButton { Text = "Gözat...", AutoSize = true };
        browseSound.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog
            {
                Filter = "Ses Dosyaları (*.wav;*.mp3)|*.wav;*.mp3|WAV|*.wav|MP3|*.mp3|Tüm Dosyalar|*.*",
            };
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _alertSoundPath.Text = dlg.FileName;
                p.PlayerAttackSoundPath = dlg.FileName;
                AutoSaveSettings();
            }
        };
        af.Controls.Add(Lbl("Ses dosyası (.wav / .mp3):"));
        af.Controls.Add(StripRow(_alertSoundPath, browseSound));

        int initVol = Math.Clamp(p.AlertVolumePercent, 0, 100);
        _alertVolumeTrack.Value = initVol;
        _alertVolumeLabel.Text = $"%{initVol}";
        _alertVolumeTrack.ValueChanged += (_, _) =>
        {
            _alertVolumeLabel.Text = $"%{_alertVolumeTrack.Value}";
            if (_suppressAutoSave) return;
            p.AlertVolumePercent = _alertVolumeTrack.Value;
            AutoSaveSettings();
        };

        var testSound = new SroButton { Text = "Sesi Test Et", AutoSize = true };
        testSound.Click += (_, _) =>
        {
            _soundPlayer.Play(p.PlayerAttackSoundPath, p.AlertVolumePercent);
            AppendLog($"Ses testi çalındı (seviye %{p.AlertVolumePercent}).");
        };

        af.Controls.Add(StripRow(Lbl("Ses Seviyesi:"), _alertVolumeTrack, _alertVolumeLabel));
        af.Controls.Add(Row(testSound));
        af.Controls.Add(new Label
        {
            AutoSize = true,
            ForeColor = DarkTheme.Muted,
            Text = "Dosya seçilmezse Windows sistem uyarı sesi çalar.\nParti içi buff/heal işlemleri uyarı tetiklemez.",
        });
        alertBox.ContentPanel.Controls.Add(af);

        // GM / GA / Event Erken Uyarı Radarı Kartı
        var gmBox = Card("GM / GA / Event Erken Uyarı Radarı (0x3015 / 0x3019)", 987, 275);
        var gmRow = new SroFlowPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = DarkTheme.Surface,
        };

        var gmLeft = new SroFlowPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = DarkTheme.Surface,
            Margin = new Padding(0, 0, 16, 0),
        };
        gmLeft.Controls.Add(StripRow(
            Check("GM / GA / Event / Admin / Support Radarını Aç", () => g.Enabled, v => g.Enabled = v)));
        gmLeft.Controls.Add(StripRow(
            Check("GM/Yetkili görünce Target Support'u otomatik durdur", () => g.StopTargetSupportOnGm, v => g.StopTargetSupportOnGm = v)));

        _gmSoundPath.Text = g.AlarmSoundPath;
        _gmSoundPath.TextChanged += (_, _) => { g.AlarmSoundPath = _gmSoundPath.Text.Trim(); AutoSaveSettings(); };

        var browseGmSound = new SroButton { Text = "Gözat...", AutoSize = true };
        browseGmSound.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog
            {
                Filter = "Ses Dosyaları (*.wav;*.mp3)|*.wav;*.mp3|WAV|*.wav|MP3|*.mp3|Tüm Dosyalar|*.*",
            };
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _gmSoundPath.Text = dlg.FileName;
                g.AlarmSoundPath = dlg.FileName;
                AutoSaveSettings();
            }
        };

        int initGmVol = Math.Clamp(g.AlarmVolumePercent, 0, 100);
        _gmVolumeTrack.Value = initGmVol;
        _gmVolumeLabel.Text = $"%{initGmVol}";
        _gmVolumeTrack.ValueChanged += (_, _) =>
        {
            _gmVolumeLabel.Text = $"%{_gmVolumeTrack.Value}";
            if (_suppressAutoSave) return;
            g.AlarmVolumePercent = _gmVolumeTrack.Value;
            AutoSaveSettings();
        };

        var testGmSound = new SroButton { Text = "Alarmı Test Et", AutoSize = true, AccentIndicator = DarkTheme.Danger };
        testGmSound.Click += (_, _) =>
        {
            string soundPath = !string.IsNullOrWhiteSpace(g.AlarmSoundPath) ? g.AlarmSoundPath : p.PlayerAttackSoundPath;
            _soundPlayer.Play(soundPath, g.AlarmVolumePercent);
            AppendLog("[ALARM] Alana Yetkili/GM girdi: [TEST_GM] (Alarm Testi)");
        };

        _gmWhitelistBox.Text = g.WhitelistCsv;
        _gmWhitelistBox.TextChanged += (_, _) => { g.WhitelistCsv = _gmWhitelistBox.Text.Trim(); AutoSaveSettings(); };

        gmLeft.Controls.Add(StripRow(Lbl("Alarm Sesi:"), _gmSoundPath, browseGmSound));
        gmLeft.Controls.Add(StripRow(Lbl("Ses:"), _gmVolumeTrack, _gmVolumeLabel, testGmSound));
        gmLeft.Controls.Add(StripRow(Lbl("Yoksayılacak İsimler (Whitelist):"), _gmWhitelistBox));

        var gmRight = new SroFlowPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = DarkTheme.Surface,
        };
        var addGmWatchBtn = new SroButton { Text = "Ekle", AutoSize = true };
        addGmWatchBtn.Click += (_, _) =>
        {
            string nick = _gmWatchInput.Text.Trim();
            if (nick.Length == 0) return;
            if (g.AddWatchName(nick))
            {
                RefreshGmWatchList();
                AutoSaveSettings();
                AppendLog($"GM/Yetkili izleme listesine eklendi: {nick}");
            }
            _gmWatchInput.Text = "";
        };
        var removeGmWatchBtn = new SroButton { Text = "Kaldır", AutoSize = true };
        removeGmWatchBtn.Click += (_, _) =>
        {
            if (_gmWatchList.SelectedItem is string sel && g.RemoveWatchName(sel))
            {
                RefreshGmWatchList();
                AutoSaveSettings();
                AppendLog($"GM/Yetkili izleme listesinden kaldırıldı: {sel}");
            }
        };

        gmRight.Controls.Add(new Label { Text = "GM/Yetkili İzleme Listesi (Elle Nick Ekle):", AutoSize = true, ForeColor = DarkTheme.GoldTitle, Font = DarkTheme.BoldFont });
        gmRight.Controls.Add(_gmWatchList);
        gmRight.Controls.Add(Row(_gmWatchInput, addGmWatchBtn, removeGmWatchBtn));

        gmRow.Controls.Add(gmLeft);
        gmRow.Controls.Add(gmRight);
        gmBox.ContentPanel.Controls.Add(gmRow);

        outer.Controls.Add(potBox);
        outer.Controls.Add(alertBox);
        outer.Controls.Add(gmBox);
        page.Controls.Add(outer);
        return page;
    }

    private void RefreshGmWatchList()
    {
        _gmWatchList.BeginUpdate();
        try
        {
            _gmWatchList.Items.Clear();
            foreach (var name in _settings.GmRadar.WatchList)
                _gmWatchList.Items.Add(name);
        }
        finally
        {
            _gmWatchList.EndUpdate();
        }
    }

    private void EnsureItemDatabaseLoaded(string clientPath)
    {
        string mediaPath = Path.Combine(Path.GetDirectoryName(clientPath) ?? "", "Media.pk2");
        if (_itemDb != null && string.Equals(_itemDbPath, mediaPath, StringComparison.OrdinalIgnoreCase))
            return;
        if (!File.Exists(mediaPath))
        {
            AppendLog($"Media.pk2 bulunamadı ({mediaPath}); envanter eşyaları ayrıştırılamayacak.");
            return;
        }

        try
        {
            _itemDb = ItemDatabase.LoadFromMediaPk2(mediaPath);
            _itemDbPath = mediaPath;
            var catalogRes = _itemDb.GetCatalogResSkills();
            _game.SetCatalogResSkills(catalogRes);
            AppendLog($"Media.pk2 yüklendi ({_itemDb.Count} eşya, {_itemDb.CharacterCount} karakter/mob, {_itemDb.ResSkillCount} Res skili, skilldata: {_itemDb.SkillFilesParsed}/{_itemDb.SkillFilesFound}).");
            if (_itemDb.ResSkillCount == 0 && _itemDb.SkillFilesFound > 0)
                AppendLog("Bilgi: Media.pk2 içindeki skilldata_*enc.txt şifreliyse, oyunda Godly Rebirth Art / Reverse Immolation skilini 1 kez kullandığınızda ID otomatik algılanıp listeye eklenir.");
        }
        catch (Exception ex)
        {
            AppendLog($"Media.pk2 okunamadı: {ex.Message}");
        }
    }

    private void RefreshProtectionInventory()
    {
        int hp = _game.CountConsumableSlots(ConsumableKind.HpPotion);
        int mp = _game.CountConsumableSlots(ConsumableKind.MpPotion);
        int vigor = _game.CountConsumableSlots(ConsumableKind.VigorPotion);
        int uni = _game.CountConsumableSlots(ConsumableKind.UniversalPill);
        int puri = _game.CountConsumableSlots(ConsumableKind.PurificationPill);
        int ret = _game.CountConsumableSlots(ConsumableKind.ReturnScroll);
        _protectionInventory.Text = $"Envanter (slot): HP:{hp} | MP:{mp} | Vigor:{vigor} | Uni:{uni} | Puri:{puri} | Return:{ret}";
    }

    // ---------------- Party & CMD + Otomatik Res Sekmesi ----------------
    private TabPage BuildPartyTab()
    {
        var c = _settings.PartyCommand;
        var page = new SroTabPage("Party & CMD");
        var flow = NewStoneFlow();

        _nearbyPlayersList.SelectedIndexChanged += (_, _) =>
        {
            if (_nearbyPlayersList.SelectedItem is string name) _commanderInput.Text = name;
        };
        _nearbyPlayersList.DoubleClick += (_, _) => AddCommanderFromName(_nearbyPlayersList.SelectedItem as string);

        _partyCmdList.SelectedIndexChanged += (_, _) =>
        {
            if (_partyCmdList.SelectedItem is string name) _commanderInput.Text = name;
        };
        _partyCmdList.DoubleClick += (_, _) => AddCommanderFromName(_partyCmdList.SelectedItem as string);

        var addBtn = new SroButton { Text = "Komutan Ekle", AutoSize = true };
        addBtn.Click += (_, _) => AddCommanderFromName(_commanderInput.Text);

        var removeBtn = new SroButton { Text = "Kaldır", AutoSize = true };
        removeBtn.Click += (_, _) =>
        {
            if (_commandersList.SelectedItem is string selected && c.RemoveCommander(selected))
            {
                RefreshCommandersList();
                AutoSaveSettings();
                AppendLog($"CMD komutanı kaldırıldı: {selected}");
            }
        };

        var traceBtn = new SroButton { Text = "Peşine Takıl (Trace)", AutoSize = true, AccentIndicator = DarkTheme.TabActiveTop };
        traceBtn.Click += (_, _) =>
        {
            string? selected = SelectedPartyOrNearbyPlayer();
            if (string.IsNullOrWhiteSpace(selected))
            {
                AppendLog("[Trace] Önce listeden veya Nick kutusundan bir oyuncu seç.");
                return;
            }
            _partyCommand.TracePlayerByName(selected);
        };

        var stopTraceBtn = new SroButton { Text = "Takibi Bırak", AutoSize = true, AccentIndicator = DarkTheme.Danger };
        stopTraceBtn.Click += (_, _) => _partyCommand.StopManualTrace();

        var cmdBox = Card("Party & Sohbet Komutları (CMD)", 980, 345);
        var cf = NewCardFlow();
        cf.Controls.Add(StripRow(
            Check("CMD sistemini aç (Genel, PM, Parti, Guild)", () => c.Enabled, v => c.Enabled = v),
            Lbl("Menzil (m):"), Number(() => c.MaxRange, 10, 5000, v => c.MaxRange = v)));

        cf.Controls.Add(StripRow(
            Check("trace", () => c.AllowTrace, v => c.AllowTrace = v),
            Check("move", () => c.AllowMove, v => c.AllowMove = v),
            Check("stop", () => c.AllowStop, v => c.AllowStop = v),
            Check("sit", () => c.AllowSit, v => c.AllowSit = v),
            Check("return (Return Scroll)", () => c.AllowReturn, v => c.AllowReturn = v)));

        cf.Controls.Add(Row(
            Column(_partyNearbyHeader, _nearbyPlayersList),
            Column("Parti Üyeleri:", _partyCmdList),
            Column("CMD Komutanları:", _commandersList)));

        cf.Controls.Add(StripRow(
            Lbl("Nick:"), _commanderInput, addBtn, removeBtn, traceBtn, stopTraceBtn));
        cmdBox.ContentPanel.Controls.Add(cf);

        var resBox = Card("Otomatik Res (Force / Cleric — Bot Aktifken)", 980, 100);
        var rf = NewCardFlow();
        _resSkillCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            if (_resSkillCombo.SelectedItem is ResSkillChoice choice)
            {
                c.SelectedResSkillId = choice.Skill.Id;
                AutoSaveSettings();
                AppendLog($"[Otomatik Res] Seçili Res skili: {choice.Label}");
            }
        };
        rf.Controls.Add(StripRow(
            Check("Otomatik Res (Parti Üyelerini Canlandır)", () => c.AutoResEnabled, v => c.AutoResEnabled = v),
            Lbl("Res Skili:"), _resSkillCombo,
            Lbl("Menzil (m):"), Number(() => c.ResRangeMeters, 5, 80, v => c.ResRangeMeters = v)));
        resBox.ContentPanel.Controls.Add(rf);

        flow.Controls.Add(cmdBox);
        flow.Controls.Add(resBox);
        page.Controls.Add(flow);
        return page;
    }

    private string? SelectedPartyOrNearbyPlayer()
    {
        if (!string.IsNullOrWhiteSpace(_commanderInput.Text))
            return _commanderInput.Text.Trim();
        if (_nearbyPlayersList.SelectedItem is string n) return n;
        if (_partyCmdList.SelectedItem is string p) return p;
        return null;
    }

    private sealed record ResSkillChoice(SkillInfo Skill, string Label)
    {
        public override string ToString() => Label;
    }

    private void RefreshResSkillsCombo()
    {
        var learned = _game.GetLearnedResSkillsSnapshot();
        var catalog = _game.GetCatalogResSkillsSnapshot();
        var choices = new List<ResSkillChoice>();
        var addedIds = new HashSet<uint>();

        foreach (var s in learned)
        {
            if (addedIds.Add(s.Id))
                choices.Add(new ResSkillChoice(s, $"[Açık] {s.DisplayName}"));
        }

        foreach (var s in catalog)
        {
            if (addedIds.Add(s.Id))
                choices.Add(new ResSkillChoice(s, $"[Sunucu] {s.DisplayName}"));
        }

        uint savedId = _settings.PartyCommand.SelectedResSkillId;
        if (savedId != 0 && addedIds.Add(savedId))
        {
            var savedSkill = new SkillInfo(savedId, $"RES_{savedId}", 4000, IsResSkill: true, IsGroupRes: false, LocalizedName: "Kayıtlı Res Skili");
            choices.Insert(0, new ResSkillChoice(savedSkill, $"[Kayıtlı] {savedSkill.DisplayName}"));
        }

        bool prevSuppress = _suppressAutoSave;
        _suppressAutoSave = true;
        try
        {
            _resSkillCombo.Items.Clear();
            if (choices.Count == 0)
            {
                _resSkillCombo.Items.Add("(Media.pk2 bekleniyor / Oyunda Res atınca algılanır)");
                _resSkillCombo.SelectedIndex = 0;
                return;
            }

            foreach (var item in choices)
                _resSkillCombo.Items.Add(item);

            int idx = choices.FindIndex(x => x.Skill.Id == savedId);
            if (idx < 0)
                idx = learned.Count > 0 ? learned.Count - 1 : 0;
            _resSkillCombo.SelectedIndex = idx;
        }
        finally
        {
            _suppressAutoSave = prevSuppress;
        }
    }

    private void AddCommanderFromName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        string trimmed = name.Trim();
        if (_settings.PartyCommand.AddCommander(trimmed))
        {
            RefreshCommandersList();
            AutoSaveSettings();
            AppendLog($"CMD komutanı eklendi: {trimmed}");
        }
        _commanderInput.Text = "";
    }

    private void RefreshNearbyPlayers()
    {
        var selectedCmd = _nearbyPlayersList.SelectedItem as string;
        var selectedTarget = _targetNearbyList.SelectedItem as string;
        var players = _game.GetPlayersSnapshot();

        string headerText = $"Çevredeki Oyuncular ({players.Count})";
        _partyNearbyHeader.Text = headerText;
        _targetNearbyHeader.Text = headerText;

        void Fill(ListBox lb, string? prev)
        {
            lb.BeginUpdate();
            try
            {
                lb.Items.Clear();
                foreach (var p in players)
                    lb.Items.Add(p.Name);
                if (prev != null && lb.Items.Contains(prev))
                    lb.SelectedItem = prev;
            }
            finally
            {
                lb.EndUpdate();
            }
        }

        Fill(_nearbyPlayersList, selectedCmd);
        Fill(_targetNearbyList, selectedTarget);
    }

    private void RefreshCommandersList()
    {
        _settings.PartyCommand.EnsureMigrated();
        _commandersList.BeginUpdate();
        try
        {
            _commandersList.Items.Clear();
            foreach (var cmd in _settings.PartyCommand.Commanders)
                _commandersList.Items.Add(cmd);
        }
        finally
        {
            _commandersList.EndUpdate();
        }
    }

    // ---------------- Target Support + Kısayol Sekmesi ----------------
    private TabPage BuildTargetSupportTab()
    {
        var t = _settings.TargetSupport;
        var page = new SroTabPage("Target Support");
        var flow = NewStoneFlow();

        _partyList.SelectedIndexChanged += (_, _) =>
        {
            if (_partyList.SelectedItem is string n) _targetMasterInput.Text = n;
        };
        _targetNearbyList.SelectedIndexChanged += (_, _) =>
        {
            if (_targetNearbyList.SelectedItem is string n) _targetMasterInput.Text = n;
        };

        var setPrimary = new SroButton { Text = "1. Master Yap", AutoSize = true };
        setPrimary.Click += (_, _) =>
        {
            string n = SelectedTargetCandidate();
            if (n == "") return;
            t.PrimaryMaster = n;
            RefreshTargetMasters();
            _targetSupport.RefreshMasterState();
            AutoSaveSettings();
        };
        var setBackup = new SroButton { Text = "2. (Yedek) Master Yap", AutoSize = true };
        setBackup.Click += (_, _) =>
        {
            string n = SelectedTargetCandidate();
            if (n == "") return;
            t.BackupMaster = n;
            RefreshTargetMasters();
            _targetSupport.RefreshMasterState();
            AutoSaveSettings();
        };
        var clear = new SroButton { Text = "Temizle", AutoSize = true };
        clear.Click += (_, _) =>
        {
            t.PrimaryMaster = "";
            t.BackupMaster = "";
            _targetMasterInput.Text = "";
            RefreshTargetMasters();
            _targetSupport.RefreshMasterState();
            AutoSaveSettings();
        };

        // Kısayol yakalama kutusu (klavye kombinasyonu + fare yan/orta tuşları)
        _hotkeyBox.Enter += (_, _) => _hotkeyBox.BackColor = Color.FromArgb(0x20, 0x35, 0x4A);
        _hotkeyBox.Leave += (_, _) => _hotkeyBox.BackColor = DarkTheme.Input;
        _hotkeyBox.KeyDown += (_, e) =>
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
            if (e.KeyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LControlKey or Keys.RControlKey or Keys.LShiftKey or Keys.RShiftKey or Keys.LMenu or Keys.RMenu)
                return;

            if (e.KeyCode == Keys.Escape)
            {
                SetTargetHotkey("");
                return;
            }

            string spec = FormatKeyEvent(e);
            if (GlobalHotkeyMonitor.TryParse(spec, out var parsed))
                SetTargetHotkey(parsed.DisplayText);
        };
        _hotkeyBox.MouseDown += (_, e) =>
        {
            _hotkeyBox.Focus();
            string? mouseKey = e.Button switch
            {
                MouseButtons.XButton1 => "XButton1",
                MouseButtons.XButton2 => "XButton2",
                MouseButtons.Middle => "MButton",
                _ => null,
            };
            if (mouseKey == null) return;

            var mods = Control.ModifierKeys;
            var parts = new List<string>(4);
            if ((mods & Keys.Control) != 0) parts.Add("Ctrl");
            if ((mods & Keys.Alt) != 0) parts.Add("Alt");
            if ((mods & Keys.Shift) != 0) parts.Add("Shift");
            parts.Add(mouseKey);
            SetTargetHotkey(string.Join("+", parts));
        };

        _hotkeyModeCombo.Items.Clear();
        _hotkeyModeCombo.Items.Add("Basılı Tut (Hold)");
        _hotkeyModeCombo.Items.Add("Aç / Kapa (Toggle)");
        _hotkeyModeCombo.Items.Add("Tek Basışta Kilitle (Press)");
        _hotkeyModeCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            t.HotkeyMode = _hotkeyModeCombo.SelectedIndex switch
            {
                1 => "Toggle",
                2 => "Press",
                _ => "Hold",
            };
            _targetSupport.NotifyHotkeyConfigChanged();
            AutoSaveSettings();
        };

        var clearHotkeyBtn = new SroButton { Text = "Tuşu Temizle", AutoSize = true };
        clearHotkeyBtn.Click += (_, _) => SetTargetHotkey("");

        RefreshHotkeyUi();

        var delayBox = Card("Hedefleme, mBot Gecikme & Kısayol Tuşu Ayarları", 980, 170);
        var df = NewCardFlow();
        _targetSupportEnabledCheck = Check("Target Support aç", () => t.Enabled, v => { t.Enabled = v; _targetSupport.RefreshMasterState(); });
        df.Controls.Add(StripRow(
            _targetSupportEnabledCheck,
            Check("Sadece Oyuncu Hedeflerini Al (Mob Yoksay)", () => t.PlayersOnly, v => t.PlayersOnly = v),
            Check("1. Master canlanınca geri dön", () => t.ReturnToPrimaryWhenAlive, v => { t.ReturnToPrimaryWhenAlive = v; _targetSupport.RefreshMasterState(); })));
        df.Controls.Add(StripRow(
            Lbl("Hedef Alma Gecikmesi Min (ms):"), Number(() => t.MinDelayMs, 0, 5000, v => t.MinDelayMs = v),
            Lbl("Max (ms):"), Number(() => t.MaxDelayMs, 0, 5000, v => t.MaxDelayMs = v),
            Lbl("Değiştirme Soğuma (ms):"), Number(() => t.SwitchCooldownMs, 0, 10000, v => t.SwitchCooldownMs = v),
            Lbl("Menzil (m):"), Number(() => t.MaxRangeMeters, 5, 150, v => t.MaxRangeMeters = v)));
        df.Controls.Add(StripRow(
            Lbl("Kısayol Tuşu / Kombinasyon:"),
            _hotkeyBox,
            clearHotkeyBtn,
            Lbl("Mod:"),
            _hotkeyModeCombo));
        delayBox.ContentPanel.Controls.Add(df);

        var masterBox = Card("Target Master Seçimi & Canlı Durum", 980, 275);
        var mf = NewCardFlow();
        var masterControls = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = DarkTheme.Surface,
            Padding = new Padding(10, 12, 0, 0),
        };
        masterControls.Controls.Add(StripRow(_primaryLabel));
        masterControls.Controls.Add(StripRow(_backupLabel));
        masterControls.Controls.Add(StripRow(Lbl("Elle Nick:"), _targetMasterInput));
        masterControls.Controls.Add(Row(setPrimary, setBackup, clear));
        masterControls.Controls.Add(_activeMasterLabel);
        masterControls.Controls.Add(_lastTargetLabel);
        masterControls.Controls.Add(_hotkeyStatusLabel);

        mf.Controls.Add(Row(
            Column("Parti Üyeleri:", _partyList),
            Column(_targetNearbyHeader, _targetNearbyList),
            masterControls));
        masterBox.ContentPanel.Controls.Add(mf);

        flow.Controls.Add(delayBox);
        flow.Controls.Add(masterBox);
        page.Controls.Add(flow);
        return page;
    }

    private void SetTargetHotkey(string spec)
    {
        _settings.TargetSupport.Hotkey = spec;
        RefreshHotkeyUi();
        _targetSupport.NotifyHotkeyConfigChanged();
        AutoSaveSettings();
        AppendLog(string.IsNullOrEmpty(spec)
            ? "[TargetSupport] Kısayol tuşu temizlendi (sürekli otomatik mod)."
            : $"[TargetSupport] Kısayol tuşu atandı: {spec} (Mod: {_settings.TargetSupport.HotkeyMode})");
    }

    private void RefreshHotkeyUi()
    {
        var t = _settings.TargetSupport;
        _hotkeyBox.Text = string.IsNullOrWhiteSpace(t.Hotkey) ? "(Tuş Atamak İçin Tıkla)" : t.Hotkey;
        string mode = (t.HotkeyMode ?? "Hold").Trim();
        int idx = mode.Equals("Toggle", StringComparison.OrdinalIgnoreCase) ? 1
                : mode.Equals("Press", StringComparison.OrdinalIgnoreCase) ? 2
                : 0;
        if (_hotkeyModeCombo.Items.Count > idx)
            _hotkeyModeCombo.SelectedIndex = idx;
    }

    private static string FormatKeyEvent(KeyEventArgs e)
    {
        var parts = new List<string>(4);
        if (e.Control) parts.Add("Ctrl");
        if (e.Alt) parts.Add("Alt");
        if (e.Shift) parts.Add("Shift");

        string keyName = e.KeyCode switch
        {
            >= Keys.D0 and <= Keys.D9 => ((char)('0' + (e.KeyCode - Keys.D0))).ToString(),
            _ => e.KeyCode.ToString(),
        };
        parts.Add(keyName);
        return string.Join("+", parts);
    }

    private string SelectedTargetCandidate()
    {
        if (!string.IsNullOrWhiteSpace(_targetMasterInput.Text))
            return _targetMasterInput.Text.Trim();
        if (_partyList.SelectedItem is string p) return p;
        if (_targetNearbyList.SelectedItem is string n) return n;
        return "";
    }

    private void RefreshTargetSupportStatus(TargetSupportStatus status)
    {
        string masterText = string.IsNullOrEmpty(status.ActiveMasterName) ? "-" : status.ActiveMasterName;
        _activeMasterLabel.Text = $"Aktif Master: {masterText} ({status.MasterStatusText})";
        _activeMasterLabel.ForeColor = status.UsingBackup
            ? DarkTheme.Warning
            : status.MasterStatusText.StartsWith("CANLI", StringComparison.Ordinal)
                ? DarkTheme.Success
                : DarkTheme.Danger;

        _lastTargetLabel.Text = status.LastTargetName == "-"
            ? "Son Hedef: -"
            : $"Son Hedef: {status.LastTargetName} ({status.LastTargetKind})";

        if (!string.IsNullOrEmpty(status.HotkeyStateText))
            _hotkeyStatusLabel.Text = status.HotkeyStateText;
    }

    private void RefreshParty()
    {
        var members = _game.GetPartySnapshot();

        void Fill(ListBox lb)
        {
            lb.BeginUpdate();
            try
            {
                lb.Items.Clear();
                foreach (var m in members)
                    lb.Items.Add(m.Name);
            }
            finally
            {
                lb.EndUpdate();
            }
        }

        Fill(_partyList);
        Fill(_partyCmdList);
    }

    private void RefreshTargetMasters()
    {
        var t = _settings.TargetSupport;
        _primaryLabel.Text = $"1. Master: {(t.PrimaryMaster == "" ? "-" : t.PrimaryMaster)}";
        _backupLabel.Text = $"2. (Yedek) Master: {(t.BackupMaster == "" ? "-" : t.BackupMaster)}";
    }

    // ---------------- Yardımcılar ----------------
    private void RunOnUi(Action action)
    {
        if (IsDisposed) return;
        if (InvokeRequired) BeginInvoke(action);
        else action();
    }

    private static Label Lbl(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = DarkTheme.Text,
        Margin = new Padding(4, 6, 3, 0),
    };

    private static SroGroupBox Card(string title, int width, int height) => new(title, width, height);

    private static FlowLayoutPanel NewStoneFlow() => new SroFlowPanel
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        Padding = new Padding(4),
        AutoScroll = true,
        BackColor = DarkTheme.Bg,
    };

    private static FlowLayoutPanel NewStoneWrapFlow() => new SroFlowPanel
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.LeftToRight,
        WrapContents = true,
        Padding = new Padding(4),
        AutoScroll = true,
        BackColor = DarkTheme.Bg,
    };

    private static FlowLayoutPanel NewCardFlow() => new SroFlowPanel
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        Padding = new Padding(4),
        AutoScroll = true,
        BackColor = DarkTheme.Surface,
    };

    private static FlowLayoutPanel Column(string header, Control control) =>
        Column(new Label { Text = header, AutoSize = true, ForeColor = DarkTheme.GoldTitle, Font = DarkTheme.BoldFont }, control);

    private static FlowLayoutPanel Column(Label headerLabel, Control control)
    {
        var col = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Margin = new Padding(0, 0, 10, 0),
            BackColor = Color.Transparent,
        };
        col.Controls.Add(headerLabel);
        col.Controls.Add(control);
        return col;
    }

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 2, 0, 4),
        };
        row.Controls.AddRange(controls);
        return row;
    }

    private static SroSettingStrip StripRow(params Control[] controls)
    {
        var strip = new SroSettingStrip();
        strip.Controls.AddRange(controls);
        return strip;
    }

    private SroCheckBox Check(string text, Func<bool> getter, Action<bool> setter)
    {
        var cb = new SroCheckBox { Text = text, Checked = getter() };
        cb.CheckedChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setter(cb.Checked);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => cb.Checked = getter());
        return cb;
    }

    private NumericUpDown Number(Func<int> getter, int min, int max, Action<int> setter)
    {
        var n = new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(getter(), min, max),
            Width = 72,
            Margin = new Padding(2, 3, 6, 3),
        };
        n.ValueChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setter((int)n.Value);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => n.Value = Math.Clamp(getter(), min, max));
        return n;
    }
}
