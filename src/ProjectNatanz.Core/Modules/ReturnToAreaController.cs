using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.Protocol;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Modules;

/// <summary>
/// Kasılma alanından uzaklaşınca (ölüm, şehre dönüş, yeniden giriş) geri döner. Sıra:
/// 1) ölümde Reverse Scroll "öldüğün yer"; 2) alana en yakın harita noktasına Reverse + kayıtlı yol;
/// 3) Reverse yoksa ve yol şehirden kayıtlıysa yürüyerek; 4) hiçbiri olmazsa alarm.
/// Yürürken takılırsa 2-3 m geri / sağ / sol dener; olmazsa Return Scroll ile baştan başlar, o da olmazsa alarm.
/// </summary>
public sealed class ReturnToAreaController : IBotModule
{
    private const int TickIntervalMs = 500;
    private const float AreaMarginMeters = 40f;
    private const float WalkStraightMeters = 80f;
    private const float JoinRouteMeters = 80f;
    private const float ReachedMeters = 3.5f;
    private const float RecordSpacingMeters = 6f;
    private const float NudgeMeters = 2.5f;
    private const int OutsideBeforeReturnMs = 4000;
    private const int ResurrectDelayMs = 6000;
    private const int ForgetDeathMs = 60_000;
    private const int AfterTeleportMs = 3000;
    private const int ReverseTimeoutMs = 20_000;
    private const int ReturnTimeoutMs = 75_000;
    private const int NoProgressMs = 5000;
    private const int TeleportTimeoutMs = 20_000;

    private enum Method { DeathPoint, ReverseToMap, TownWalk }
    private enum Stage { Idle, Casting, Walking, UsingTeleport, ReturningToRestart, Failed }
    internal enum Nudge { Back, Right, Left }

    private readonly GameState _game;
    private readonly RouteSettings _route;
    private readonly AttackSettings _attack;
    private readonly Func<bool> _isConnected;
    private readonly Action<Packet> _send;
    private readonly Action<string>? _log;
    private readonly Timer _timer;
    private readonly Timer _recordTimer;
    private readonly object _sync = new();
    private int _ticking;
    private bool _active;

    private Stage _stage = Stage.Idle;
    private long _stageSinceMs;
    private readonly Queue<Method> _methods = new();
    private int _castTimeoutMs;
    private long _teleportedAtMs;
    private long _outsideSinceMs;
    private long _deadSinceMs;
    private bool _died;
    private bool _resurrectSent;

    private List<RoutePoint> _path = new();
    private int _pathIndex;
    private long _lastMoveMs, _progressMs;
    private float _bestDistance;
    private int _nudges;
    private bool _restarted;

    // Kayıt
    private List<RoutePoint>? _recording;
    private bool _recordStartsInTown = true;
    private uint _recordReverseId;

    public string Name => "Alana Dönüş";
    public bool AlwaysActiveWhenConnected => false;

    /// <summary>Dönüş sürerken saldırı ve toplama bekler.</summary>
    public bool IsBusy => _active && _stage is Stage.Casting or Stage.Walking or Stage.UsingTeleport or Stage.ReturningToRestart;
    /// <summary>Şehir döngüsü sürerken dönüş başlamaz.</summary>
    public Func<bool>? IsPaused { get; set; }
    /// <summary>Media.pk2'deki Reverse harita noktaları.</summary>
    public Func<IReadOnlyList<ReverseMapPoint>>? MapPoints { get; set; }
    /// <summary>Alana dönülemedi (alarm).</summary>
    public event Action<string>? Failed;
    /// <summary>Kayıt nokta sayısı veya durumu değişti.</summary>
    public event Action? RouteChanged;

    public bool IsRecording => _recording != null;
    public int RecordedCount
    {
        get { lock (_sync) return _recording?.Count ?? 0; }
    }

    public ReturnToAreaController(GameState game, RouteSettings route, AttackSettings attack, Func<BotProxy?> getProxy, Action<string>? log = null)
        : this(game, route, attack, () => getProxy()?.Agent != null, p => getProxy()?.SendToServer(p), log)
    {
    }

    public ReturnToAreaController(GameState game, RouteSettings route, AttackSettings attack, Func<bool> isConnected, Action<Packet> send, Action<string>? log = null)
    {
        _game = game;
        _route = route;
        _attack = attack;
        _isConnected = isConnected;
        _send = send;
        _log = log;
        _timer = new Timer(_ => Tick(), null, Timeout.Infinite, Timeout.Infinite);
        _recordTimer = new Timer(_ => RecordTick(), null, Timeout.Infinite, Timeout.Infinite);
        _game.Teleported += OnTeleported;
        _game.MeDied += OnMeDied;
    }

