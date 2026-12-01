using System.Reflection;
using NetBot.Core.Config;
using NetBot.Core.Game;
using NetBot.Core.Launch;
using NetBot.Core.Network;

namespace NetBot.App;

/// <summary>
/// phBot düzeni: Sol ikonlu dikey menü + sağ içerik paneli + alt sabit log ve aksiyon butonları.
/// Sayfa kurucuları <c>MainForm.Pages.cs</c> içindedir.
/// </summary>
public sealed partial class MainForm : Form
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
    private string _connectionText = "Bekliyor";
    private volatile bool _entitiesDirty = true;
    private volatile bool _inventoryDirty = true;
    private volatile bool _skillsDirty = true;

    // Sistem tepsisi: gizli durum yalnızca tepsiden "Botu Göster" / çift tıkla kaldırılır.
    private readonly NotifyIcon _trayIcon;
    private readonly ToolStripMenuItem _trayToggleBot = new("Botu Gizle");
    private readonly ToolStripMenuItem _trayToggleClient = new("Client'ı Gizle");
    private bool _isBotHidden;

    // Düzen
    private readonly SroNavList _nav = new() { Dock = DockStyle.Fill };
    private readonly Panel _contentHost = new() { Dock = DockStyle.Fill, BackColor = DarkTheme.Bg, Padding = new Padding(6, 6, 4, 4) };

    // Alt sabit alan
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
    private readonly SroButton _clientStartButton = NewActionButton("Client Başlat", DarkTheme.TabActiveTop);
    private readonly SroButton _botStartButton = NewActionButton("Botu Başlat", DarkTheme.Success);
    private readonly SroButton _clientKillButton = NewActionButton("Client Kapat", null);
    private readonly SroButton _botStopButton = NewActionButton("Botu Durdur", DarkTheme.Danger);
    private readonly SroButton _clientHideButton = NewActionButton("Client Gizle", null);
    private readonly SroButton _townButton = NewActionButton("Şehre Dön", DarkTheme.Warning);
    private readonly SroButton _saveSettingsButton = NewActionButton("Ayarları Kaydet", null);
    private readonly Label _botStatusLabel = new()
    {
        AutoSize = false,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleCenter,
        Text = "Bot: Durduruldu",
        ForeColor = DarkTheme.Danger,
        Font = DarkTheme.BoldFont,
    };

    public MainForm()
    {
        SuspendLayout();
        DoubleBuffered = true;
        Text = AppTitle;
        MinimumSize = new Size(1000, 720);
        ClientSize = new Size(1090, 780);
        BackColor = DarkTheme.Bg;
        ForeColor = DarkTheme.Text;
        Font = DarkTheme.UiFont;
        StartPosition = FormStartPosition.CenterScreen;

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
            DarkTheme.ApplyRecursive(this);
            FitCards(_contentHost);
            DarkTheme.EnableDoubleBufferRecursive(this);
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
        RefreshTargetMobList();
        RefreshSkillLists();
        RefreshPotCombos();
        RefreshTargetSupportStatus(_targetSupport.CurrentStatus);
        RefreshBotControls(_engine.IsRunning);
        RefreshCharacter();
    }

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
        DarkTheme.ApplyDarkTitleBar(Handle);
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

    // ---------------- Düzen: Sol menü + içerik + alt alan ----------------
    private void BuildLayout()
    {
        var pages = new List<NavItem>
        {
            new("", "İstatistikler & Durum", BuildStatsPage()),
            new("", "Silkroad Bağlantısı", BuildConnectionPage()),
            new("", "Koruma", BuildProtectionPage()),
            new("", "Kasılma & Saldırı", BuildAttackPage()),
            new("", "Toplama Filtresi", BuildPickupPage()),
            new("", "Parti & CMD", BuildPartyPage()),
            new("", "Target Support", BuildTargetSupportPage()),
            new("", "Ses & Uyarılar", BuildSoundPage()),
            new("", "Ekstra (Kale & Unique)", BuildExtraPage()),
        };

        foreach (var item in pages)
        {
            item.Page.Dock = DockStyle.Fill;
            item.Page.Visible = false;
            _contentHost.Controls.Add(item.Page);
            _nav.Items.Add(item);
        }

        _nav.SelectedIndexChanged += (_, _) =>
        {
            if (_nav.SelectedItem is not NavItem sel) return;
            _contentHost.SuspendLayout();
            foreach (var item in pages)
                item.Page.Visible = ReferenceEquals(item, sel);
            sel.Page.BringToFront();
            _contentHost.ResumeLayout(true);
        };
        int startPage = 0;
        var args = Environment.GetCommandLineArgs();
        int pageArg = Array.IndexOf(args, "--page");
        if (pageArg >= 0 && pageArg + 1 < args.Length && int.TryParse(args[pageArg + 1], out int pg))
            startPage = Math.Clamp(pg, 0, pages.Count - 1);
        _nav.SelectedIndex = startPage;

        var navWrap = new Panel
        {
            Dock = DockStyle.Left,
            Width = 205,
            BackColor = DarkTheme.Surface,
            Padding = new Padding(1),
        };
        navWrap.Paint += (_, e) =>
        {
            using var pen = new Pen(DarkTheme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, navWrap.Width - 1, navWrap.Height - 1);
        };
        navWrap.Controls.Add(_nav);

        var mid = new Panel { Dock = DockStyle.Fill, BackColor = DarkTheme.Bg, Padding = new Padding(6, 6, 6, 0) };
        mid.Controls.Add(_contentHost);
        mid.Controls.Add(navWrap);

        Controls.Add(mid);
        Controls.Add(BuildBottomArea());
    }

    private static SroButton NewActionButton(string text, Color? accent) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        Margin = new Padding(3),
        AccentIndicator = accent,
    };

    private Control BuildBottomArea()
    {
        var bottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 186,
            BackColor = DarkTheme.Bg,
            Padding = new Padding(6, 6, 6, 6),
        };

        var logWrap = new Panel { Dock = DockStyle.Fill, BackColor = DarkTheme.Surface, Padding = new Padding(4) };
        logWrap.Paint += (_, e) =>
        {
            using var pen = new Pen(DarkTheme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, logWrap.Width - 1, logWrap.Height - 1);
        };
        logWrap.Controls.Add(_log);

        var buttons = new TableLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 270,
            ColumnCount = 2,
            RowCount = 5,
            BackColor = DarkTheme.Bg,
            Padding = new Padding(8, 0, 0, 0),
        };
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (int i = 0; i < 5; i++)
            buttons.RowStyles.Add(new RowStyle(SizeType.Percent, 20));

        buttons.Controls.Add(_clientStartButton, 0, 0);
        buttons.Controls.Add(_botStartButton, 1, 0);
        buttons.Controls.Add(_clientKillButton, 0, 1);
        buttons.Controls.Add(_botStopButton, 1, 1);
        buttons.Controls.Add(_clientHideButton, 0, 2);
        buttons.Controls.Add(_townButton, 1, 2);
        buttons.Controls.Add(_saveSettingsButton, 0, 3);
        buttons.SetColumnSpan(_saveSettingsButton, 2);
        buttons.Controls.Add(_botStatusLabel, 0, 4);
        buttons.SetColumnSpan(_botStatusLabel, 2);

        _clientStartButton.Click += (_, _) => StartBot();
        _botStartButton.Click += (_, _) => _engine.StartAutomation();
        _botStopButton.Click += (_, _) => _engine.StopAutomation();
        _clientKillButton.Click += (_, _) =>
        {
            if (MessageBox.Show(this, "sro_client.exe kapatılsın mı?", AppTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                _clientWindow.Kill(AppendLog);
        };
        _clientHideButton.Click += (_, _) => ToggleClientVisibility();
        _townButton.Click += (_, _) =>
        {
            if (_proxy?.Agent == null) { AppendLog("[Şehir] Oyuna bağlı değil."); return; }
            _townLoop.UseReturnScroll();
        };
        _saveSettingsButton.Click += (_, _) => SaveSettings(manual: true);

        bottom.Controls.Add(logWrap);
        bottom.Controls.Add(buttons);
        return bottom;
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
        _trayToggleBot.Click += (_, _) => { if (_isBotHidden) ShowBotWindow(); else HideBotWindow(); };
        _trayToggleClient.Click += (_, _) => ToggleClientVisibility();
        var exitItem = new ToolStripMenuItem("Çıkış");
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
        _trayToggleBot.Text = "Botu Göster";
        _trayToggleBot.Checked = true;
        Hide();
    }

    private void ShowBotWindow()
    {
        _isBotHidden = false;
        _trayToggleBot.Text = "Botu Gizle";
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
        _trayToggleClient.Text = hidden ? "Client'ı Göster" : "Client'ı Gizle";
        _clientHideButton.Text = hidden ? "Client Göster" : "Client Gizle";
    }

    private void RefreshBotControls(bool running)
    {
        _botStartButton.Enabled = !running;
        _botStopButton.Enabled = running;
        _botStatusLabel.Text = running ? "Bot: Çalışıyor" : "Bot: Durduruldu";
        _botStatusLabel.ForeColor = running ? DarkTheme.Success : DarkTheme.Danger;
        if (running && _botStartedAt == null) _botStartedAt = DateTime.Now;
        if (!running) _botStartedAt = null;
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
            AppendLog("[ALARM] GM/Yetkili algılandığı için Target Support otomatik durduruldu!");
    }

    // ---------------- Bağlantı / Client ----------------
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
        bool exitRequested = false;
        agentHandler.LogoutRequested += mode =>
        {
            exitRequested = mode == 1;
            AppendLog(mode == 1 ? "Oyundan çıkış istendi." : "Karakter seçimine dönülüyor.");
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
            RunOnUi(() => SetConnectionStatus("Oyuna bağlanıyor", DarkTheme.Warning));
        };
        _proxy.AgentDisconnected += () =>
        {
            _game.InGame = false;
            _inGameSince = null;
            _engine.OnAgentDisconnected();
            _protection.ResetCooldowns();
            _gmRadar.ResetCooldowns();
            agentHandler.Reset();
            RunOnUi(() => SetConnectionStatus("Bağlantı kesildi", DarkTheme.Danger));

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
                        AppendLog("Client oyundan çıkışta takılı kaldı; otomatik kapatılıyor.");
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
                SetConnectionStatus("Hata", DarkTheme.Danger);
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
                SetConnectionStatus("Hata", DarkTheme.Danger);
                return;
            }
        }

        SetConnectionStatus("Client açılıyor", DarkTheme.Warning);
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
                    _clientHideButton.Text = "Client Gizle";
                });
                _portMonitor?.StartPidMonitor(pid);
                AppendLog($"Client açıldı (pid {pid}). Oyunda ID/PW ile giriş yap.");
                RunOnUi(() => SetConnectionStatus("Client açık, giriş bekleniyor", DarkTheme.Warning));
            }
            catch (Exception ex)
            {
                AppendLog($"Client başlatılamadı: {ex.Message}");
                RunOnUi(() => SetConnectionStatus("Hata", DarkTheme.Danger));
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
        _status.Text = $"Durum: {text}";
        _status.ForeColor = color;
        _statConnection.Text = text;
        _statConnection.ForeColor = color;
        UpdateTitle();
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
        bool isNetAudit = message.StartsWith("[AĞ DENETİMİ]", StringComparison.Ordinal);
        bool isWarning = !isAlarm && (message.Contains("[Uyarı]", StringComparison.OrdinalIgnoreCase) ||
                                      message.StartsWith("Uyarı:", StringComparison.OrdinalIgnoreCase));

        string line = $"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}";
        _log.SelectionStart = _log.TextLength;
        _log.SelectionLength = 0;
        _log.SelectionColor = isNetAudit ? Color.FromArgb(0xFF, 0x8C, 0x1A)
            : isAlarm ? DarkTheme.AlarmRed : (isWarning ? DarkTheme.Warning : DarkTheme.Text);
        _log.SelectionFont = isAlarm || isNetAudit ? DarkTheme.MonoBoldFont : DarkTheme.MonoFont;
        _log.AppendText(line);
        _log.SelectionColor = DarkTheme.Text;
        _log.SelectionFont = DarkTheme.MonoFont;
        _log.ScrollToCaret();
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

        if (_game.InGame && _connectionText != "Oyunda (Bağlı)")
            SetConnectionStatus("Oyunda (Bağlı)", DarkTheme.Success);
        if (_game.InGame && _inGameSince == null)
            _inGameSince = DateTime.Now;

        _statNick.Text = string.IsNullOrEmpty(me.Name) ? "-" : me.Name;
        _statLevel.Text = me.Level == 0 ? "-" : me.Level.ToString();
        _statSp.Text = me.SkillPoints.ToString("N0");
        _statGold.Text = me.Gold.ToString("N0");
        _statKills.Text = _game.KilledMobCount.ToString("N0");
        _hpBar.OverlayText = $"HP: {me.Hp:N0} / {me.MaxHp:N0} (%{me.HpPercent})";
        _hpBar.Value = Math.Clamp(me.HpPercent, 0, 100);
        _mpBar.OverlayText = $"MP: {me.Mp:N0} / {me.MaxMp:N0} (%{me.MpPercent})";
        _mpBar.Value = Math.Clamp(me.MpPercent, 0, 100);
        _zerkBar.OverlayText = $"Berserk: {me.Berserk} / 5";
        _zerkBar.Value = Math.Clamp(me.Berserk * 20, 0, 100);
        _badStatusLabel.Text = me.HasBadStatus ? $"Debuff (0x{me.BadStatus:X})" : "Temiz";
        _badStatusLabel.ForeColor = me.HasBadStatus ? DarkTheme.Warning : DarkTheme.Muted;
        UpdateTitle();
    }

    private void RefreshStatsDynamic()
    {
        var pos = _game.Me.Position;
        if (pos.IsValid)
        {
            var w = pos.ToWorld();
            _statPos.Text = $"X: {w.X:0}  Y: {w.Y:0}  (Bölge {pos.XSector},{pos.YSector})";
        }
        else
        {
            _statPos.Text = "- (karakter hareket edince güncellenir)";
        }

        _statKills.Text = _game.KilledMobCount.ToString("N0");
        static string Fmt(DateTime? since)
        {
            if (since is not { } s) return "00:00:00";
            var span = DateTime.Now - s;
            return $"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}";
        }
        _statUptime.Text = Fmt(_botStartedAt);
        bool clientAlive = _clientWindow.IsClientRunning();
        if (!clientAlive) _clientStartedAt = null;
        _statClientUptime.Text = clientAlive ? Fmt(_clientStartedAt) : "Kapalı";
        _statInGame.Text = _game.InGame ? Fmt(_inGameSince) : "-";
        _statBotState.Text = _engine.IsRunning ? (_townLoop.IsBusy ? "Şehir döngüsünde" : "Çalışıyor") : "Durduruldu";
        _statBotState.ForeColor = _engine.IsRunning ? DarkTheme.Success : DarkTheme.Danger;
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

            RefreshHotkeyUi();
            RefreshGmWatchList();
            RefreshCommandersList();
            RefreshResSkillsCombo();
            RefreshTargetMasters();
            RefreshTargetMobList();
            RefreshSkillLists();
            RefreshPotCombos();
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
            AppendLog($"Media.pk2 yüklendi ({_itemDb.Count} eşya, {_itemDb.CharacterCount} karakter/mob, {_itemDb.SkillCount} skill, {_itemDb.ResSkillCount} Res skili, skilldata: {_itemDb.SkillFilesParsed}/{_itemDb.SkillFilesFound}).");
            if (_itemDb.TryGetResSkill(8383, out var godly))
                AppendLog($"Şifreli skilldata_*enc.txt çözüldü: {godly.DisplayName} tanındı.");
        }
        catch (Exception ex)
        {
            AppendLog($"Media.pk2 okunamadı: {ex.Message}");
        }
    }

    /// <summary>Fake Game Console ayarını Media.pk2'ye uygular (client kapalıyken).</summary>
    private bool ApplyFakeConsoleSetting(string clientPath, bool quietIfUnchanged)
    {
        string mediaPath = Path.Combine(Path.GetDirectoryName(clientPath) ?? "", "Media.pk2");
        if (!File.Exists(mediaPath))
        {
            AppendLog($"[Fake Console] Media.pk2 bulunamadı: {mediaPath}");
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
                    AppendLog($"[Fake Console] Zaten {(want ? "açık" : "kapalı")}.");
                return true;
            }
            if (_clientWindow.IsClientRunning())
            {
                AppendLog("[Fake Console] Client açık: değişiklik client kapanınca, bir sonraki Client Başlat'ta uygulanacak.");
                return false;
            }
            string backupDir = Path.Combine(AppContext.BaseDirectory, "backup");
            return FakeConsolePatcher.SetEnabled(mediaPath, want, backupDir, AppendLog);
        }
        catch (Exception ex)
        {
            AppendLog($"[Fake Console] Hata: {ex.Message}");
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
