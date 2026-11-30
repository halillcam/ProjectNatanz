using NetBot.Core.Config;
using NetBot.Core.Game;
using NetBot.Core.Launch;
using NetBot.Core.Network;

namespace NetBot.App;

public sealed class MainForm : Form
{
    private const string SettingsFile = "settings.json";

    private readonly BotSettings _settings = BotSettings.Load(SettingsFile);
    private readonly GameState _game = new();
    private readonly BotEngine _engine = new();
    private readonly ProtectionController _protection;
    private readonly PartyCommandController _partyCommand;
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

    // Sistem tepsisi (System Tray)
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
        ForeColor = Color.Firebrick,
        Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold),
        Margin = new Padding(12, 6, 4, 0),
    };

    // Giriş
    private readonly TextBox _clientPath = new() { Width = 320 };
    private readonly TextBox _clientArgs = new() { Width = 95 };
    private readonly TextBox _gatewayHost = new() { Width = 130 };
    private readonly TextBox _gatewayDomain = new() { Width = 210 };
    private readonly TextBox _portProxyListen = new() { Width = 110 };
    private readonly Button _startButton = new() { Text = "Giriş Yap", AutoSize = true };
    private readonly TextBox _log = new()
    {
        Dock = DockStyle.Bottom, Height = 110, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
    };
    private readonly Label _status = new() { AutoSize = true, Text = "Durum: Bekliyor" };
    private readonly Label _nick = new() { AutoSize = true, Text = "Nick: -" };
    private readonly Label _level = new() { AutoSize = true, Text = "Level: -" };
    private readonly ProgressBar _hpBar = new() { Width = 260, ForeColor = Color.Red };
    private readonly ProgressBar _mpBar = new() { Width = 260, ForeColor = Color.Blue };
    private readonly Label _hpText = new() { AutoSize = true, Text = "HP: -" };
    private readonly Label _mpText = new() { AutoSize = true, Text = "MP: -" };

    // Koruma
    private readonly Label _protectionInventory = new()
    {
        AutoSize = true,
        ForeColor = Color.DimGray,
        Text = "Envanter: Henüz yüklenmedi",
    };

    // Party & CMD
    private readonly ListBox _nearbyPlayersList = new() { Width = 160, Height = 120 };
    private readonly ListBox _partyCmdList = new() { Width = 150, Height = 120 };
    private readonly ListBox _commandersList = new() { Width = 160, Height = 120 };
    private readonly TextBox _commanderInput = new() { Width = 175 };

    // Target support
    private readonly ListBox _partyList = new() { Width = 145, Height = 110 };
    private readonly ListBox _targetNearbyList = new() { Width = 145, Height = 110 };
    private readonly TextBox _targetMasterInput = new() { Width = 165 };
    private readonly Label _primaryLabel = new() { AutoSize = true };
    private readonly Label _backupLabel = new() { AutoSize = true };
    private readonly Label _activeMasterLabel = new()
    {
        AutoSize = true,
        Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold),
        ForeColor = Color.DimGray,
        Text = "Aktif Master: - (Bekliyor)",
    };
    private readonly Label _lastTargetLabel = new()
    {
        AutoSize = true,
        Text = "Son Hedef: -",
    };

    public MainForm()
    {
        Text = "NetBot";
        ClientSize = new Size(570, 585);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;

        _protection = new ProtectionController(_game, _settings.Protection, () => _proxy, AppendLog);
        _partyCommand = new PartyCommandController(_game, _settings.PartyCommand, () => _proxy, AppendLog);
        _targetSupport = new TargetSupportController(_game, _settings.TargetSupport, () => _proxy, AppendLog);
        _targetSupport.StatusChanged += s => RunOnUi(() => RefreshTargetSupportStatus(s));
        _engine.Log += AppendLog;
        _engine.RunningChanged += running => RunOnUi(() => RefreshBotControls(running));
        _engine.RegisterModule(_protection);
        _engine.RegisterModule(_partyCommand);
        _engine.RegisterModule(_targetSupport);

        _trayIcon = BuildTrayIcon();

        _suppressAutoSave = true;
        try
        {
            var tabs = new TabControl { Dock = DockStyle.Fill };
            tabs.TabPages.Add(BuildLoginTab());
            tabs.TabPages.Add(BuildProtectionTab());
            tabs.TabPages.Add(BuildPartyTab());
            tabs.TabPages.Add(BuildTargetSupportTab());

            Controls.Add(tabs);
            Controls.Add(BuildTopControlBar());
            Controls.Add(_log);
        }
        finally
        {
            _suppressAutoSave = false;
        }

        _game.CharacterChanged += () => RunOnUi(RefreshCharacter);
        _game.InventoryChanged += () => RunOnUi(RefreshProtectionInventory);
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
            _portMonitor?.Dispose();
            _hostsRedirect?.Dispose();
            _portProxy?.Dispose();
            _proxy?.Dispose();
        };

        RefreshCommandersList();
        RefreshTargetMasters();
        RefreshTargetSupportStatus(_targetSupport.CurrentStatus);
        RefreshBotControls(_engine.IsRunning);
    }

    // ---------------- Sistem Tepsisi ----------------
    private NotifyIcon BuildTrayIcon()
    {
        var menu = new ContextMenuStrip();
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
            Text = "NetBot",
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

    // ---------------- Üst Kontrol Barı ----------------
    private Control BuildTopControlBar()
    {
        var bar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 40,
            BackColor = SystemColors.ControlLight,
            BorderStyle = BorderStyle.FixedSingle,
        };

        var row = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(6, 5, 6, 4),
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
        _botStatusLabel.ForeColor = running ? Color.DarkGreen : Color.Firebrick;
    }

    // ---------------- Giriş ----------------
    private TabPage BuildLoginTab()
    {
        var page = new TabPage("Giriş");
        var flow = NewFlow();

        var l = _settings.Login;
        _clientPath.Text = l.ClientPath;
        _clientPath.TextChanged += (_, _) =>
        {
            l.ClientPath = _clientPath.Text.Trim();
            AutoSaveSettings();
        };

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

        flow.Controls.Add(Row(new Label { Text = "SRO Client:", AutoSize = true }, _clientPath, browse));
        flow.Controls.Add(Row(
            new Label { Text = "Gateway IP:", AutoSize = true }, _gatewayHost,
            new Label { Text = "Port:", AutoSize = true }, Number(() => l.GatewayPort, 1, 65535, v => l.GatewayPort = v),
            new Label { Text = "Argüman:", AutoSize = true }, _clientArgs));
        flow.Controls.Add(Row(
            new Label { Text = "Domain:", AutoSize = true }, _gatewayDomain,
            Check("hosts yönlendir", () => l.UseHostsRedirect, v => l.UseHostsRedirect = v)));
        flow.Controls.Add(Row(
            Check("netsh portproxy", () => l.UsePortProxy, v => l.UsePortProxy = v),
            new Label { Text = "Listen IP:", AutoSize = true }, _portProxyListen));
        flow.Controls.Add(Row(_startButton, _status));
        flow.Controls.Add(Row(
            Check("Paketleri kaydet (logs klasörü)", () => l.LogPackets, v => l.LogPackets = v),
            Check("Port izle (SYN/TCP)", () => l.MonitorClientPorts, v => l.MonitorClientPorts = v)));

        var info = new GroupBox { Text = "Karakter", Width = 500, Height = 155 };
        var infoFlow = NewFlow();
        infoFlow.Controls.Add(_nick);
        infoFlow.Controls.Add(_level);
        infoFlow.Controls.Add(Row(_hpBar, _hpText));
        infoFlow.Controls.Add(Row(_mpBar, _mpText));
        info.Controls.Add(infoFlow);
        flow.Controls.Add(info);

        page.Controls.Add(flow);
        return page;
    }

    private void StartBot()
    {
        var l = _settings.Login;
        l.ClientPath = _clientPath.Text.Trim();
        if (!File.Exists(l.ClientPath))
        {
            MessageBox.Show(this, "sro_client.exe bulunamadı.", "NetBot");
            return;
        }
        if (l.GatewayHost == "")
        {
            MessageBox.Show(this, "Gateway adresini gir.", "NetBot");
            return;
        }

        _engine.OnAgentDisconnected();
        _protection.ResetCooldowns();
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
            RunOnUi(() => _status.Text = "Durum: Oyuna bağlanıyor");
        };
        _proxy.AgentDisconnected += () =>
        {
            _engine.OnAgentDisconnected();
            _protection.ResetCooldowns();
            agentHandler.Reset();
            RunOnUi(() => _status.Text = "Durum: Bağlantı koptu");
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
                AppendLog("Uyarı: Listen IP, gerçek Gateway IP ile aynı. Bu durum BotProxy çıkışında kendi kendine döngü yaratabilir.");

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
                _status.Text = "Durum: Hata";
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
                _status.Text = "Durum: Hata";
                return;
            }
        }

        _status.Text = "Durum: Client açılıyor";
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
                RunOnUi(() => _status.Text = "Durum: Client açık, giriş bekleniyor");
            }
            catch (Exception ex)
            {
                AppendLog($"Client başlatılamadı: {ex.Message}");
                RunOnUi(() => _status.Text = "Durum: Hata");
            }
            finally
            {
                RunOnUi(() => _startButton.Enabled = true);
            }
        });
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

        _nick.Text = $"Nick: {(string.IsNullOrEmpty(me.Name) ? "-" : me.Name)}";
        _level.Text = $"Level: {(me.Level == 0 ? "-" : me.Level.ToString())}";
        _hpBar.Value = Math.Clamp(me.HpPercent, 0, 100);
        _mpBar.Value = Math.Clamp(me.MpPercent, 0, 100);
        _hpText.Text = $"HP: {me.Hp}/{me.MaxHp}";
        _mpText.Text = $"MP: {me.Mp}/{me.MaxMp}";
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

            RefreshCommandersList();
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
        var page = new TabPage("Koruma");
        var flow = NewFlow();

        flow.Controls.Add(Row(
            Check("HP pot kullan, HP % altında:", () => p.UseHpPotion, v => p.UseHpPotion = v),
            Number(() => p.HpPotionPercent, 1, 99, v => p.HpPotionPercent = v)));
        flow.Controls.Add(Row(
            Check("MP pot kullan, MP % altında:", () => p.UseMpPotion, v => p.UseMpPotion = v),
            Number(() => p.MpPotionPercent, 1, 99, v => p.MpPotionPercent = v)));
        flow.Controls.Add(Row(
            Check("Vigor kullan, HP %:", () => p.UseVigorPotion, v => p.UseVigorPotion = v),
            Number(() => p.VigorHpPercent, 1, 99, v => p.VigorHpPercent = v),
            new Label { Text = "MP %:", AutoSize = true },
            Number(() => p.VigorMpPercent, 1, 99, v => p.VigorMpPercent = v)));
        flow.Controls.Add(Check("Universal pill kullan", () => p.UseUniversalPill, v => p.UseUniversalPill = v));
        flow.Controls.Add(Check("Purification pill kullan", () => p.UsePurificationPill, v => p.UsePurificationPill = v));
        flow.Controls.Add(Row(
            new Label { Text = "Pot bekleme süresi (ms):", AutoSize = true },
            Number(() => p.PotionCooldownMs, 100, 10000, v => p.PotionCooldownMs = v)));
        flow.Controls.Add(_protectionInventory);

        page.Controls.Add(flow);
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
            AppendLog($"Media.pk2 yüklendi ({_itemDb.Count} eşya, {_itemDb.CharacterCount} karakter/mob).");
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

    // ---------------- Party & CMD ----------------
    private TabPage BuildPartyTab()
    {
        var c = _settings.PartyCommand;
        var page = new TabPage("Party & CMD");
        var flow = NewFlow();

        _nearbyPlayersList.SelectedIndexChanged += (_, _) =>
        {
            if (_nearbyPlayersList.SelectedItem is string name)
                _commanderInput.Text = name;
        };
        _nearbyPlayersList.DoubleClick += (_, _) => AddCommanderFromName(_nearbyPlayersList.SelectedItem as string);

        _partyCmdList.SelectedIndexChanged += (_, _) =>
        {
            if (_partyCmdList.SelectedItem is string name)
                _commanderInput.Text = name;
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

        var nearbyCol = Column("Çevredeki Oyuncular:", _nearbyPlayersList);
        var partyCol = Column("Parti Üyeleri:", _partyCmdList);
        var cmdCol = Column("CMD Komutanları:", _commandersList);

        flow.Controls.Add(Row(
            Check("CMD sistemini aç (Genel, PM, Parti, Guild)", () => c.Enabled, v => c.Enabled = v),
            new Label { Text = "Menzil:", AutoSize = true, Margin = new Padding(8, 4, 0, 0) },
            Number(() => c.MaxRange, 10, 5000, v => c.MaxRange = v)));

        flow.Controls.Add(Row(nearbyCol, partyCol, cmdCol));
        flow.Controls.Add(Row(
            new Label { Text = "Nick:", AutoSize = true, Margin = new Padding(0, 5, 0, 0) },
            _commanderInput, addBtn, removeBtn));

        flow.Controls.Add(Row(
            Check("trace (takip)", () => c.AllowTrace, v => c.AllowTrace = v),
            Check("move (yanına yürü)", () => c.AllowMove, v => c.AllowMove = v),
            Check("stop (durdur)", () => c.AllowStop, v => c.AllowStop = v)));
        flow.Controls.Add(Row(
            Check("sit (otur/kalk)", () => c.AllowSit, v => c.AllowSit = v),
            Check("return (Return Scroll)", () => c.AllowReturn, v => c.AllowReturn = v)));

        flow.Controls.Add(new Label
        {
            AutoSize = true,
            ForeColor = Color.DimGray,
            Text = "Komutan Genel/PM/Parti/Guild sohbetinden 'trace', 'move', 'stop', 'sit' veya 'return' yazar.",
        });

        page.Controls.Add(flow);
        return page;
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
        var page = new TabPage("Target Support");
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

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(4, 14, 0, 0),
        };
        buttons.Controls.Add(_primaryLabel);
        buttons.Controls.Add(_backupLabel);
        buttons.Controls.Add(setPrimary);
        buttons.Controls.Add(setBackup);
        buttons.Controls.Add(clear);

        flow.Controls.Add(Row(
            Check("Target Support aç", () => t.Enabled, v => { t.Enabled = v; _targetSupport.RefreshMasterState(); }),
            new Label { Text = "Menzil:", AutoSize = true, Margin = new Padding(10, 4, 0, 0) },
            Number(() => t.MaxRange, 10, 5000, v => t.MaxRange = v)));
        flow.Controls.Add(Check("Sadece Oyuncu Hedeflerini Al (Mob Yoksay)", () => t.PlayersOnly, v => t.PlayersOnly = v));
        flow.Controls.Add(Check("1. Master canlanınca otomatik geri dön", () => t.ReturnToPrimaryWhenAlive, v => { t.ReturnToPrimaryWhenAlive = v; _targetSupport.RefreshMasterState(); }));

        flow.Controls.Add(Row(
            Column("Parti Üyeleri:", _partyList),
            Column("Çevredeki Oyuncular:", _targetNearbyList),
            buttons));
        flow.Controls.Add(Row(
            new Label { Text = "Elle Nick:", AutoSize = true, Margin = new Padding(0, 5, 0, 0) },
            _targetMasterInput));
        flow.Controls.Add(_activeMasterLabel);
        flow.Controls.Add(_lastTargetLabel);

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
            ? Color.DarkOrange
            : status.MasterStatusText.StartsWith("CANLI", StringComparison.Ordinal)
                ? Color.DarkGreen
                : Color.Firebrick;

        _lastTargetLabel.Text = status.LastTargetName == "-"
            ? "Son Hedef: -"
            : $"Son Hedef: {status.LastTargetName} ({status.LastTargetKind})";
    }

    private void RefreshParty()
    {
        var members = _game.GetPartySnapshot();

        _partyList.BeginUpdate();
        try
        {
            _partyList.Items.Clear();
            foreach (var m in members)
                _partyList.Items.Add(m.Name);
        }
        finally
        {
            _partyList.EndUpdate();
        }

        _partyCmdList.BeginUpdate();
        try
        {
            _partyCmdList.Items.Clear();
            foreach (var m in members)
                _partyCmdList.Items.Add(m.Name);
        }
        finally
        {
            _partyCmdList.EndUpdate();
        }
    }

    private void RefreshTargetMasters()
    {
        var t = _settings.TargetSupport;
        _primaryLabel.Text = $"1. Master: {(t.PrimaryMaster == "" ? "-" : t.PrimaryMaster)}";
        _backupLabel.Text = $"Yedek Master: {(t.BackupMaster == "" ? "-" : t.BackupMaster)}";
    }

    // ---------------- Yardımcılar ----------------
    private void RunOnUi(Action action)
    {
        if (IsDisposed) return;
        if (InvokeRequired) BeginInvoke(action);
        else action();
    }

    private static FlowLayoutPanel NewFlow() => new()
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        Padding = new Padding(8),
        AutoScroll = true,
    };

    private static FlowLayoutPanel Column(string header, Control control)
    {
        var col = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Margin = new Padding(0, 0, 6, 0),
        };
        col.Controls.Add(new Label { Text = header, AutoSize = true });
        col.Controls.Add(control);
        return col;
    }

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        row.Controls.AddRange(controls);
        return row;
    }

    private CheckBox Check(string text, Func<bool> getter, Action<bool> setter)
    {
        var cb = new CheckBox { Text = text, Checked = getter(), AutoSize = true };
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
        var n = new NumericUpDown { Minimum = min, Maximum = max, Value = Math.Clamp(getter(), min, max), Width = 70 };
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
