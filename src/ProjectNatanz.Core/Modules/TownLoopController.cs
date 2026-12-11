using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.Protocol;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Modules;

/// <summary>
/// Envanter dolunca veya silah dayanıklılığı düşünce Return Scroll ile şehre döner,
/// Depocu NPC'ye eşyaları bırakır (0x7034) ve Demirci NPC'de tüm ekipmanı tamir ettirir (0x703E).
/// Şehre dönüş yolunda yürüme rotası (script) olmadığından iş bitince bot durur ve kullanıcıya bildirir.
/// </summary>
public sealed class TownLoopController : IBotModule
{
    private const int TickIntervalMs = 500;
    private const byte WeaponSlot = 6;

    private enum Stage { Idle, WaitingTeleport, GoStorage, OpenStorage, Depositing, GoSmith, Repair, Done }

    private readonly GameState _game;
    private readonly PickupSettings _settings;
    private readonly Func<bool> _isConnected;
    private readonly Action<Packet> _send;
    private readonly Action<string>? _log;
    private readonly Timer _timer;
    private int _ticking;
    private bool _active;
    private Stage _stage = Stage.Idle;
    private long _stageSinceMs, _lastStepMs;
    private bool _needRepair, _needStorage;
    private uint _npcUid;

    /// <summary>Şehir döngüsü tamamlandığında (veya başarısız olduğunda) çağrılır.</summary>
    public event Action<string>? Finished;

    public string Name => "Şehir Döngüsü";
    public bool AlwaysActiveWhenConnected => false;

    /// <summary>Döngü aktifken saldırı ve toplama bekler.</summary>
    public bool IsBusy => _active && _stage != Stage.Idle;

    public TownLoopController(GameState game, PickupSettings settings, Func<BotProxy?> getProxy, Action<string>? log = null)
    {
        _game = game;
        _settings = settings;
        _isConnected = () => getProxy()?.Agent != null;
        _send = p => getProxy()?.SendToServer(p);
        _log = log;
        _timer = new Timer(_ => Tick(), null, Timeout.Infinite, Timeout.Infinite);
        _game.Teleported += OnTeleported;
    }

    public void Start()
    {
        _active = true;
        SetStage(Stage.Idle);
        _timer.Change(TickIntervalMs, TickIntervalMs);
    }

