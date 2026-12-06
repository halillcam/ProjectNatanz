namespace ProjectNatanz.Core.State;

public sealed class Character
{
    /// <summary>Hız paketi (0x30D0) gelene kadar kullanılan varsayılan koşu hızı (bölge içi birim / sn).</summary>
    public const float DefaultRunSpeed = 50f;

    private readonly object _motionLock = new();
    private Position _moveFrom;
    private Position _moveTo;
    private DateTime _moveStartUtc;
    private bool _moving;

    public uint UniqueId { get; set; }
    public string Name { get; set; } = "";
    public byte Level { get; set; }
    public uint Hp { get; set; }
    public uint MaxHp { get; set; }
    public uint Mp { get; set; }
    public uint MaxMp { get; set; }
    public uint BadStatus { get; set; }

    /// <summary>Son bilinen konum; hareket sırasında sunucunun bildirdiği hedef noktadır.</summary>
    public Position Position { get; set; }

    /// <summary>Koşu hızı (bölge içi birim / sn; dünya birimi için 10'a bölünür).</summary>
    public float RunSpeed { get; set; } = DefaultRunSpeed;

    public ulong Gold { get; set; }
    public uint SkillPoints { get; set; }
    /// <summary>Berserk (Hwan) dolum sayısı (0..5).</summary>
    public byte Berserk { get; set; }
    /// <summary>Kendi PvP pelerinimiz / event takımımız (0x3013 offset 59): 0 = yok, 1 = kırmızı, 3 = mavi.</summary>
    public byte PvpCape { get; set; }
    public bool IsAlive => Hp > 0;
    public bool HasBadStatus => BadStatus != 0;

    public int HpPercent => MaxHp == 0 ? 0 : (int)((ulong)Hp * 100 / MaxHp);
    public int MpPercent => MaxMp == 0 ? 0 : (int)((ulong)Mp * 100 / MaxMp);

    /// <summary>
    /// Anlık tahmini konum: yürürken başlangıç → hedef arasında koşu hızıyla ilerletilir,
    /// hedefe varınca (veya zindanda) <see cref="Position"/> ile aynıdır.
    /// </summary>
    public Position LivePosition => EstimatePosition(DateTime.UtcNow);

    /// <summary>Hareket başladı (0xB021): <see cref="Position"/> hedefe ayarlanır, ara konumlar tahmin edilir.</summary>
    public void BeginMove(Position from, Position to)
    {
        lock (_motionLock)
        {
            Position = to;
            bool canInterpolate = from.IsValid && to.IsValid && !from.IsDungeon && !to.IsDungeon;
            _moving = canInterpolate;
            _moveFrom = from;
            _moveTo = to;
            _moveStartUtc = DateTime.UtcNow;
        }
    }

    public Position EstimatePosition(DateTime utcNow)
    {
        lock (_motionLock)
        {
            var current = Position;
            // Konum başka bir yoldan değiştiyse (teleport, yeniden giriş) eski hareket geçersizdir.
            if (!_moving || current != _moveTo) return current;

            var a = _moveFrom.ToWorld();
            var b = _moveTo.ToWorld();
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float distance = MathF.Sqrt(dx * dx + dy * dy);
            float worldSpeed = Math.Max(RunSpeed, 1f) / 10f;
            float elapsed = (float)(utcNow - _moveStartUtc).TotalSeconds;
            if (distance < 0.01f || elapsed * worldSpeed >= distance)
            {
                _moving = false;
                return current;
            }

            float t = Math.Max(0f, elapsed * worldSpeed / distance);
            return Position.FromWorld(a.X + dx * t, a.Y + dy * t, _moveTo.Z);
        }
    }
}
