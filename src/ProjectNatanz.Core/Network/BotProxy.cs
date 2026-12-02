using System.Net.Sockets;
using System.Net;

namespace ProjectNatanz.Core.Network;

/// <summary>
/// mBot tarzı proxy: client 127.0.0.1'deki gateway portuna bağlanır, bot gerçek gateway'e bağlanır.
/// Login cevabındaki (0xA102) agent adresi yerel agent portuyla değiştirilir,
/// böylece client agent'a da bot üzerinden bağlanır.
/// </summary>
public sealed class BotProxy : IDisposable
{
    private const ushort LoginResponse = 0xA102;

    private readonly string _gatewayHost;
    private readonly int _gatewayPort;
    private readonly int _localGatewayPort;
    private readonly int _localAgentPort;
    private readonly string? _redirectedDomain;

    private TcpListener? _gatewayListener;
    private TcpListener? _agentListener;
    private readonly CancellationTokenSource _cts = new();

    // Son login cevabındaki gerçek agent adresi
    private string? _agentHost;
    private int _agentPort;

    public string? TargetAgentHost => _agentHost;
    public int TargetAgentPort => _agentPort;

    public ProxySession? Gateway { get; private set; }
    public ProxySession? Agent { get; private set; }

    /// <summary>Agent paketleri (oyun içi) için işleyici. Dönüş kuralı <see cref="ProxySession.PacketHandler"/> ile aynı.</summary>
    public Func<ProxySession, PacketSource, Packet, Packet?>? AgentPacketHandler { get; set; }

    /// <summary>null değilse tüm paketler bu dosyaya yazılır.</summary>
    public PacketLogger? PacketLogger { get; set; }

    public event Action<string>? Log;
    public event Action? AgentConnected;
    public event Action? AgentDisconnected;

    public BotProxy(string gatewayHost, int gatewayPort, int localGatewayPort, int localAgentPort, string? redirectedDomain = null)
    {
        _gatewayHost = gatewayHost;
        _gatewayPort = gatewayPort;
        _localGatewayPort = localGatewayPort;
        _localAgentPort = localAgentPort;
        _redirectedDomain = string.IsNullOrWhiteSpace(redirectedDomain) ? null : redirectedDomain.Trim();
    }

    public void Start()
    {
        _gatewayListener = new TcpListener(IPAddress.Loopback, _localGatewayPort);
        _agentListener = new TcpListener(IPAddress.Loopback, _localAgentPort);
        _gatewayListener.Start();
        _agentListener.Start();
        Log?.Invoke($"Proxy dinliyor: gateway 127.0.0.1:{_localGatewayPort}, agent 127.0.0.1:{_localAgentPort}");
        _ = AcceptGateway();
        _ = AcceptAgent();
    }

    /// <summary>Paketi gerçek agent sunucusuna gönderir (bot aksiyonları).</summary>
    public void SendToServer(Packet packet) => Agent?.SendToServer(packet);

    /// <summary>Paketi client'a gönderir (ör. client'ta mesaj göstermek).</summary>
    public void SendToClient(Packet packet) => Agent?.SendToClient(packet);

    private async Task AcceptGateway()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _gatewayListener!.AcceptTcpClientAsync(_cts.Token); }
            catch { return; }

            var session = new ProxySession("Gateway", client)
            {
                GracefulCloseMessage = "[Gateway] Giriş oturumu tamamlandı.",
                PacketHandler = HandleGatewayPacket,
                PacketObserver = (s, src, p) => PacketLogger?.Log(s.Name, src, p),
            };
            session.Log += m => Log?.Invoke(m);
            Gateway = session;
            _ = session.RunAsync(_gatewayHost, _gatewayPort);
        }
    }

    private async Task AcceptAgent()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _agentListener!.AcceptTcpClientAsync(_cts.Token); }
            catch { return; }

            if (_agentHost == null)
            {
                Log?.Invoke("Agent bağlantısı geldi ama login cevabı görülmedi, kapatılıyor.");
                client.Dispose();
                continue;
            }

            if (Gateway != null)
                Gateway.GracefulCloseExpected = true;

            var session = new ProxySession("Agent", client)
            {
                PacketHandler = (s, src, p) => AgentPacketHandler?.Invoke(s, src, p) ?? p,
                PacketObserver = (s, src, p) => PacketLogger?.Log(s.Name, src, p),
            };
            session.Log += m => Log?.Invoke(m);
            session.Closed += _ =>
            {
                if (Agent == session) Agent = null;
                AgentDisconnected?.Invoke();
            };
            Agent = session;
            AgentConnected?.Invoke();
            _ = session.RunAsync(_agentHost, _agentPort);
        }
    }

    internal Packet? HandleGatewayPacket(ProxySession? session, PacketSource source, Packet packet)
    {
        if (source != PacketSource.Server || packet.Opcode != LoginResponse)
            return packet;

        byte result = packet.ReadByte();
        if (result != 1)
        {
            Log?.Invoke($"Login başarısız (kod {result}).");
            return packet.Rewind();
        }

        uint token = packet.ReadUInt();
        string rawHost = packet.ReadAscii();
        _agentPort = packet.ReadUShort();
        var rest = packet.ReadBytes(packet.Remaining);

        if (session != null)
        {
            session.GracefulCloseExpected = true;
            session.GracefulCloseMessage = "[Gateway] Giriş oturumu tamamlandı.";
        }

        // hosts ile 127.0.0.1'e yönlendirilmiş alan adı dönerse döngüyü önlemek için gerçek gateway IP'sini kullan.
        _agentHost = _redirectedDomain != null && rawHost.Equals(_redirectedDomain, StringComparison.OrdinalIgnoreCase)
            ? _gatewayHost
            : rawHost;

        Log?.Invoke($"Login başarılı. Gerçek Agent: {_agentHost}:{_agentPort} (client yönlendirmesi: 127.0.0.1:{_localAgentPort})");

        return new Packet(packet.Opcode, packet.Encrypted, packet.Massive)
            .WriteByte(result)
            .WriteUInt(token)
            .WriteAscii("127.0.0.1")
            .WriteUShort((ushort)_localAgentPort)
            .WriteBytes(rest);
    }

    public void Dispose()
    {
        _cts.Cancel();
        _gatewayListener?.Stop();
        _agentListener?.Stop();
        Gateway?.Dispose();
        Agent?.Dispose();
        PacketLogger?.Dispose();
    }
}
