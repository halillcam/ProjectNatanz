using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.Platform;
using ProjectNatanz.Core.State;
using static ProjectNatanz.Core.Protocol.AgentOpcodes;

namespace ProjectNatanz.Core.Modules;

public sealed record TargetSupportStatus(
    string ActiveMasterName,
    string MasterStatusText,
    bool UsingBackup,
    string LastTargetName,
    string LastTargetKind,
    string HotkeyStateText = "");

/// <summary>
/// Yedekli (1. ve 2. Master) Target Support otomasyon modülü.
/// Master saldırdığı (skill veya normal saldırı, 0xB070/0xB071) anda hedefi gecikmesiz alır; Master başka hedefe geçince
/// yeni hedef de anında gelir. Menzil metre cinsindendir veya sınırsız olabilir.
/// <see cref="AlwaysActiveWhenConnected"/> false olduğu için Botu Başlat ile devreye girer, Botu Durdur ile durur.
/// </summary>
public sealed class TargetSupportController : IBotModule
{
    private readonly GameState _game;
    private readonly TargetSupportSettings _settings;
    private readonly Func<bool> _isConnected;
    private readonly Action<Packet> _sendToServer;
    private readonly Action<string>? _log;
    private readonly GlobalHotkeyMonitor _hotkeyMonitor = new();
    private readonly object _lock = new();

    private bool _active;
    private bool _usingBackup;
    private bool _hotkeyToggleOn;
    private string _activeMasterName = "";
    private string _masterStatusText = "Bekliyor";
    private string _lastTargetName = "-";
    private string _lastTargetKind = "-";
    private uint _lastMasterTargetUid;
    private long _lastMasterTargetTickMs;
    private uint _lastLockedTargetId;
    private string _lastInvalidReason = "";
    private readonly Dictionary<string, long> _dbgLast = new();

    /// <summary>Test günlüğü: aynı anahtarlı mesaj 1 sn içinde tekrar yazılmaz.</summary>
    private void Dbg(string key, string message)
    {
        long now = Environment.TickCount64;
        lock (_dbgLast)
        {
            if (_dbgLast.TryGetValue(key, out long last) && now - last < 1000) return;
            _dbgLast[key] = now;
        }
        _log?.Invoke($"[TargetBot-Test] {message}");
    }
    private long _lastLockTickMs;

    /// <summary>Aynı hedef zaten seçiliyken her isabet paketinde 0x7045 tekrar gönderilmesin diye kısa tekrar penceresi.</summary>
    private const int SameTargetResendMs = 1000;

    public string Name => "Target Support";
    public bool AlwaysActiveWhenConnected => false;

    public event Action<TargetSupportStatus>? StatusChanged;

    public TargetSupportController(
        GameState game,
        TargetSupportSettings settings,
        Func<BotProxy?> getProxy,
        Action<string>? log = null)
        : this(game, settings, () => getProxy()?.Agent != null, p => getProxy()?.SendToServer(p), log)
    {
    }

    public TargetSupportController(
        GameState game,
        TargetSupportSettings settings,
        Func<bool> isConnected,
        Action<Packet> sendToServer,
        Action<string>? log = null)
    {
        _game = game;
        _settings = settings;
        _isConnected = isConnected;
        _sendToServer = sendToServer;
        _log = log;

        _game.EntitiesChanged += RefreshMasterState;
        _game.EntityStateChanged += OnEntityStateChanged;
        _game.PartyChanged += RefreshMasterState;
        _game.EntityTargeted += OnEntityTargeted;

        _hotkeyMonitor.Pressed += OnHotkeyPressed;
        _hotkeyMonitor.Released += OnHotkeyReleased;
        NotifyHotkeyConfigChanged();
    }

    private void OnEntityStateChanged(Entity _) => RefreshMasterState();

    public void NotifyHotkeyConfigChanged()
    {
        lock (_lock)
            _hotkeyToggleOn = false;

        _hotkeyMonitor.Configure(_settings.Hotkey);
        RefreshMasterState();
    }

    private string NormalizedHotkeyMode()
    {
        string mode = (_settings.HotkeyMode ?? "Hold").Trim();
        if (mode.Equals("Toggle", StringComparison.OrdinalIgnoreCase)) return "Toggle";
        if (mode.Equals("Press", StringComparison.OrdinalIgnoreCase)) return "Press";
        return "Hold";
    }

