using NetBot.Core.Config;
using NetBot.Core.Network;

namespace NetBot.Core.Game;

/// <summary>
/// Çoklu sohbet kanalı (Genel, PM, Parti, Guild) CMD dinleyicisi.
/// <see cref="AlwaysActiveWhenConnected"/> true olduğu için Botu Durdur tıklandığında bile
/// oyun bağlantısı sürdüğü müddetçe komutları dinlemeye devam eder.
/// </summary>
public sealed class PartyCommandController : IBotModule
{
    private const ushort ClientSelectTarget = 0x7045;
    private const ushort ClientActionCommand = 0x7074;
    private const ushort ClientMove = 0x7021;
    private const ushort ClientSitStand = 0x704F;
    private const ushort ClientUseItem = 0x704C;

    private readonly GameState _game;
    private readonly PartyCommandSettings _settings;
    private readonly Func<bool> _isConnected;
    private readonly Action<Packet> _sendToServer;
    private readonly Action<string>? _log;
    private bool _active;

    public string Name => "Party CMD";
    public bool AlwaysActiveWhenConnected => true;

    public PartyCommandController(
        GameState game,
        PartyCommandSettings settings,
        Func<BotProxy?> getProxy,
        Action<string>? log = null)
        : this(game, settings, () => getProxy()?.Agent != null, p => getProxy()?.SendToServer(p), log)
    {
    }

    public PartyCommandController(
        GameState game,
        PartyCommandSettings settings,
        Func<bool> isConnected,
        Action<Packet> sendToServer,
        Action<string>? log = null)
    {
        _game = game;
        _settings = settings;
        _isConnected = isConnected;
        _sendToServer = sendToServer;
        _log = log;
    }

    public void Start()
    {
        if (_active) return;
        _active = true;
        _game.ChatReceived += OnChatReceived;
    }

    public void Stop()
    {
        if (!_active) return;
        _active = false;
        _game.ChatReceived -= OnChatReceived;
    }

    public void Dispose() => Stop();

    /// <summary>
    /// Arayüzdeki "Peşine Takıl (Trace)" butonu: listeden seçilen oyuncuyu (görünmez olsa bile
    /// Spawn tablosundaki UniqueId ve koordinatı üzerinden) hedef alıp takip başlatır.
    /// </summary>
    public bool TracePlayerByName(string? playerName)
    {
        if (!_isConnected() || string.IsNullOrWhiteSpace(playerName))
            return false;

        var target = _game.FindPlayer(playerName.Trim());
        if (target == null)
        {
            _log?.Invoke($"[Trace] {playerName.Trim()} şu an görüş alanında bulunamadı.");
            return false;
        }

        if (target.Position.IsValid)
            _sendToServer(BuildMovePacket(target.Position));

        _sendToServer(new Packet(ClientSelectTarget).WriteUInt(target.UniqueId));
        _sendToServer(new Packet(ClientActionCommand)
            .WriteByte(1)
            .WriteByte(3)
            .WriteByte(1)
            .WriteUInt(target.UniqueId));

        _log?.Invoke($"[Trace] {target.Name} takip ediliyor (UID 0x{target.UniqueId:X8}).");
        return true;
    }

    /// <summary>Arayüzdeki "Takibi Bırak" butonu: aktif takibi ve hareketi durdurur.</summary>
    public void StopManualTrace()
    {
        if (!_isConnected()) return;
        _sendToServer(new Packet(ClientActionCommand).WriteByte(2));
        var pos = _game.Me.Position;
        if (pos.IsValid)
            _sendToServer(BuildMovePacket(pos));
        _log?.Invoke("[Trace] Takip ve hareket durduruldu.");
    }

    private void OnChatReceived(ChatMessage message)
    {
        if (!_active || !_settings.Enabled || !_isConnected())
            return;

        if (message.Channel is not (ChatChannel.All or ChatChannel.Private or ChatChannel.Party or ChatChannel.Guild))
            return;

        if (!_settings.IsCommander(message.SenderName))
            return;

        string? command = ParseCommand(message.Text);
        if (command == null) return;

        switch (command)
        {
            case "trace":
                if (_settings.AllowTrace)
                    ExecuteTrace(message);
                break;

            case "move":
                if (_settings.AllowMove)
                    ExecuteMove(message);
                break;

            case "stop":
                if (_settings.AllowStop)
                    ExecuteStop(message);
                break;

            case "sit":
                if (_settings.AllowSit)
                    ExecuteSit(message);
                break;

            case "return":
                if (_settings.AllowReturn)
                    ExecuteReturn(message);
                break;
        }
    }

    private Entity? ResolveCommanderInView(ChatMessage message)
    {
        Entity? commander = message.SenderUniqueId != 0
            ? _game.FindEntityById(message.SenderUniqueId)
            : null;
        return commander ?? _game.FindPlayer(message.SenderName);
    }