    public void Start()
    {
        _active = true;
        _outsideSinceMs = 0;
        SetStage(Stage.Idle);
        _timer.Change(TickIntervalMs, TickIntervalMs);
    }

    public void Stop()
    {
        _active = false;
        SetStage(Stage.Idle);
        _died = false;
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
    }

    private void OnTeleported() => _teleportedAtMs = Environment.TickCount64;

    private void OnMeDied()
    {
        _died = true;
        _resurrectSent = false;
        _deadSinceMs = Environment.TickCount64;
        if (_active) SetStage(Stage.Idle);
    }

    private void SetStage(Stage stage)
    {
        _stage = stage;
        _stageSinceMs = Environment.TickCount64;
    }

    private Position Center =>
        new(_attack.CenterXSector, _attack.CenterYSector, _attack.CenterX, _attack.CenterY, _attack.CenterZ);

    private float AreaDistance => Math.Max(5, _attack.RadiusMeters) + AreaMarginMeters;

    // ---- Dönüş ----

    internal void Tick()
    {
        if (!_active || Interlocked.Exchange(ref _ticking, 1) != 0) return;
        try
        {
            if (!_route.ReturnEnabled)
            {
                if (_stage != Stage.Idle) SetStage(Stage.Idle);
                return;
            }
            if (!_isConnected() || !_game.InGame) return;
            long now = Environment.TickCount64;
            var me = _game.Me;
            if (!me.IsAlive)
            {
                if (_route.ResurrectInTown && _died && !_resurrectSent && now - _deadSinceMs > ResurrectDelayMs)
                {
                    _resurrectSent = true;
                    _send(GamePackets.ResurrectAtSpecifiedPoint());
                    _log?.Invoke("[Dönüş] Karakter öldü: şehirde diriliniyor.");
                }
                return;
            }
            if (IsPaused?.Invoke() == true) return;
            var center = Center;
            var pos = me.LivePosition;
            if (!center.IsValid || !pos.IsValid || now - _teleportedAtMs < AfterTeleportMs) return;

            switch (_stage)
            {
                case Stage.Idle:
                    CheckOutside(pos, center, now);
                    break;
                case Stage.Casting:
                    if (_teleportedAtMs > _stageSinceMs) OnArrivedByScroll(pos, center, now);
                    else if (now - _stageSinceMs > _castTimeoutMs)
                    {
                        _log?.Invoke("[Dönüş] Scroll ile ışınlanma gerçekleşmedi.");
                        NextMethod();
                    }
                    break;
                case Stage.Walking:
                    Walk(pos, center, now);
                    break;
                case Stage.UsingTeleport:
                    if (_teleportedAtMs > _stageSinceMs) ContinuePath(now);
                    else if (now - _stageSinceMs > TeleportTimeoutMs) Stuck(pos, "Teleport gerçekleşmedi");
                    break;
                case Stage.ReturningToRestart:
                    if (_teleportedAtMs > _stageSinceMs)
                    {
                        PlanMethods(afterDeath: false);
                        NextMethod();
                    }
                    else if (now - _stageSinceMs > ReturnTimeoutMs) Fail("Return Scroll çalışmadı");
                    break;
                case Stage.Failed:
                    if (pos.DistanceTo(center) <= AreaDistance) SetStage(Stage.Idle);
                    break;
            }
        }
        catch (Exception ex)
        {
            _log?.Invoke($"[Dönüş] Hata: {ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _ticking, 0);
        }
    }

    private void CheckOutside(Position pos, Position center, long now)
    {
        float distance = pos.DistanceTo(center);
        if (distance <= AreaDistance)
        {
            _outsideSinceMs = 0;
            // Dirilince HP, şehre ışınlanmadan önce gelebilir: ölüm bilgisi hemen silinmez.
            if (now - _deadSinceMs > ForgetDeathMs) _died = false;
            return;
        }
        if (_outsideSinceMs == 0) _outsideSinceMs = now;
        if (now - _outsideSinceMs < OutsideBeforeReturnMs) return;

        _outsideSinceMs = 0;
        _restarted = false;
        bool afterDeath = _died;
        _died = false;
        // Alanın hemen dışındayız: scroll harcamadan düz yürü.
        if (!afterDeath && distance <= WalkStraightMeters)
        {
            _methods.Clear();
            StartPath(new List<RoutePoint>(), now);
            return;
        }
        _log?.Invoke($"[Dönüş] Kasılma alanı {distance:0} m uzakta, geri dönülüyor.");
        PlanMethods(afterDeath);
        NextMethod();
    }

    private void PlanMethods(bool afterDeath)
    {
        _methods.Clear();
        if (afterDeath) _methods.Enqueue(Method.DeathPoint);
        _methods.Enqueue(Method.ReverseToMap);
        if (_route.StartsInTown && _route.Points.Count > 0) _methods.Enqueue(Method.TownWalk);
    }

    private void NextMethod()
    {
        while (_methods.Count > 0)
        {
            if (TryBegin(_methods.Dequeue())) return;
        }
        Fail("Kullanılabilir dönüş yolu yok (Reverse Scroll / kayıtlı yol)");
    }

    private bool TryBegin(Method method)
    {
        if (method == Method.TownWalk)
        {
            int join = NearestPoint(_route.Points, _game.Me.LivePosition, JoinRouteMeters);
            if (join >= 0)
            {
                _log?.Invoke("[Dönüş] Kayıtlı yoldan yürünüyor.");
                StartPath(_route.Points.Skip(join).ToList(), Environment.TickCount64);
                return true;
            }
            // Yolun yanında değiliz: önce şehre dön.
            if (!UseReturnScroll()) return false;
            Cast(ReturnTimeoutMs);
            return true;
        }

        var scroll = _game.FindConsumable(ConsumableKind.ReverseScroll);
        if (scroll?.Info == null) return false;
        if (method == Method.DeathPoint)
        {
            _send(GamePackets.UseReverseScroll(scroll, GamePackets.ReverseDeathPoint));
            _log?.Invoke("[Dönüş] Reverse Scroll: öldüğün yer.");
        }
        else
        {
            uint mapId = _route.ReverseMapId != 0 ? _route.ReverseMapId : NearestMapPoint();
            if (mapId == 0) return false;
            _send(GamePackets.UseReverseScroll(scroll, GamePackets.ReverseMapLocation, mapId));
            _log?.Invoke($"[Dönüş] Reverse Scroll: harita noktası {mapId}.");
        }
        Cast(ReverseTimeoutMs);
        return true;
    }

    private void Cast(int timeoutMs)
    {
        _castTimeoutMs = timeoutMs;
        SetStage(Stage.Casting);
    }

    /// <summary>Alana en yakın harita noktası; oradan yürünemeyecekse (yola ve alana uzak) 0.</summary>
    private uint NearestMapPoint()
    {
        var center = Center;
        var best = MapPoints?.Invoke()
            .Where(m => !m.Position.IsDungeon)
            .OrderBy(m => m.Position.DistanceTo(center))
            .FirstOrDefault();
        if (best == null) return 0;
        bool useful = best.Position.DistanceTo(center) <= AreaDistance + WalkStraightMeters ||
                      NearestPoint(_route.Points, best.Position, JoinRouteMeters) >= 0;
        return useful ? best.Id : 0;
    }

    private void OnArrivedByScroll(Position pos, Position center, long now)
    {
        if (pos.DistanceTo(center) <= AreaDistance)
        {
            Arrived();
            return;
        }
        // İndiğimiz yere en yakın noktadan yola katıl.
        int join = NearestPoint(_route.Points, pos, JoinRouteMeters);
        if (join >= 0)
        {
            StartPath(_route.Points.Skip(join).ToList(), now);
        }
        else if (pos.DistanceTo(center) <= AreaDistance + WalkStraightMeters)
        {
            StartPath(new List<RoutePoint>(), now);
        }
        else
        {
            _log?.Invoke("[Dönüş] İnilen nokta kayıtlı yola ve alana uzak.");
            NextMethod();
        }
    }

    /// <summary>Verilen konuma en yakın yol noktasının sırası; sınırdan uzaksa -1.</summary>
    internal static int NearestPoint(IReadOnlyList<RoutePoint> points, Position pos, float maxMeters)
    {
        int best = -1;
        float bestDistance = maxMeters;
        for (int i = 0; i < points.Count; i++)
        {
            float d = points[i].Position.DistanceTo(pos);
            if (d <= bestDistance)
            {
                best = i;
                bestDistance = d;
            }
        }
        return best;
    }

    private void StartPath(List<RoutePoint> path, long now)
    {
        _path = path;
        _pathIndex = 0;
        _nudges = 0;
        ContinuePath(now);
    }

    private void ContinuePath(long now)
    {
        _bestDistance = float.MaxValue;
        _progressMs = now;
        _lastMoveMs = 0;
        SetStage(Stage.Walking);
    }

    private void Walk(Position pos, Position center, long now)
    {
        bool onPath = _pathIndex < _path.Count;
        // Yolun sonunda (veya yol yoksa) alan merkezine yürünür; alanın içine girmek yeter.
        if (!onPath && pos.DistanceTo(center) <= Math.Max(5, _attack.RadiusMeters) * 0.8f)
        {
            Arrived();
            return;
        }
        var target = onPath ? _path[_pathIndex].Position : center;
        float distance = pos.DistanceTo(target);
        if (onPath && distance <= ReachedMeters)
        {
            var point = _path[_pathIndex++];
            if (point.IsTeleport) UseTeleport(point);
            else ContinuePath(now);
            return;
        }
        if (distance > 400f)
        {
            Stuck(pos, "Yol noktası çok uzakta");
            return;
        }
        if (distance < _bestDistance - 1f)
        {
            if (_bestDistance != float.MaxValue) _nudges = 0;
            _bestDistance = distance;
            _progressMs = now;
        }
        else if (now - _progressMs > NoProgressMs)
        {
            Stuck(pos, "Takılma");
            return;
        }
        if (now - _lastMoveMs < 1200) return;
        _lastMoveMs = now;
        _send(GamePackets.Move(distance > 100f ? GamePackets.PointTowards(pos, target, distance - 60f) : target));
    }

    private void UseTeleport(RoutePoint point)
    {
        var gate = _game.GetEntitiesSnapshot(e => e.RefObjId == point.TeleportRefObjId).FirstOrDefault();
        if (gate == null)
        {
            Stuck(_game.Me.LivePosition, "Teleport NPC'si görünmüyor");
            return;
        }
        SetStage(Stage.UsingTeleport);
        _send(GamePackets.Select(gate.UniqueId));
        _send(GamePackets.Teleport(gate.UniqueId, point.TeleportData));
    }

    private void Stuck(Position pos, string reason)
    {
        long now = Environment.TickCount64;
        var target = _pathIndex < _path.Count ? _path[_pathIndex].Position : Center;
        if (_nudges < 3 && pos.IsValid && !pos.IsDungeon && pos.DistanceTo(target) <= 400f)
        {
            var side = (Nudge)_nudges++;
            _log?.Invoke($"[Dönüş] {reason}: {side switch { Nudge.Back => "geri", Nudge.Right => "sağa", _ => "sola" }} çekiliniyor.");
            _send(GamePackets.Move(NudgePosition(pos, target, side)));
            ContinuePath(now);
            // Çekilme hareketi bitmeden yeni yürüme komutu verilmez.
            _lastMoveMs = now + 800;
            return;
        }
        if (!_restarted && UseReturnScroll())
        {
            _restarted = true;
            _log?.Invoke($"[Dönüş] {reason}: Return Scroll ile baştan başlanıyor.");
            SetStage(Stage.ReturningToRestart);
            return;
        }
        Fail($"{reason}, aşılamadı");
    }

    /// <summary>Hedefe bakış yönüne göre 2-3 m geri / sağ / sol.</summary>
    internal static Position NudgePosition(Position from, Position toward, Nudge side)
    {
        var a = from.ToWorld();
        var b = toward.ToWorld();
        float dx = b.X - a.X, dy = b.Y - a.Y;
        float length = MathF.Sqrt(dx * dx + dy * dy);
        if (length < 0.01f) (dx, dy, length) = (1f, 0f, 1f);
        dx /= length;
        dy /= length;
        var (ox, oy) = side switch { Nudge.Back => (-dx, -dy), Nudge.Right => (dy, -dx), _ => (-dy, dx) };
        return Position.FromWorld(a.X + ox * NudgeMeters, a.Y + oy * NudgeMeters, from.Z);
    }

    private bool UseReturnScroll()
    {
        var scroll = _game.FindConsumable(ConsumableKind.ReturnScroll);
        if (scroll?.Info == null) return false;
        _send(GamePackets.UseItem(scroll));
        return true;
    }

    private void Arrived()
    {
        SetStage(Stage.Idle);
        _log?.Invoke("[Dönüş] Kasılma alanına dönüldü.");
    }

    private void Fail(string reason)
    {
        SetStage(Stage.Failed);
        _log?.Invoke($"[ALARM] Kasılma alanına dönülemedi: {reason}.");
        Failed?.Invoke(reason);
    }

    // ---- Yol kaydı ----

    public void StartRecording()
    {
        lock (_sync)
        {
            _recording = new List<RoutePoint>();
            _recordStartsInTown = true;
            _recordReverseId = 0;
        }
        _recordTimer.Change(0, 400);
        _log?.Invoke("[Yol] Kayıt başladı. Şehirden yürüyün ya da önce Reverse Scroll kullanın.");
        RouteChanged?.Invoke();
    }

    /// <summary>Kaydı bitirir; en az iki nokta varsa ayara yazar.</summary>
    public bool StopRecording()
    {
        _recordTimer.Change(Timeout.Infinite, Timeout.Infinite);
        bool saved = false;
        lock (_sync)
        {
            if (_recording is { Count: >= 2 })
            {
                _route.Points = _recording;
                _route.StartsInTown = _recordStartsInTown;
                _route.ReverseMapId = _recordReverseId;
                saved = true;
            }
            _recording = null;
        }
        _log?.Invoke(saved ? $"[Yol] Kayıt tamamlandı: {_route.Points.Count} nokta." : "[Yol] Kayıt çok kısa, kaydedilmedi.");
        RouteChanged?.Invoke();
        return saved;
    }

    internal void RecordTick()
    {
        var pos = _game.Me.LivePosition;
        if (!_game.InGame || !_game.Me.IsAlive || !pos.IsValid) return;
        lock (_sync)
        {
            if (_recording == null) return;
            var last = _recording.Count > 0 ? _recording[^1] : null;
            // Teleport noktasından sonra varış yerindeki ilk konum her zaman eklenir.
            if (last != null && last.Position.DistanceTo(pos) < (last.IsTeleport ? 1f : RecordSpacingMeters)) return;
            _recording.Add(RoutePoint.At(pos));
        }
        RouteChanged?.Invoke();
    }

    /// <summary>Kayıt sırasında client'ın scroll ve teleport paketlerini yola işler.</summary>
    public void OnClientPacket(Packet packet)
    {
        if (_recording == null) return;
        if (packet.Opcode != AgentOpcodes.ClientUseItem && packet.Opcode != AgentOpcodes.ClientTeleport) return;
        var p = packet.Clone();
        lock (_sync)
        {
            if (_recording == null) return;
            if (p.Opcode == AgentOpcodes.ClientUseItem && p.Remaining >= 3)
            {
                p.ReadByte(); // slot
                ushort type = p.ReadUShort();
                if (IsScroll(type, 3))
                {
                    byte option = p.Remaining >= 1 ? p.ReadByte() : (byte)0;
                    _recordReverseId = option == GamePackets.ReverseMapLocation && p.Remaining >= 4 ? p.ReadUInt() : 0;
                    _recordStartsInTown = false;
                    _recording.Clear();
                }
                else if (IsScroll(type, 1))
                {
                    _recordStartsInTown = true;
                    _recordReverseId = 0;
                    _recording.Clear();
                }
            }
            else if (p.Opcode == AgentOpcodes.ClientTeleport && p.Remaining >= 4)
            {
                var gate = _game.FindEntityById(p.ReadUInt());
                var pos = _game.Me.LivePosition;
                if (gate == null || !pos.IsValid) return;
                var point = RoutePoint.At(pos);
                point.TeleportRefObjId = gate.RefObjId;
                point.TeleportData = p.ReadBytes(p.Remaining);
                _recording.Add(point);
                _log?.Invoke($"[Yol] Teleport kaydedildi: {gate.Name}");
            }
        }
        RouteChanged?.Invoke();
    }

    /// <summary>0x704C tür bayrağı: TypeID 3/3/3/<paramref name="typeId4"/> (1 = Return, 3 = Reverse Scroll).</summary>
    internal static bool IsScroll(ushort typeFlag, int typeId4) =>
        (typeFlag >> 2 & 0x7) == 3 && (typeFlag >> 5 & 0x3) == 3 && (typeFlag >> 7 & 0xF) == 3 && typeFlag >> 11 == typeId4;

    public void Dispose()
    {
        Stop();
        _game.Teleported -= OnTeleported;
        _game.MeDied -= OnMeDied;
        _timer.Dispose();
        _recordTimer.Dispose();
    }
}