    private string BuildHotkeyStateTextLocked()
    {
        if (!_hotkeyMonitor.IsConfigured)
            return "Kısayol: Yok (Sürekli Otomatik)";

        string key = _hotkeyMonitor.CurrentDisplayText;
        string mode = NormalizedHotkeyMode();
        return mode switch
        {
            "Toggle" => _hotkeyToggleOn
                ? $"Kısayol [{key} / Aç-Kapa]: AÇIK"
                : $"Kısayol [{key} / Aç-Kapa]: KAPALI",
            "Press" => $"Kısayol [{key} / Tek Basış]: Hazır",
            _ => _hotkeyMonitor.IsPressed
                ? $"Kısayol [{key} / Basılı Tut]: BASILI (Aktif)"
                : $"Kısayol [{key} / Basılı Tut]: Bekliyor",
        };
    }

    private bool IsHotkeyAllowingAutoLockLocked()
    {
        if (!_hotkeyMonitor.IsConfigured)
            return true;

        return NormalizedHotkeyMode() switch
        {
            "Toggle" => _hotkeyToggleOn,
            "Press" => false,
            _ => _hotkeyMonitor.IsPressed,
        };
    }

    private void OnHotkeyPressed()
    {
        if (!_active || !_settings.Enabled || !_isConnected())
        {
            RefreshMasterState();
            return;
        }

        string mode = NormalizedHotkeyMode();
        string keyText = _hotkeyMonitor.CurrentDisplayText;

        if (mode == "Toggle")
        {
            bool nowOn;
            lock (_lock)
            {
                _hotkeyToggleOn = !_hotkeyToggleOn;
                nowOn = _hotkeyToggleOn;
            }
            _log?.Invoke($"[TargetSupport] Kısayol ({keyText}) -> {(nowOn ? "AÇILDI" : "KAPATILDI")}.");
            if (nowOn)
                LockAfterKeyDelay();
            RefreshMasterState();
            return;
        }

        if (mode == "Press")
        {
            LockAfterKeyDelay();
            RefreshMasterState();
            return;
        }

        // Hold modu: basıldığı anda Master'ın son hedefi varsa kilitle.
        LockAfterKeyDelay();
        RefreshMasterState();
    }

    private void OnHotkeyReleased()
    {
        if (NormalizedHotkeyMode() == "Hold")
            RefreshMasterState();
    }

    /// <summary>Tuşa basılınca Master'ın hedefini, ayarlı (rastgele min–max) gecikmeden sonra alır; 0 ise anında.</summary>
    private void LockAfterKeyDelay()
    {
        int min = Math.Clamp(_settings.KeyDelayMinMs, 0, 2000);
        int max = Math.Clamp(_settings.KeyDelayMaxMs, min, 2000);
        int delay = max > min ? Random.Shared.Next(min, max + 1) : min;
        if (delay <= 0)
        {
            TryLockLastKnownMasterTarget();
            return;
        }
        _ = Task.Delay(delay).ContinueWith(_ =>
        {
            try { TryLockLastKnownMasterTarget(); }
            catch (Exception ex) { _log?.Invoke($"[TargetSupport] Hata: {ex.Message}"); }
        });
    }

    private void TryLockLastKnownMasterTarget()
    {
        RefreshMasterState();
        uint targetUid;
        string masterName;
        long ageMs;

        lock (_lock)
        {
            if (!_active || !_settings.Enabled || !_isConnected())
                return;
            targetUid = _lastMasterTargetUid;
            masterName = _activeMasterName;
            ageMs = Environment.TickCount64 - _lastMasterTargetTickMs;
        }

        if (string.IsNullOrEmpty(masterName))
        {
            Dbg("lock", "Alınamadı: Master seçilmedi veya görüş alanında değil.");
            return;
        }
        if (targetUid == 0)
        {
            Dbg("lock", $"Alınamadı: Master ({masterName}) henüz bir hedef almadı (saldırı/skill paketi görülmedi).");
            return;
        }
        if (ageMs > 15_000)
        {
            Dbg("lock", $"Alınamadı: Master'ın son hedefi {ageMs / 1000} sn önce (15 sn sınırı).");
            return;
        }
        if (!IsValidTarget(targetUid, out _))
        {
            Dbg("lock", $"Alınamadı: Master'ın hedefi geçersiz — {_lastInvalidReason}.");
            return;
        }

        lock (_lock)
            CommitTargetLockLocked(targetUid, masterName);
    }