    private void ExecuteTrace(ChatMessage message)
    {
        var commander = ResolveCommanderInView(message);
        if (commander == null)
        {
            _log?.Invoke($"[CMD/{message.Channel}] {message.SenderName} görüş alanında değil, trace yapılamadı.");
            return;
        }

        if (_game.Me.Position.IsValid && commander.Position.IsValid)
        {
            float dist = _game.Me.Position.DistanceTo(commander.Position);
            if (dist > _settings.MaxRange)
            {
                _log?.Invoke($"[CMD/{message.Channel}] {message.SenderName} menzil dışında ({dist:F0} > {_settings.MaxRange}), trace atlandı.");
                return;
            }
        }

        // 1. Komutanı hedef al (0x7045)
        _sendToServer(new Packet(ClientSelectTarget).WriteUInt(commander.UniqueId));
        // 2. Takip komutu gönder (0x7074: flag=1 execute, action=3 trace, targetType=1 entity, uid)
        _sendToServer(new Packet(ClientActionCommand)
            .WriteByte(1)
            .WriteByte(3)
            .WriteByte(1)
            .WriteUInt(commander.UniqueId));

        _log?.Invoke($"[CMD/{message.Channel}] {message.SenderName} -> trace (UID 0x{commander.UniqueId:X8})");
    }

    private void ExecuteMove(ChatMessage message)
    {
        var commander = ResolveCommanderInView(message);
        if (commander == null || !commander.Position.IsValid)
        {
            _log?.Invoke($"[CMD/{message.Channel}] {message.SenderName} görüş alanında değil, move yapılamadı.");
            return;
        }

        var pos = commander.Position;
        if (_game.Me.Position.IsValid)
        {
            float dist = _game.Me.Position.DistanceTo(pos);
            if (dist > _settings.MaxRange)
            {
                _log?.Invoke($"[CMD/{message.Channel}] {message.SenderName} menzil dışında ({dist:F0} > {_settings.MaxRange}), move atlandı.");
                return;
            }
        }

        _sendToServer(BuildMovePacket(pos));
        _log?.Invoke($"[CMD/{message.Channel}] {message.SenderName} -> move (bölge {pos.XSector}/{pos.YSector}, X:{pos.X:F0}, Y:{pos.Y:F0})");
    }

    private void ExecuteStop(ChatMessage message)
    {
        // Takip / aksiyon iptali (0x7074: flag=2 cancel)
        _sendToServer(new Packet(ClientActionCommand).WriteByte(2));

        // Mevcut konuma yürüme paketi göndererek hareketi anında durdur (0x7021)
        var pos = _game.Me.Position;
        if (pos.IsValid)
            _sendToServer(BuildMovePacket(pos));

        _log?.Invoke($"[CMD/{message.Channel}] {message.SenderName} -> stop");
    }

    private void ExecuteSit(ChatMessage message)
    {
        // Standart vSRO 1.188 Sit/Stand aksiyonu (0x704F, 0x04)
        _sendToServer(new Packet(ClientSitStand).WriteByte(0x04));
        _log?.Invoke($"[CMD/{message.Channel}] {message.SenderName} -> sit");
    }

    private void ExecuteReturn(ChatMessage message)
    {
        var scroll = _game.FindConsumable(ConsumableKind.ReturnScroll);
        if (scroll?.Info == null)
        {
            _log?.Invoke($"[CMD/{message.Channel}] Envanterde Return Scroll bulunamadı.");
            return;
        }

        _sendToServer(new Packet(ClientUseItem, encrypted: true)
            .WriteByte(scroll.Slot)
            .WriteUShort(scroll.Info.UseTypeFlag));

        _log?.Invoke($"[CMD/{message.Channel}] {message.SenderName} -> return (slot {scroll.Slot}, {scroll.Info.CodeName})");
    }

    private static Packet BuildMovePacket(Position pos)
    {
        ushort region = (ushort)(pos.XSector | (pos.YSector << 8));
        var p = new Packet(ClientMove)
            .WriteByte(1)
            .WriteByte(pos.XSector)
            .WriteByte(pos.YSector);

        if ((region & 0x8000) != 0)
            p.WriteInt((int)pos.X).WriteInt((int)pos.Z).WriteInt((int)pos.Y);
        else
            p.WriteShort((short)pos.X).WriteShort((short)pos.Z).WriteShort((short)pos.Y);

        return p;
    }

    /// <summary>
    /// "trace", "move", "stop", "sit", "return" (isteğe bağlı "cmd " veya "!" önekli) biçimlerini kabul eder.
    /// </summary>
    public static string? ParseCommand(string text)
    {
        string normalized = text.Trim().ToLowerInvariant();
        if (normalized.StartsWith("cmd ", StringComparison.Ordinal))
            normalized = normalized[4..].TrimStart();
        else if (normalized.StartsWith("!"))
            normalized = normalized[1..].TrimStart();

        return normalized switch
        {
            "trace" => "trace",
            "move" => "move",
            "stop" => "stop",
            "sit" => "sit",
            "return" => "return",
            _ => null,
        };
    }
}
