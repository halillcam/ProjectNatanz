using System.Diagnostics;
using System.Net.Sockets;
using System.Net;
using ProjectNatanz.Core.Platform;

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

    /// <summary>Agent client → sunucu paketleri için tutma/değiştirme kancası.</summary>
    public IClientPacketInterceptor? AgentClientInterceptor { get; set; }

    /// <summary>Botun client'ının gateway paketlerini görür (oto giriş); paketi değiştirmez.</summary>
    public Action<ProxySession, PacketSource, Packet>? GatewayWatcher { get; set; }

    /// <summary>
    /// Botun başlattığı client'ın PID'i (0 = bilinmiyor). Başka süreçlerden gelen bağlantılar bota bağlanmaz,
    /// gerçek sunucuya işlenmeden aktarılır (aynı anda açık ikinci bot / oyun client'ı çalışmaya devam eder).
    /// </summary>
    public Func<int>? OwnerPid { get; set; }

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

            bool own = IsOwnConnection(client, _localGatewayPort, "Gateway");
            var session = new ProxySession(own ? "Gateway" : "Gateway (diğer client)", client)
            {
                GracefulCloseMessage = "[Gateway] Giriş oturumu tamamlandı.",
                // Diğer client'ların da agent'a bu proxy üzerinden gelmesi için login cevabı herkes için yeniden yazılır.
                PacketHandler = HandleGatewayPacket,
                PacketObserver = own ? (s, src, p) =>
                {
                    PacketLogger?.Log(s.Name, src, p);
                    GatewayWatcher?.Invoke(s, src, p.Clone());
                } : null,
            };
            if (own)
            {
                session.Log += m => Log?.Invoke(m);
                Gateway = session;
            }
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

            if (!IsOwnConnection(client, _localAgentPort, "Agent"))
            {
                RelayForeignAgent(client);
                continue;
            }

            if (Gateway != null)
                Gateway.GracefulCloseExpected = true;

            var session = new ProxySession("Agent", client)
            {
                PacketHandler = (s, src, p) => AgentPacketHandler?.Invoke(s, src, p) ?? p,
                PacketObserver = (s, src, p) => PacketLogger?.Log(s.Name, src, p),
                ClientInterceptor = AgentClientInterceptor,
            };
            session.Log += m => Log?.Invoke(m);
            session.Closed += _ =>
            {
                // Yalnızca güncel agent kapanınca bildir: yerine yenisi geldiyse eski oturumun kapanışı
                // modülleri (Koruma, Ekstra, Party CMD...) durdurmasın.
                if (Agent != session) return;
                Agent = null;
                AgentDisconnected?.Invoke();
            };
            Agent = session;
            AgentConnected?.Invoke();
            _ = session.RunAsync(_agentHost, _agentPort);
        }
    }

    /// <summary>Başka bir client'ın agent bağlantısı: paket işleyici / GameState olmadan gerçek agent'a aktarılır.</summary>
    private void RelayForeignAgent(TcpClient client)
    {
        var relay = new ProxySession("Agent (diğer client)", client) { GracefulCloseExpected = true };
        _ = relay.RunAsync(_agentHost!, _agentPort);
    }

    private bool IsOwnConnection(TcpClient client, int listenPort, string kind)
    {
        int ownerPid = OwnerPid?.Invoke() ?? 0;
        if (ownerPid <= 0 || client.Client.RemoteEndPoint is not IPEndPoint peer)
            return true;

        int peerPid = TcpPortMonitor.FindConnectionOwnerPid(peer.Port, listenPort);
        bool own = ClientOwnership.IsOwnClient(ownerPid, peerPid, ProcessName(peerPid));
        if (!own)
            Log?.Invoke($"[{kind}] Başka bir client bağlandı (pid {peerPid}); bot bu client'ı takip etmiyor, bağlantı işlenmeden sunucuya aktarılıyor.");
        return own;
    }

    private static string? ProcessName(int pid)
    {
        if (pid <= 0) return null;
        try
        {
            using var p = Process.GetProcessById(pid);
            return p.ProcessName;
        }
        catch
        {
            return null;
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
