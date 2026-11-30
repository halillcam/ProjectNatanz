using NetBot.Core.Config;
using NetBot.Core.Game;
using NetBot.Core.Launch;
using NetBot.Core.Network;

namespace NetBot.App;

public sealed class MainForm : Form
{
    private const string SettingsFile = "settings.json";
    private const string AppTitle = "Yardımcı Araç";

    private readonly BotSettings _settings = BotSettings.Load(SettingsFile);
    private readonly GameState _game = new();
    private readonly BotEngine _engine = new();
    private readonly AlertSoundPlayer _soundPlayer = new();
    private readonly ProtectionController _protection;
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

    // Sistem tepsisi
    private readonly NotifyIcon _trayIcon;
    private readonly ToolStripMenuItem _trayToggleBot = new("Botu Gizle");
    private readonly ToolStripMenuItem _trayToggleClient = new("Client'ı Gizle");

    // Sabit üst kontrol barı
    private readonly Button _saveSettingsButton = new() { Text = "Ayarları Kaydet", AutoSize = true };
    private readonly Button _botStartButton = new() { Text = "Botu Başlat", AutoSize = true };
    private readonly Button _botStopButton = new() { Text = "Botu Durdur", AutoSize = true, Enabled = false };
    private readonly Label _botStatusLabel = new()
    {
        AutoSize = true,
        Text = "Bot: Durduruldu",
        ForeColor = DarkTheme.Danger,
        Font = DarkTheme.BoldFont,
        Margin = new Padding(14, 7, 6, 0),
    };

    // Giriş
    private readonly TextBox _clientPath = new() { Width = 330 };
    private readonly TextBox _clientArgs = new() { Width = 110 };
    private readonly TextBox _gatewayHost = new() { Width = 145 };
    private readonly TextBox _gatewayDomain = new() { Width = 220 };
    private readonly TextBox _portProxyListen = new() { Width = 125 };
    private readonly Button _startButton = new() { Text = "Oyunu Başlat / Bağlan", AutoSize = true };
    private readonly TextBox _log = new()
    {
        Dock = DockStyle.Bottom,
        Height = 145,
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
    };
    private readonly Label _status = new() { AutoSize = true, Text = "Durum: Bekliyor", Font = DarkTheme.BoldFont };
    private readonly Label _nick = new() { AutoSize = true, Text = "Nick: -", Font = DarkTheme.BoldFont };
    private readonly Label _level = new() { AutoSize = true, Text = "Level: -" };
    private readonly DarkBar _hpBar = new() { Width = 340, Height = 24, FillColor = DarkTheme.HpFill, OverlayText = "HP: -" };
    private readonly DarkBar _mpBar = new() { Width = 340, Height = 24, FillColor = DarkTheme.MpFill, OverlayText = "MP: -" };
    private readonly Label _badStatusLabel = new() { AutoSize = true, Text = "Durum Efekti: Temiz", ForeColor = DarkTheme.Muted };

    // Koruma
    private readonly Label _protectionInventory = new()
    {
        AutoSize = true,
        ForeColor = DarkTheme.Muted,
        Text = "Envanter: Henüz yüklenmedi",
    };
    private readonly TextBox _alertSoundPath = new() { Width = 280 };
    private readonly TrackBar _alertVolumeTrack = new()
    {
        Minimum = 0,
        Maximum = 100,
        TickFrequency = 10,
        Width = 220,
        AutoSize = false,
        Height = 32,
    };
    private readonly Label _alertVolumeLabel = new() { AutoSize = true, Text = "%80" };

    // Party & CMD + Otomatik Res
    private readonly ListBox _nearbyPlayersList = new() { Width = 245, Height = 195 };
    private readonly ListBox _partyCmdList = new() { Width = 245, Height = 195 };
    private readonly ListBox _commandersList = new() { Width = 245, Height = 195 };
    private readonly TextBox _commanderInput = new() { Width = 220 };
    private readonly ComboBox _resSkillCombo = new() { Width = 310, DropDownStyle = ComboBoxStyle.DropDownList };

    // Target support
    private readonly ListBox _partyList = new() { Width = 240, Height = 185 };
    private readonly ListBox _targetNearbyList = new() { Width = 240, Height = 185 };
    private readonly TextBox _targetMasterInput = new() { Width = 220 };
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

