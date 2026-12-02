using System.Net;

namespace ProjectNatanz.Core.Platform;

/// <summary>
/// Harici Bağlantı Denetçisi: sro_client.exe çalışırken 2 sn'de bir GetExtendedTcpTable ile
/// istemcinin TCP bağlantılarını kontrol eder. Yerel proxy adresleri (127.0.0.1:gateway / :agent)
/// dışındaki ESTABLISHED veya SYN_SENT bağlantıları, her hedef için bir kez loglar.
/// Harici bağlantı yoksa sessiz kalır.
/// </summary>
public sealed class ExternalConnectionAuditor : IDisposable
{
    private const int IntervalMs = 2000;

    private readonly int _pid;
    private readonly HashSet<int> _allowedLocalPorts;
    private readonly Action<string> _log;
    private readonly HashSet<string> _reported = new(StringComparer.OrdinalIgnoreCase);
    private readonly Timer _timer;
    private int _busy;

    public ExternalConnectionAuditor(int clientPid, IEnumerable<int> allowedLocalPorts, Action<string> log)
    {
        _pid = clientPid;
        _allowedLocalPorts = allowedLocalPorts.ToHashSet();
        _log = log;
        _timer = new Timer(_ => Check(), null, 500, IntervalMs);
    }

    private void Check()
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0) return;
        try
        {
            try
            {
                using var proc = System.Diagnostics.Process.GetProcessById(_pid);
                if (proc.HasExited) { _timer.Change(Timeout.Infinite, Timeout.Infinite); return; }
            }
            catch (ArgumentException)
            {
                _timer.Change(Timeout.Infinite, Timeout.Infinite); // client kapandı
                return;
            }

            foreach (var row in TcpPortMonitor.QueryTcpRowsForPid(_pid))
            {
                if (row.State is not ("ESTABLISHED" or "SYN_SENT")) continue;
                if (IsOurProxy(row.RemoteIp, row.RemotePort)) continue;

                string key = $"{row.RemoteIp}:{row.RemotePort}";
                if (_reported.Add(key))
                    _log($"[AĞ DENETİMİ] İstemci harici bir adrese bağlandı: {key} ({row.State})");
            }
        }
        catch
        {
            // Sessiz: denetim hatası botu etkilememeli.
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private bool IsOurProxy(string ip, int port) =>
        IPAddress.TryParse(ip, out var addr) && IPAddress.IsLoopback(addr) && _allowedLocalPorts.Contains(port);

    public void Dispose() => _timer.Dispose();
}
