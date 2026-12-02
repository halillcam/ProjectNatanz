using System.Diagnostics;
using System.Net;

namespace ProjectNatanz.Core.Platform;

/// <summary>
/// Windows yerleşik <c>netsh interface portproxy</c> kuralını yönetir.
/// Kapanışta eklediği kuralı otomatik siler. Yönetici yetkisi gerektirir.
/// </summary>
public sealed class PortProxyRedirector : IDisposable
{
    private readonly string _listenAddress;
    private readonly int _listenPort;
    private readonly int _connectPort;
    private readonly Action<string>? _log;
    private bool _active;

    public PortProxyRedirector(string listenAddress, int listenPort, int connectPort, Action<string>? log = null)
    {
        if (!IPAddress.TryParse(listenAddress, out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            throw new ArgumentException($"Geçersiz IPv4 dinleme adresi: {listenAddress}", nameof(listenAddress));
        if (listenPort is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(listenPort));
        if (connectPort is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(connectPort));

        _listenAddress = ip.ToString();
        _listenPort = listenPort;
        _connectPort = connectPort;
        _log = log;
    }

    public void Start()
    {
        if (_active) return;

        if (_listenAddress == "127.0.0.1" && _listenPort == _connectPort)
        {
            _log?.Invoke($"PortProxy atlandı: BotProxy zaten 127.0.0.1:{_connectPort} portunu doğrudan dinliyor.");
            return;
        }

        RunNetsh(
            "interface", "portproxy", "add", "v4tov4",
            $"listenaddress={_listenAddress}",
            $"listenport={_listenPort}",
            "connectaddress=127.0.0.1",
            $"connectport={_connectPort}");

        _active = true;
        _log?.Invoke($"PortProxy eklendi: {_listenAddress}:{_listenPort} -> 127.0.0.1:{_connectPort}");
    }

    public void Dispose()
    {
        if (!_active) return;
        _active = false;
        try
        {
            RunNetsh(
                "interface", "portproxy", "delete", "v4tov4",
                $"listenaddress={_listenAddress}",
                $"listenport={_listenPort}");
            _log?.Invoke($"PortProxy silindi: {_listenAddress}:{_listenPort}");
        }
        catch (Exception ex)
        {
            _log?.Invoke($"PortProxy silinemedi: {ex.Message}");
        }
    }

    private static void RunNetsh(params string[] args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "netsh",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var arg in args)
            psi.ArgumentList.Add(arg);

        using var proc = Process.Start(psi)
            ?? throw new InvalidOperationException("netsh çalıştırılamadı.");

        string stdout = proc.StandardOutput.ReadToEnd();
        string stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit(10000);

        if (proc.ExitCode != 0)
        {
            string details = string.IsNullOrWhiteSpace(stderr) ? stdout.Trim() : stderr.Trim();
            throw new InvalidOperationException(
                $"netsh başarısız (kod {proc.ExitCode}, yönetici yetkisi gerekebilir): {details}");
        }
    }
}