    public MainForm()
    {
        Text = AppTitle;
        MinimumSize = new Size(980, 720);
        ClientSize = new Size(980, 720);
        BackColor = DarkTheme.Bg;
        ForeColor = DarkTheme.Text;
        Font = DarkTheme.UiFont;

        _protection = new ProtectionController(_game, _settings.Protection, () => _proxy, _soundPlayer, AppendLog);
        _partyCommand = new PartyCommandController(_game, _settings.PartyCommand, () => _proxy, AppendLog);
        _autoRes = new AutoResController(_game, _settings.PartyCommand, () => _proxy, AppendLog);
        _targetSupport = new TargetSupportController(_game, _settings.TargetSupport, () => _proxy, AppendLog);
        _targetSupport.StatusChanged += s => RunOnUi(() => RefreshTargetSupportStatus(s));

        _engine.Log += AppendLog;
        _engine.RunningChanged += running => RunOnUi(() => RefreshBotControls(running));
        _engine.RegisterModule(_protection);
        _engine.RegisterModule(_partyCommand);
        _engine.RegisterModule(_autoRes);
        _engine.RegisterModule(_targetSupport);

        _trayIcon = BuildTrayIcon();

        _suppressAutoSave = true;
        try
        {
            var tabs = new DarkTabControl { Dock = DockStyle.Fill };
            tabs.TabPages.Add(BuildLoginTab());
            tabs.TabPages.Add(BuildProtectionTab());
            tabs.TabPages.Add(BuildPartyTab());
            tabs.TabPages.Add(BuildTargetSupportTab());

            Controls.Add(tabs);
            Controls.Add(BuildTopControlBar());
            Controls.Add(_log);

            DarkTheme.ApplyRecursive(this);
            DarkTheme.StyleButton(_botStartButton, DarkTheme.SuccessBtn);
            DarkTheme.StyleButton(_botStopButton, DarkTheme.DangerBtn);
            DarkTheme.StyleButton(_startButton, DarkTheme.AccentDark);
        }
        finally
        {
            _suppressAutoSave = false;
        }

        _game.CharacterChanged += () => RunOnUi(RefreshCharacter);
        _game.InventoryChanged += () => RunOnUi(RefreshProtectionInventory);
        _game.SkillsChanged += () => RunOnUi(RefreshResSkillsCombo);
        _game.EntitiesChanged += () => RunOnUi(RefreshNearbyPlayers);
        _game.PartyChanged += () => RunOnUi(RefreshParty);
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
            _engine.Dispose();
            _soundPlayer.Dispose();
            _portMonitor?.Dispose();
            _hostsRedirect?.Dispose();
            _portProxy?.Dispose();
            _proxy?.Dispose();
        };

