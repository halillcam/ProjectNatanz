using System.Net.Sockets;
using ProjectNatanz.Core.Network.Security;

namespace ProjectNatanz.Core.Network;

public enum PacketSource { Client, Server }

/// <summary>
/// Bir client bağlantısı ile gerçek sunucu bağlantısı arasındaki köprü.
/// Client tarafında bot sunucu gibi (local), sunucu tarafında client gibi (remote) davranır.
/// </summary>
public sealed class ProxySession : IDisposable
{
    private readonly TcpClient _client;
    private readonly TcpClient _server = new();
    private readonly SroSecurity _local = SroSecurity.CreateServer();
    private readonly SroSecurity _remote = SroSecurity.CreateClient();
    private readonly object _lock = new();
    private readonly CancellationTokenSource _cts = new();
    private bool _closed;
    private int _closeLogged;

    public string Name { get; }

    /// <summary>
    /// Sunucunun oturum sonunda bağlantıyı bilerek kapatması bekleniyorsa (ör. Gateway login sonrası)
    /// IOException/SocketException hatalarını korkutucu hata yerine normal bilgi mesajı olarak yazar.
    /// </summary>
    public bool GracefulCloseExpected { get; set; }

    /// <summary><see cref="GracefulCloseExpected"/> aktifken yazılacak kapanış mesajı.</summary>
    public string? GracefulCloseMessage { get; set; }

    /// <summary>
    /// Her paket iletilmeden önce çağrılır. Dönen paket iletilir:
    /// aynı paket = olduğu gibi ilet, yeni paket = değiştirerek ilet, null = iletme.
    /// </summary>
    public Func<ProxySession, PacketSource, Packet, Packet?>? PacketHandler { get; set; }

    /// <summary>Her paket için (iletimden önce, değiştirilmeden) çağrılır. Kayıt için.</summary>
    public Action<ProxySession, PacketSource, Packet>? PacketObserver { get; set; }

    public event Action<ProxySession>? Closed;
    public event Action<string>? Log;

    public ProxySession(string name, TcpClient client)
    {
        Name = name;
        _client = client;
        _client.NoDelay = true;
        _server.NoDelay = true;
    }

    public async Task RunAsync(string host, int port)
    {
        try
        {
            await _server.ConnectAsync(host, port, _cts.Token);
            Log?.Invoke($"[{Name}] Sunucuya bağlandı: {host}:{port}");
            lock (_lock) Flush();   // client'a ilk 0x5000 handshake paketini gönder
            await Task.WhenAll(
                ReadLoop(_client, PacketSource.Client),
                ReadLoop(_server, PacketSource.Server));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (IsExpectedGracefulClose(ex))
                LogCloseOnce(GracefulCloseMessage ?? $"[{Name}] Giriş oturumu tamamlandı.");
            else
                Log?.Invoke($"[{Name}] Hata: {ex.Message}");
        }
        finally
        {
            Dispose();
        }
    }

    private bool IsExpectedGracefulClose(Exception ex)
    {
        bool isSocketReset = ex is IOException or SocketException || ex.InnerException is SocketException;
        if (!isSocketReset) return false;
        return GracefulCloseExpected || Name.Equals("Gateway", StringComparison.OrdinalIgnoreCase);
    }

    private void LogCloseOnce(string message)
    {
        if (Interlocked.Exchange(ref _closeLogged, 1) == 0)
            Log?.Invoke(message);
    }

    /// <summary>Bot'un kendi paketini sunucuya gönderir.</summary>
    public void SendToServer(Packet packet)
    {
        lock (_lock)
        {
            if (_closed) return;
            _remote.Send(packet);
            Flush();
        }
    }

    /// <summary>Bot'un kendi paketini client'a gönderir.</summary>
    public void SendToClient(Packet packet)
    {
        lock (_lock)
        {
            if (_closed) return;
            _local.Send(packet);
            Flush();
        }
    }

    private async Task ReadLoop(TcpClient socket, PacketSource source)
    {
        var stream = socket.GetStream();
        var buffer = new byte[8192];
        while (!_cts.IsCancellationRequested)
        {
            int read = await stream.ReadAsync(buffer, _cts.Token);
            if (read == 0)
            {
                if (GracefulCloseExpected && !string.IsNullOrEmpty(GracefulCloseMessage))
                    LogCloseOnce(GracefulCloseMessage);
                else
                    LogCloseOnce($"[{Name}] {(source == PacketSource.Client ? "Client" : "Sunucu")} bağlantıyı kapattı.");
                break;
            }

            lock (_lock)
            {
                var from = source == PacketSource.Client ? _local : _remote;
                var to = source == PacketSource.Client ? _remote : _local;
                from.Feed(buffer.AsSpan(0, read));
                foreach (var packet in from.TakeIncoming())
                {
                    Packet? output = packet;
                    try
                    {
                        PacketObserver?.Invoke(this, source, packet);
                        if (PacketHandler != null)
                            output = PacketHandler(this, source, packet);
                    }
                    catch (Exception ex)
                    {
                        Log?.Invoke($"[{Name}] Paket işleme hatası {packet}: {ex.Message}");
                        output = packet;
                    }
                    if (output != null)
                        to.Send(output == packet ? packet.Rewind() : output);
                }
                Flush();
            }
        }
        _cts.Cancel();
    }

    private void Flush()
    {
        foreach (var bytes in _local.TakeOutgoing())
            _client.GetStream().Write(bytes);
        foreach (var bytes in _remote.TakeOutgoing())
            _server.GetStream().Write(bytes);
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_closed) return;
            _closed = true;
        }
        _cts.Cancel();
        _client.Dispose();
        _server.Dispose();
        Closed?.Invoke(this);
    }
}
