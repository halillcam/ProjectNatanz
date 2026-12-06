using System.Diagnostics;
using ProjectNatanz.Core.Network;
using static ProjectNatanz.Core.Protocol.AgentOpcodes;

namespace ProjectNatanz.Core.Modules.Targeting;

/// <summary>
/// Akıllı Target Enemy tuşu: client'ın 0x7045 [uid] seçim paketi kısa süre (HoldMs) tutulur.
/// Bu sürede Target Enemy tuşu basılırsa (veya tuş paketten hemen önce basılmışsa) uid, seçiciden gelen en iyi
/// adayla değiştirilip iletilir; tuş gelmezse (fareyle seçim) paket olduğu gibi iletilir. Her basış ayrı karardır.
/// </summary>
public sealed class SmartTargetKeyInterceptor : IClientPacketInterceptor, IDisposable
{
    /// <summary>Tuş paketten önce görülürse en fazla bu kadar eski basış o pakete sayılır.</summary>
    public const int KeyLeadMs = 150;

    private readonly Func<uint, uint> _choose;
    private readonly Func<bool> _enabled;
    private readonly Func<int> _holdMs;
    private readonly Func<long> _clock;
    private readonly object _lock = new();
    private Pending? _pending;
    private long _lastKeyMs;
    private bool _keyUnconsumed;

    /// <summary>(client'ın seçtiği uid, gönderilen uid) — değiştirme yapıldığında.</summary>
    public event Action<uint, uint>? Replaced;

    /// <summary>Tuşsuz (fareyle) seçim iletildi: seçilen uid.</summary>
    public event Action<uint>? ManualSelected;

    /// <param name="choose">Client'ın seçtiği uid → gönderilecek uid (0 = değiştirme).</param>
    public SmartTargetKeyInterceptor(Func<uint, uint> choose, Func<bool> enabled, Func<int> holdMs, Func<long>? clock = null)
    {
        _choose = choose;
        _enabled = enabled;
        _holdMs = holdMs;
        var sw = Stopwatch.StartNew();
        _clock = clock ?? (() => sw.ElapsedMilliseconds);
    }

    public Packet? Intercept(IHeldPacketSink sink, Packet packet)
    {
        if (packet.Opcode != ClientSelect || packet.Length != 4 || !_enabled())
            return packet;
        uint uid = packet.Rewind().ReadUInt();
        packet.Rewind();

        lock (_lock)
        {
            long now = _clock();
            if (!_keyUnconsumed || now - _lastKeyMs > KeyLeadMs)
            {
                _keyUnconsumed = false;
                if (_pending != null) return packet;
                var pending = new Pending(sink, packet, uid);
                _pending = pending;
                pending.Timer = new Timer(_ => Expire(pending), null, Math.Clamp(_holdMs(), 5, 200), Timeout.Infinite);
                return null;
            }
            _keyUnconsumed = false;
        }
        return Replace(packet, uid);
    }

    /// <summary>Target Enemy tuşu basıldı (kanca thread'i).</summary>
    public void OnKeyPressed()
    {
        Pending? p;
        lock (_lock)
        {
            p = _pending;
            _pending = null;
            if (p == null)
            {
                _lastKeyMs = _clock();
                _keyUnconsumed = true;
                return;
            }
        }
        p.Timer?.Dispose();
        p.Sink.ReleaseHeld(Replace(p.Packet, p.Uid));
    }

    private void Expire(Pending p)
    {
        lock (_lock)
        {
            if (_pending != p) return;
            _pending = null;
        }
        p.Timer?.Dispose();
        p.Sink.ReleaseHeld(p.Packet);
        ManualSelected?.Invoke(p.Uid);
    }

    private Packet Replace(Packet original, uint uid)
    {
        uint best;
        try { best = _choose(uid); }
        catch { best = 0; }
        if (best == 0 || best == uid) return original;
        Replaced?.Invoke(uid, best);
        return new Packet(original.Opcode, original.Encrypted, original.Massive).WriteUInt(best);
    }

    /// <summary>Bekleyen paketi hemen olduğu gibi bırakır (kapatma / devre dışı).</summary>
    public void Dispose()
    {
        Pending? p;
        lock (_lock)
        {
            p = _pending;
            _pending = null;
        }
        if (p == null) return;
        p.Timer?.Dispose();
        p.Sink.ReleaseHeld(p.Packet);
    }

    private sealed class Pending(IHeldPacketSink sink, Packet packet, uint uid)
    {
        public IHeldPacketSink Sink { get; } = sink;
        public Packet Packet { get; } = packet;
        public uint Uid { get; } = uid;
        public Timer? Timer { get; set; }
    }
}