    public TargetSupportStatus CurrentStatus
    {
        get
        {
            lock (_lock)
                return new TargetSupportStatus(_activeMasterName, _masterStatusText, _usingBackup, _lastTargetName, _lastTargetKind, BuildHotkeyStateTextLocked());
        }
    }

    public void Start()
    {
        lock (_lock)
        {
            _active = true;
            _lastLockedTargetId = 0;
            _lastLockTickMs = 0;
        }
        RefreshMasterState();
    }

    public void Stop()
    {
        lock (_lock)
        {
            _active = false;
            _hotkeyToggleOn = false;
        }
        RefreshMasterState();
    }

    public void RefreshMasterState()
    {
        TargetSupportStatus? notify = null;
        string? transitionLog = null;

        lock (_lock)
        {
            string primary = _settings.PrimaryMaster.Trim();
            string backup = _settings.BackupMaster.Trim();

            var (pEnt, pAlive, pReason) = EvaluateMaster(primary);
            var (bEnt, bAlive, bReason) = EvaluateMaster(backup);

            string prevMaster = _activeMasterName;
            bool prevBackup = _usingBackup;
            string prevStatus = _masterStatusText;

            if (string.IsNullOrEmpty(primary) && string.IsNullOrEmpty(backup))
            {
                _activeMasterName = "";
                _usingBackup = false;
                _masterStatusText = "Master seçilmedi";
            }
            else if (!string.IsNullOrEmpty(primary))
            {
                bool stayOnBackup = _usingBackup && !_settings.ReturnToPrimaryWhenAlive && bAlive;
                if (pAlive && !stayOnBackup)
                {
                    _activeMasterName = pEnt!.Name;
                    _usingBackup = false;
                    _masterStatusText = _active && _settings.Enabled
                        ? "CANLI - Takip Ediliyor"
                        : "CANLI - Hazır";
                    if (prevBackup && !string.IsNullOrEmpty(prevMaster))
                        transitionLog = $"[TargetSupport] 1. Master ({pEnt.Name}) tekrar canlı, ana lidere dönüldü.";
                }
                else if (bAlive)
                {
                    _activeMasterName = bEnt!.Name;
                    _usingBackup = true;
                    _masterStatusText = pAlive
                        ? "YEDEK AKTİF - Takip Ediliyor"
                        : $"{pReason} - Yedeğe Geçildi ({bEnt.Name})";
                    if (!prevBackup)
                        transitionLog = $"[TargetSupport] 1. Master ({primary}) {pReason}; 2. Master ({bEnt.Name}) devraldı.";
                }
                else
                {
                    _activeMasterName = primary;
                    _usingBackup = false;
                    _masterStatusText = string.IsNullOrEmpty(backup)
                        ? $"{pReason} - Bekleniyor"
                        : $"{pReason} / Yedek ({backup}) {bReason}";
                }
            }
            else
            {
                if (bAlive)
                {
                    _activeMasterName = bEnt!.Name;
                    _usingBackup = true;
                    _masterStatusText = _active && _settings.Enabled
                        ? "CANLI - Takip Ediliyor (Yedek)"
                        : "CANLI - Hazır (Yedek)";
                }
                else
                {
                    _activeMasterName = backup;
                    _usingBackup = true;
                    _masterStatusText = $"{bReason} - Bekleniyor";
                }
            }

            string hotkeyText = BuildHotkeyStateTextLocked();
            notify = new TargetSupportStatus(_activeMasterName, _masterStatusText, _usingBackup, _lastTargetName, _lastTargetKind, hotkeyText);
        }

        if (transitionLog != null)
            _log?.Invoke(transitionLog);
        if (notify != null)
            StatusChanged?.Invoke(notify);
    }

    private (Entity? Entity, bool Available, string Reason) EvaluateMaster(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return (null, false, "YOK");

        var entity = _game.FindPlayer(name);
        if (entity == null)
            return (null, false, "GÖRÜŞ DIŞI");

        if (entity.IsDead)
            return (entity, false, "ÖLÜ");

        return (entity, true, "CANLI");
    }