        RefreshCommandersList();
        RefreshResSkillsCombo();
        RefreshTargetMasters();
        RefreshTargetSupportStatus(_targetSupport.CurrentStatus);
        RefreshBotControls(_engine.IsRunning);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        DarkTheme.ApplyDarkTitleBar(Handle);
    }

    // ---------------- Sistem Tepsisi ----------------
    private NotifyIcon BuildTrayIcon()
    {
        var menu = new ContextMenuStrip
        {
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
            Icon = Icon ?? SystemIcons.Application,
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
            _trayToggleBot.Text = "Botu Göster";
        }
        else
        {
            ShowInTaskbar = true;
            Show();
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
            Activate();
            _trayToggleBot.Text = "Botu Gizle";
        }
    }

    private void ToggleClientVisibility()
    {
        bool hidden = _clientWindow.Toggle(AppendLog);
        _trayToggleClient.Text = hidden ? "Client'ı Göster" : "Client'ı Gizle";
    }

    // ---------------- Sabit Üst Kontrol Barı ----------------
    private Control BuildTopControlBar()
    {
        var bar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 48,
            BackColor = DarkTheme.Surface,
            Padding = new Padding(10, 8, 10, 6),
        };

        var row = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = DarkTheme.Surface,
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

    private void RefreshBotControls(bool running)
    {
        _botStartButton.Enabled = !running;
        _botStopButton.Enabled = running;
        _botStatusLabel.Text = running ? "Bot: Çalışıyor" : "Bot: Durduruldu";
        _botStatusLabel.ForeColor = running ? DarkTheme.Success : DarkTheme.Danger;
    }

    // ---------------- Giriş ----------------
    private TabPage BuildLoginTab()
    {
        var page = new TabPage("Giriş") { Padding = new Padding(12) };
        var outer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoScroll = true,
            BackColor = DarkTheme.Bg,
        };

        var l = _settings.Login;
        _clientPath.Text = l.ClientPath;
        _clientPath.TextChanged += (_, _) => { l.ClientPath = _clientPath.Text.Trim(); AutoSaveSettings(); };
        var browse = new Button { Text = "Seç...", AutoSize = true };
        browse.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "sro_client.exe|sro_client.exe|Exe|*.exe" };
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _clientPath.Text = dlg.FileName;
                l.ClientPath = dlg.FileName;
                AutoSaveSettings();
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

        var connBox = Card("Client & Proxy Bağlantısı", 520, 320);
        var cf = NewCardFlow();
        cf.Controls.Add(Row(Lbl("SRO Client:"), _clientPath, browse));
        cf.Controls.Add(Row(
            Lbl("Gateway IP:"), _gatewayHost,
            Lbl("Port:"), Number(() => l.GatewayPort, 1, 65535, v => l.GatewayPort = v),
            Lbl("Argüman:"), _clientArgs));
        cf.Controls.Add(Row(
            Lbl("Domain:"), _gatewayDomain,
            Check("hosts yönlendir", () => l.UseHostsRedirect, v => l.UseHostsRedirect = v)));
        cf.Controls.Add(Row(
            Check("netsh portproxy", () => l.UsePortProxy, v => l.UsePortProxy = v),
            Lbl("Listen IP:"), _portProxyListen));
        cf.Controls.Add(Row(
            Check("Paketleri kaydet (logs)", () => l.LogPackets, v => l.LogPackets = v),
            Check("Port izle (SYN/TCP)", () => l.MonitorClientPorts, v => l.MonitorClientPorts = v)));
        cf.Controls.Add(Row(_startButton, _status));
        connBox.Controls.Add(cf);

        var charBox = Card("Karakter Durumu", 400, 320);
        var chf = NewCardFlow();
        chf.Controls.Add(_nick);
        chf.Controls.Add(_level);
        chf.Controls.Add(_hpBar);
        chf.Controls.Add(_mpBar);
        chf.Controls.Add(_badStatusLabel);
        charBox.Controls.Add(chf);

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

        _proxy = new BotProxy(l.GatewayHost, l.GatewayPort, localGatewayPort, l.LocalAgentPort, redirectedDomain)
        {
            AgentPacketHandler = agentHandler.Handle,
        };
        _proxy.Log += AppendLog;
        if (l.LogPackets)
        {
            _proxy.PacketLogger = new PacketLogger(Path.Combine(AppContext.BaseDirectory, "logs"));
            AppendLog($"Paket kaydı: {_proxy.PacketLogger.FilePath}");
        }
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
                RunOnUi(() => _trayToggleClient.Text = "Client'ı Gizle");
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

    private void AppendLog(string message) =>
        RunOnUi(() => _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}"));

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
        _hpBar.Invalidate();
        _mpBar.OverlayText = $"MP: {me.Mp}/{me.MaxMp} (%{me.MpPercent})";
        _mpBar.Value = Math.Clamp(me.MpPercent, 0, 100);
        _mpBar.Invalidate();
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

            RefreshCommandersList();
            RefreshResSkillsCombo();
            RefreshTargetMasters();
            _targetSupport.RefreshMasterState();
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

    // ---------------- Koruma ----------------
    private TabPage BuildProtectionTab()
    {
        var p = _settings.Protection;
        var page = new TabPage("Koruma") { Padding = new Padding(12) };
        var outer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoScroll = true,
            BackColor = DarkTheme.Bg,
        };

        var potBox = Card("Otomatik Pot, Pill & Gecikme (mBot)", 475, 360);
        var pf = NewCardFlow();
        pf.Controls.Add(Row(
            Check("HP pot kullan, HP % altında:", () => p.UseHpPotion, v => p.UseHpPotion = v),
            Number(() => p.HpPotionPercent, 1, 99, v => p.HpPotionPercent = v)));
        pf.Controls.Add(Row(
            Check("MP pot kullan, MP % altında:", () => p.UseMpPotion, v => p.UseMpPotion = v),
            Number(() => p.MpPotionPercent, 1, 99, v => p.MpPotionPercent = v)));
        pf.Controls.Add(Row(
            Check("Vigor kullan, HP %:", () => p.UseVigorPotion, v => p.UseVigorPotion = v),
            Number(() => p.VigorHpPercent, 1, 99, v => p.VigorHpPercent = v),
            Lbl("MP %:"),
            Number(() => p.VigorMpPercent, 1, 99, v => p.VigorMpPercent = v)));
        pf.Controls.Add(Row(
            Check("Universal pill kullan", () => p.UseUniversalPill, v => p.UseUniversalPill = v),
            Check("Purification pill kullan", () => p.UsePurificationPill, v => p.UsePurificationPill = v)));
        pf.Controls.Add(Row(
            Lbl("Pot bekleme süresi (ms):"),
            Number(() => p.PotionCooldownMs, 100, 10000, v => p.PotionCooldownMs = v)));
        pf.Controls.Add(Row(
            Lbl("Kullanım gecikmesi (ms):"),
            Number(() => p.UseDelayMs, 0, 5000, v => p.UseDelayMs = v),
            Lbl("+ Rastgele sapma (ms):"),
            Number(() => p.UseDelayJitterMs, 0, 2000, v => p.UseDelayJitterMs = v)));
        pf.Controls.Add(_protectionInventory);
        potBox.Controls.Add(pf);

        var alertBox = Card("Oyuncu Saldırı Sesli Uyarısı (PvP)", 445, 360);
        var af = NewCardFlow();
        af.Controls.Add(Check("Oyuncu saldırısında sesli uyar (Mob yoksay)", () => p.AlertOnPlayerAttack, v => p.AlertOnPlayerAttack = v));

        _alertSoundPath.Text = p.PlayerAttackSoundPath;
        _alertSoundPath.TextChanged += (_, _) => { p.PlayerAttackSoundPath = _alertSoundPath.Text.Trim(); AutoSaveSettings(); };

        var browseSound = new Button { Text = "Gözat...", AutoSize = true };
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
        af.Controls.Add(Row(_alertSoundPath, browseSound));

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

        var testSound = new Button { Text = "Sesi Test Et", AutoSize = true };
        testSound.Click += (_, _) =>
        {
            _soundPlayer.Play(p.PlayerAttackSoundPath, p.AlertVolumePercent);
            AppendLog($"Ses testi çalındı (seviye %{p.AlertVolumePercent}).");
        };

        af.Controls.Add(Row(Lbl("Ses Seviyesi:"), _alertVolumeTrack, _alertVolumeLabel));
        af.Controls.Add(Row(testSound));
        af.Controls.Add(new Label
        {
            AutoSize = true,
            ForeColor = DarkTheme.Muted,
            Text = "Dosya seçilmezse Windows sistem uyarı sesi çalar.\nParti içi buff/heal işlemleri uyarı tetiklemez.",
        });
        alertBox.Controls.Add(af);

        outer.Controls.Add(potBox);
        outer.Controls.Add(alertBox);
        page.Controls.Add(outer);
        return page;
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
            AppendLog($"Media.pk2 yüklendi ({_itemDb.Count} eşya, {_itemDb.CharacterCount} karakter/mob, {_itemDb.ResSkillCount} Res skili).");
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

    // ---------------- Party & CMD + Otomatik Res ----------------
    private TabPage BuildPartyTab()
    {
        var c = _settings.PartyCommand;
        var page = new TabPage("Party & CMD") { Padding = new Padding(12) };
        var flow = NewFlow();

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

        var addBtn = new Button { Text = "Komutan Ekle", AutoSize = true };
        addBtn.Click += (_, _) => AddCommanderFromName(_commanderInput.Text);

        var removeBtn = new Button { Text = "Kaldır", AutoSize = true };
        removeBtn.Click += (_, _) =>
        {
            if (_commandersList.SelectedItem is string selected && c.RemoveCommander(selected))
            {
                RefreshCommandersList();
                AutoSaveSettings();
                AppendLog($"CMD komutanı kaldırıldı: {selected}");
            }
        };

        var traceBtn = new Button { Text = "Peşine Takıl (Trace)", AutoSize = true };
        DarkTheme.StyleButton(traceBtn, DarkTheme.AccentDark);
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

        var stopTraceBtn = new Button { Text = "Takibi Bırak", AutoSize = true };
        DarkTheme.StyleButton(stopTraceBtn, DarkTheme.DangerBtn);
        stopTraceBtn.Click += (_, _) => _partyCommand.StopManualTrace();

        flow.Controls.Add(Row(
            Check("CMD sistemini aç (Genel, PM, Parti, Guild)", () => c.Enabled, v => c.Enabled = v),
            Lbl("Menzil (m):"), Number(() => c.MaxRange, 10, 5000, v => c.MaxRange = v)));

        flow.Controls.Add(Row(
            Check("trace", () => c.AllowTrace, v => c.AllowTrace = v),
            Check("move", () => c.AllowMove, v => c.AllowMove = v),
            Check("stop", () => c.AllowStop, v => c.AllowStop = v),
            Check("sit", () => c.AllowSit, v => c.AllowSit = v),
            Check("return (Return Scroll)", () => c.AllowReturn, v => c.AllowReturn = v)));

        flow.Controls.Add(Row(
            Column("Çevredeki Oyuncular (Görünmez Dahil):", _nearbyPlayersList),
            Column("Parti Üyeleri:", _partyCmdList),
            Column("CMD Komutanları:", _commandersList)));

        flow.Controls.Add(Row(
            Lbl("Nick:"), _commanderInput, addBtn, removeBtn, traceBtn, stopTraceBtn));

        var resBox = Card("Otomatik Res (Force / Cleric — Bot Aktifken)", 915, 95);
        var rf = NewCardFlow();
        _resSkillCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            if (_resSkillCombo.SelectedItem is SkillInfo skill)
            {
                c.SelectedResSkillId = skill.Id;
                AutoSaveSettings();
            }
        };
        rf.Controls.Add(Row(
            Check("Otomatik Res (Parti Üyelerini Canlandır)", () => c.AutoResEnabled, v => c.AutoResEnabled = v),
            Lbl("Res Skili:"), _resSkillCombo,
            Lbl("Menzil (m):"), Number(() => c.ResRangeMeters, 5, 80, v => c.ResRangeMeters = v)));
        resBox.Controls.Add(rf);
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

    private void RefreshResSkillsCombo()
    {
        var learned = _game.GetLearnedResSkillsSnapshot();
        bool prevSuppress = _suppressAutoSave;
        _suppressAutoSave = true;
        try
        {
            _resSkillCombo.Items.Clear();
            if (learned.Count == 0)
            {
                _resSkillCombo.Items.Add("(Açık Res skili bulunamadı)");
                _resSkillCombo.SelectedIndex = 0;
                return;
            }

            foreach (var s in learned)
                _resSkillCombo.Items.Add(s);

            uint savedId = _settings.PartyCommand.SelectedResSkillId;
            int idx = learned.FindIndex(s => s.Id == savedId);
            _resSkillCombo.SelectedIndex = idx >= 0 ? idx : learned.Count - 1;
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

    // ---------------- Target Support ----------------
    private TabPage BuildTargetSupportTab()
    {
        var t = _settings.TargetSupport;
        var page = new TabPage("Target Support") { Padding = new Padding(12) };
        var flow = NewFlow();

        _partyList.SelectedIndexChanged += (_, _) =>
        {
            if (_partyList.SelectedItem is string n) _targetMasterInput.Text = n;
        };
        _targetNearbyList.SelectedIndexChanged += (_, _) =>
        {
            if (_targetNearbyList.SelectedItem is string n) _targetMasterInput.Text = n;
        };

        var setPrimary = new Button { Text = "1. Master Yap", AutoSize = true };
        setPrimary.Click += (_, _) =>
        {
            string n = SelectedTargetCandidate();
            if (n == "") return;
            t.PrimaryMaster = n;
            RefreshTargetMasters();
            _targetSupport.RefreshMasterState();
            AutoSaveSettings();
        };
        var setBackup = new Button { Text = "2. (Yedek) Master Yap", AutoSize = true };
        setBackup.Click += (_, _) =>
        {
            string n = SelectedTargetCandidate();
            if (n == "") return;
            t.BackupMaster = n;
            RefreshTargetMasters();
            _targetSupport.RefreshMasterState();
            AutoSaveSettings();
        };
        var clear = new Button { Text = "Temizle", AutoSize = true };
        clear.Click += (_, _) =>
        {
            t.PrimaryMaster = "";
            t.BackupMaster = "";
            _targetMasterInput.Text = "";
            RefreshTargetMasters();
            _targetSupport.RefreshMasterState();
            AutoSaveSettings();
        };

        var delayBox = Card("Hedefleme & mBot Gecikme Ayarları", 915, 115);
        var df = NewCardFlow();
        df.Controls.Add(Row(
            Check("Target Support aç", () => t.Enabled, v => { t.Enabled = v; _targetSupport.RefreshMasterState(); }),
            Check("Sadece Oyuncu Hedeflerini Al (Mob Yoksay)", () => t.PlayersOnly, v => t.PlayersOnly = v),
            Check("1. Master canlanınca geri dön", () => t.ReturnToPrimaryWhenAlive, v => { t.ReturnToPrimaryWhenAlive = v; _targetSupport.RefreshMasterState(); })));
        df.Controls.Add(Row(
            Lbl("Hedef Alma Gecikmesi Min (ms):"), Number(() => t.MinDelayMs, 0, 5000, v => t.MinDelayMs = v),
            Lbl("Max (ms):"), Number(() => t.MaxDelayMs, 0, 5000, v => t.MaxDelayMs = v),
            Lbl("Değiştirme Soğuma (ms):"), Number(() => t.SwitchCooldownMs, 0, 10000, v => t.SwitchCooldownMs = v),
            Lbl("Menzil (m):"), Number(() => t.MaxRangeMeters, 5, 150, v => t.MaxRangeMeters = v)));
        delayBox.Controls.Add(df);

        var masterControls = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(8, 16, 0, 0),
        };
        masterControls.Controls.Add(_primaryLabel);
        masterControls.Controls.Add(_backupLabel);
        masterControls.Controls.Add(Row(Lbl("Elle Nick:"), _targetMasterInput));
        masterControls.Controls.Add(Row(setPrimary, setBackup, clear));
        masterControls.Controls.Add(_activeMasterLabel);
        masterControls.Controls.Add(_lastTargetLabel);

        flow.Controls.Add(delayBox);
        flow.Controls.Add(Row(
            Column("Parti Üyeleri:", _partyList),
            Column("Çevredeki Oyuncular:", _targetNearbyList),
            masterControls));

        page.Controls.Add(flow);
        return page;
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
        Margin = new Padding(4, 6, 2, 0),
    };

    private static GroupBox Card(string title, int width, int height) => new()
    {
        Text = title,
        Width = width,
        Height = height,
        BackColor = DarkTheme.Surface,
        ForeColor = DarkTheme.Text,
        Padding = new Padding(8),
        Margin = new Padding(0, 0, 12, 12),
    };

    private static FlowLayoutPanel NewFlow() => new()
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        Padding = new Padding(4),
        AutoScroll = true,
        BackColor = DarkTheme.Bg,
    };

    private static FlowLayoutPanel NewCardFlow() => new()
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        Padding = new Padding(6),
        AutoScroll = true,
        BackColor = DarkTheme.Surface,
    };

    private static FlowLayoutPanel Column(string header, Control control)
    {
        var col = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Margin = new Padding(0, 0, 10, 0),
            BackColor = Color.Transparent,
        };
        col.Controls.Add(new Label { Text = header, AutoSize = true, ForeColor = DarkTheme.Muted });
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

    private CheckBox Check(string text, Func<bool> getter, Action<bool> setter)
    {
        var cb = new CheckBox { Text = text, Checked = getter(), AutoSize = true, Margin = new Padding(3, 5, 8, 3) };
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
