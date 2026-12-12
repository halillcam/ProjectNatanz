using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Launch;
using ProjectNatanz.Core.Modules;
using ProjectNatanz.Core.Modules.AutoLogin;
using ProjectNatanz.Core.Modules.Targeting;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.Platform;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.App;

/// <summary>
/// Project Natanz v2.2 kabuğu: daraltılabilir sol menü + üst durum çubuğu + kaydırılabilir sayfa alanı +
/// alt dock (log konsolu ve aksiyon düğmeleri). Sayfa kurucuları <c>MainForm.Pages.cs</c> içindedir.
/// </summary>
public sealed partial class MainForm : Form
{
    private const string SettingsFile = "settings.json";

    private static string AppTitle => L.T("app.title");

    private readonly BotSettings _settings = BotSettings.Load(SettingsFile);
    private readonly GameState _game = new();
    private readonly BotEngine _engine = new();
    private readonly AlertSoundPlayer _soundPlayer = new();
    private readonly ProtectionController _protection;
    private readonly GmRadarController _gmRadar;
    private readonly PartyCommandController _partyCommand;
    private readonly AutoResController _autoRes;
#if !NO_TARGET_SUPPORT
    private readonly TargetSupportController _targetSupport;
    private readonly SmartTargetController _smartTarget;
#endif
    private readonly AttackController _attack;
    private readonly PickupController _pickup;
    private readonly TownLoopController _townLoop;
    private readonly ReturnToAreaController _returnToArea;
    private readonly AutoLoginController _autoLogin;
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
    private volatile bool _entitiesDirty = true;
    private volatile bool _inventoryDirty = true;
    private volatile bool _skillsDirty = true;

    // Kabuk
    private readonly NSidebar _sidebar = new(L.T("app.title"), L.T("app.tagline"), L.T("app.version"));
    private readonly NStatusBar _statusBar = new() { Dock = DockStyle.Top };
    private readonly NFill _pageHost = new() { Dock = DockStyle.Fill, BackColor = Theme.Background };
    private readonly List<NScrollHost> _pages = new();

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
        DiagnosticsLog.Install(Path.Combine(AppContext.BaseDirectory, "logs"), DiagnosticsExtra);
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

        _appIcon = AppIcon.CreateWindowIcon();
        if (_appIcon != null)
            Icon = _appIcon;

        _soundPlayer.MasterVolume = () => _settings.Alerts.MasterVolumePercent;

        _protection = new ProtectionController(_game, _settings.Protection, () => _proxy, _soundPlayer, AppendLog);
        _partyCommand = new PartyCommandController(_game, _settings.PartyCommand, () => _proxy, AppendLog);
        _autoRes = new AutoResController(_game, _settings.PartyCommand, () => _proxy, AppendLog);
#if !NO_TARGET_SUPPORT
        _targetSupport = new TargetSupportController(_game, _settings.TargetSupport, () => _proxy, AppendLog);
        _targetSupport.StatusChanged += s => RunOnUi(() => RefreshTargetSupportStatus(s));
        _smartTarget = new SmartTargetController(_game, _settings.SmartTarget, CurrentRegionName, AppendLog);
#endif
        _attack = new AttackController(_game, _settings.Attack, () => _proxy, AppendLog);
        _pickup = new PickupController(_game, _settings.Pickup, () => _proxy, AppendLog);
        _townLoop = new TownLoopController(_game, _settings.Pickup, () => _proxy, AppendLog);
        _extra = new ExtraController(_game, _settings.Extra, () => _proxy, AppendLog);
        _alerts = new AlertController(_game, _settings.Alerts, _soundPlayer, AppendLog);
        _alerts.Raised += OnAlertRaised;
        _returnToArea = CreateReturnToArea();
        _autoLogin = CreateAutoLogin();
        _clientWindow.ClientPath = () => _settings.Login.ClientPath;
        _attack.IsPaused = () => _pickup.IsCharacterBusy || _townLoop.IsBusy || _returnToArea.IsBusy;
        _pickup.IsPaused = () => _townLoop.IsBusy || _returnToArea.IsBusy;
        // Alana dönüş açıksa ve şehir işi gerçekten çözüldüyse bot çalışmaya devam edip alana döner.
        _townLoop.Finished += _ => RunOnUi(() =>
        {
            if (!_settings.Route.ReturnEnabled || _townLoop.NeedsTown)
                _engine.StopAutomation();
        });

        _gmRadar = new GmRadarController(
            _game,
            _settings.GmRadar,
            _settings.Protection,
            _soundPlayer,
#if !NO_TARGET_SUPPORT
            onAutoStopTargetSupport: StopTargetSupportFromGmRadar,
#endif
            log: AppendLog);

        _engine.Log += AppendLog;
        _engine.RunningChanged += running => RunOnUi(() => RefreshBotControls(running));
        _engine.RegisterModule(_protection);
        _engine.RegisterModule(_gmRadar);
        _engine.RegisterModule(_alerts);
        _engine.RegisterModule(_partyCommand);
        _engine.RegisterModule(_autoRes);
#if !NO_TARGET_SUPPORT
        _engine.RegisterModule(_targetSupport);
        _engine.RegisterModule(_smartTarget);
#endif
        _engine.RegisterModule(_attack);
        _engine.RegisterModule(_pickup);
        _engine.RegisterModule(_townLoop);
        _engine.RegisterModule(_returnToArea);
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
            ShowWhatsNewOnce();
            StartUpdateChecks();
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
            _autoLogin.Dispose();
            _uiTimer.Stop();
            _updateTimer.Stop();
            _clientWindow.EnsureVisible();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _appIcon?.Dispose();
            _trayIconImage?.Dispose();
            _infoTip.Dispose();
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
        RefreshResTargetList();
        RefreshResSkillsCombo();
#if !NO_TARGET_SUPPORT
        RefreshTargetMasters();
#endif
        RefreshSkillLists();
        RefreshPotCombos();
#if !NO_TARGET_SUPPORT
        RefreshTargetSupportStatus(_targetSupport.CurrentStatus);
#endif
        InitThemePicker();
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

    /// <summary>Sağlık satırına eklenen oyun durumu sayıları (teşhis).</summary>
    private string DiagnosticsExtra()
    {
        int entities;
        lock (_game.EntitiesLock) entities = _game.Entities.Count;
        return $"| varlık {entities}, log {_logEntries.Count}, oyunda {_game.InGame}";
    }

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