    private void OnEntityTargeted(uint casterUid, uint targetUid, bool friendly)
    {
        if (targetUid == 0 || casterUid == 0 || targetUid == casterUid)
            return;

        if (!_active || !_settings.Enabled || !_isConnected())
            return;

        RefreshMasterState();

        string activeMasterName;
        lock (_lock)
            activeMasterName = _activeMasterName;

        if (string.IsNullOrEmpty(activeMasterName))
            return;

        var master = _game.FindPlayer(activeMasterName);
        if (master == null || master.IsDead || master.UniqueId != casterUid)
            return;

        if (!IsValidTarget(targetUid, out _))
            return;

        long now = Environment.TickCount64;
        lock (_lock)
        {
            // Master'ın son geçerli hedefini her zaman sakla (kısayola basıldığında anında kilitlemek için).
            _lastMasterTargetUid = targetUid;
            _lastMasterTargetTickMs = now;

            if (!IsHotkeyAllowingAutoLockLocked())
                return;
        }

        lock (_lock)
        {
            // Gecikme / soğuma yok: Master saldırdığı anda hedef alınır. Yalnızca zaten seçili aynı hedef tekrar gönderilmez.
            if (IsAlreadyLockedLocked(targetUid, now))
                return;
            CommitTargetLockLocked(targetUid, master.Name);
        }
    }

    private bool IsAlreadyLockedLocked(uint targetUid, long now) =>
        targetUid == _lastLockedTargetId &&
        _game.CurrentTargetId == targetUid &&
        now - _lastLockTickMs < SameTargetResendMs;

    private bool Invalid(string reason)
    {
        _lastInvalidReason = reason;
        return false;
    }

    private bool IsValidTarget(uint targetUid, out Entity? target)
    {
        target = null;
        _lastInvalidReason = "";
        if (targetUid == _game.Me.UniqueId)
            return Invalid("hedef kendi karakterin");

        target = _game.FindEntityById(targetUid);
        if (target == null)
        {
            if (_settings.PlayersOnly) return Invalid("hedef görüş listesinde yok ve 'sadece oyuncu' açık");
            return true; // spawn listesinde yok (ör. uzak): türü doğrulanamaz, yalnızca "sadece oyuncu" kapalıyken alınır
        }
        if (target.IsDead)
            return Invalid($"{target.Name} ölü");

        if (target.IsPlayer && _game.IsPartyMember(target.Name))
            return Invalid($"{target.Name} partide");

        if (_settings.PlayersOnly)
        {
            if (!target.IsPlayer) return Invalid($"{target.Name} oyuncu değil, 'sadece oyuncu' açık");
        }
        else
        {
            if (!target.IsPlayer && !target.IsMob) return Invalid($"{target.Name} oyuncu/mob değil");
        }

        if (!TargetSupportRange.IsInRange(_settings, _game.Me.Position, target.Position))
            return Invalid($"{target.Name} menzil dışı ({_game.Me.Position.DistanceTo(target.Position):0} m > {_settings.MaxRangeMeters} m)");
        return true;
    }

    private void CommitTargetLockLocked(uint targetUid, string masterName)
    {
        if (!IsValidTarget(targetUid, out var target))
            return;

        string targetKind = target == null ? "?" : target.IsPlayer ? "Oyuncu" : "Mob";
        string targetName = string.IsNullOrEmpty(target?.Name) ? $"0x{targetUid:X8}" : target.Name;

        _lastLockedTargetId = targetUid;
        _lastLockTickMs = Environment.TickCount64;
        _lastTargetName = targetName;
        _lastTargetKind = targetKind;
        var snapshot = new TargetSupportStatus(_activeMasterName, _masterStatusText, _usingBackup, _lastTargetName, _lastTargetKind, BuildHotkeyStateTextLocked());

        _sendToServer(new Packet(ClientSelect).WriteUInt(targetUid));
        _game.CurrentTargetId = targetUid;
        if (target != null)
            _game.RaiseTargetChanged(target);

        _log?.Invoke($"[TargetSupport] Hedef kilitlendi: {targetName} ({targetKind}, UID 0x{targetUid:X8}) — Master: {masterName}");
        StatusChanged?.Invoke(snapshot);
    }

    public void Dispose()
    {
        Stop();
        _hotkeyMonitor.Pressed -= OnHotkeyPressed;
        _hotkeyMonitor.Released -= OnHotkeyReleased;
        _hotkeyMonitor.Dispose();
        _game.EntitiesChanged -= RefreshMasterState;
        _game.EntityStateChanged -= OnEntityStateChanged;
        _game.PartyChanged -= RefreshMasterState;
        _game.EntityTargeted -= OnEntityTargeted;
    }
}