    public void Stop()
    {
        _active = false;
        SetStage(Stage.Idle);
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>Arayüzdeki "Şehre Dön" butonu: Return Scroll kullanır (döngü başlatmadan).</summary>
    public bool UseReturnScroll()
    {
        var scroll = _game.FindConsumable(ConsumableKind.ReturnScroll);
        if (scroll?.Info == null)
        {
            _log?.Invoke("[Şehir] Envanterde Return Scroll bulunamadı.");
            return false;
        }
        _send(GamePackets.UseItem(scroll));
        _log?.Invoke($"[Şehir] Return Scroll kullanıldı (slot {scroll.Slot}).");
        return true;
    }

    private void OnTeleported()
    {
        if (_active && _stage == Stage.WaitingTeleport)
            SetStage(_needStorage ? Stage.GoStorage : Stage.GoSmith);
    }

    private void SetStage(Stage s)
    {
        _stage = s;
        _stageSinceMs = Environment.TickCount64;
        _npcUid = 0;
    }

    private void Finish(string message)
    {
        SetStage(Stage.Idle);
        _log?.Invoke($"[Şehir] {message}");
        Finished?.Invoke(message);
    }

    internal void Tick()
    {
        if (!_active || Interlocked.Exchange(ref _ticking, 1) != 0) return;
        try
        {
            if (!_isConnected() || !_game.InGame || !_game.Me.IsAlive) return;
            long now = Environment.TickCount64;
            long inStage = now - _stageSinceMs;

            switch (_stage)
            {
                case Stage.Idle:
                    CheckTriggers();
                    break;

                case Stage.WaitingTeleport:
                    if (inStage > 60_000) Finish("Return Scroll ile ışınlanma 60 sn içinde gerçekleşmedi.");
                    break;

                case Stage.GoStorage:
                    if (WalkToNpc("WAREHOUSE", now, inStage, out var storageNpc))
                    {
                        _npcUid = storageNpc!.UniqueId;
                        _game.StorageLoaded = false;
                        _send(GamePackets.Select(_npcUid));
                        _send(GamePackets.NpcTalk(_npcUid, 3));
                        _send(GamePackets.StorageOpen(_npcUid));
                        _stage = Stage.OpenStorage;
                        _stageSinceMs = now;
                    }
                    break;

                case Stage.OpenStorage:
                    if (_game.StorageLoaded) { _stage = Stage.Depositing; _stageSinceMs = now; }
                    else if (inStage > 8000) Next("Depo açılamadı (8 sn).");
                    break;

                case Stage.Depositing:
                    if (now - _lastStepMs < 450) break;
                    if (!DepositOne()) Next("Eşyalar bankaya aktarıldı.");
                    _lastStepMs = now;
                    break;

                case Stage.GoSmith:
                    if (!_needRepair) { Finish(Summary()); break; }
                    if (WalkToNpc("SMITH", now, inStage, out var smith))
                    {
                        _send(GamePackets.Select(smith!.UniqueId));
                        _send(GamePackets.NpcTalk(smith.UniqueId, 1));
                        _send(GamePackets.RepairAll(smith.UniqueId));
                        _npcUid = smith.UniqueId;
                        _stage = Stage.Repair;
                        _stageSinceMs = now;
                    }
                    break;

                case Stage.Repair:
                    if (inStage > 1500)
                    {
                        _send(GamePackets.NpcClose(_npcUid));
                        _needRepair = false;
                        Finish(Summary());
                    }
                    break;
            }
        }
        catch (Exception ex)
        {
            _log?.Invoke($"[Şehir] Hata: {ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _ticking, 0);
        }
    }

    private void Next(string message)
    {
        _log?.Invoke($"[Şehir] {message}");
        if (_npcUid != 0) _send(GamePackets.NpcClose(_npcUid));
        _needStorage = false;
        SetStage(Stage.GoSmith);
    }

    private static string Summary() =>
        "Şehir işlemleri bitti. \"Alana dönüş\" kapalıysa otomasyon durur; karakteri alana götürüp Botu Başlat'a basın.";

    private bool BagFull => _settings.TownWhenInventoryFull && _game.FreeBagSlots() <= Math.Max(0, _settings.FreeSlotThreshold);

    private bool WeaponBroken
    {
        get
        {
            if (!_settings.TownWhenWeaponBroken) return false;
            lock (_game.InventoryLock)
            {
                return _game.Inventory.TryGetValue(WeaponSlot, out var weapon) && weapon.Info != null &&
                       weapon.Durability <= (uint)Math.Max(0, _settings.DurabilityThreshold);
            }
        }
    }

    /// <summary>Çanta hâlâ dolu veya silah hâlâ kırık: alana dönmek anlamsız.</summary>
    public bool NeedsTown => BagFull || WeaponBroken;

    private void CheckTriggers()
    {
        bool full = BagFull;
        bool broken = WeaponBroken;
        if (!full && !broken) return;

        _needStorage = full && _settings.StoreToBank;
        _needRepair = (broken || full) && _settings.RepairInTown;
        string reason = full ? "Çanta doldu" : "Silah dayanıklılığı kritik";
        _log?.Invoke($"[Şehir] {reason}: şehre dönülüyor.");
        if (!UseReturnScroll())
        {
            Finish("Return Scroll yok; şehir döngüsü iptal.");
            return;
        }
        SetStage(Stage.WaitingTeleport);
    }

    /// <summary>Kod adında <paramref name="npcKey"/> geçen en yakın NPC'ye düz çizgide yürür. Yakınsa true.</summary>
    private bool WalkToNpc(string npcKey, long now, long inStage, out Entity? npc)
    {
        npc = _game.GetEntitiesSnapshot(e => e.Kind == EntityKind.Npc &&
                                             e.CodeName.Contains(npcKey, StringComparison.OrdinalIgnoreCase) &&
                                             !e.CodeName.Contains("FORTRESS", StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => _game.Me.Position.IsValid && e.Position.IsValid ? _game.Me.Position.DistanceTo(e.Position) : 0)
            .FirstOrDefault();

        if (npc == null)
        {
            if (inStage > 15_000)
            {
                string label = npcKey == "SMITH" ? "Demirci" : "Depocu";
                if (npcKey == "SMITH") Finish($"{label} NPC görüş alanında bulunamadı.");
                else Next($"{label} NPC görüş alanında bulunamadı.");
            }
            return false;
        }

        var me = _game.Me.Position;
        if (!me.IsValid || !npc.Position.IsValid || me.DistanceTo(npc.Position) <= 4f)
            return true;

        if (inStage > 90_000)
        {
            Finish($"{npc.Name} NPC'sine 90 sn içinde ulaşılamadı.");
            return false;
        }
        if (now - _lastStepMs > 2000)
        {
            _send(GamePackets.Move(GamePackets.PointTowards(me, npc.Position, 2.5f)));
            _lastStepMs = now;
        }
        return false;
    }

    /// <summary>Bir eşyayı bankaya aktarır. Aktarılacak eşya veya boş depo slotu kalmadıysa false.</summary>
    private bool DepositOne()
    {
        InventoryItem? item;
        byte freeStorageSlot;
        lock (_game.InventoryLock)
        {
            item = _game.Inventory.Values
                .Where(i => i.Slot >= GameState.FirstBagSlot && i.Info != null)
                .Where(i => i.Info!.ConsumableKind == ConsumableKind.None && !i.Info.IsAmmo && !i.Info.IsQuestItem &&
                            !(i.Info.TypeId1 == 3 && i.Info.TypeId2 == 2)) // pet/COS eşyalarını bırakma
                .OrderBy(i => i.Slot)
                .FirstOrDefault();
            if (item == null) return false;

            int size = _game.StorageSize == 0 ? 150 : _game.StorageSize;
            int free = Enumerable.Range(0, size).FirstOrDefault(s => !_game.StorageUsedSlots.Contains((byte)s), -1);
            if (free < 0) return false;
            freeStorageSlot = (byte)free;
            _game.StorageUsedSlots.Add(freeStorageSlot);
            _game.Inventory.Remove(item.Slot);
        }

        _send(GamePackets.StoreItem(item.Slot, freeStorageSlot, _npcUid));
        _log?.Invoke($"[Şehir] Bankaya: {item.Info!.DisplayName} (slot {item.Slot} -> depo {freeStorageSlot})");
        return true;
    }

    public void Dispose()
    {
        Stop();
        _game.Teleported -= OnTeleported;
        _timer.Dispose();
    }
}
