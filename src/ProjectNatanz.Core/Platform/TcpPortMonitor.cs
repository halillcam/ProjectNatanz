using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace ProjectNatanz.Core.Platform;

/// <summary>
/// İstemcinin hangi hedef IP/portlara bağlanmaya çalıştığını iki katmanda izler:
///  1. <c>pktmon</c> gerçek zamanlı TCP SYN yakalama (127.0.0.1 üzerinde RST ile hemen kapanan denemeler dahil).
///  2. <c>iphlpapi.dll!GetExtendedTcpTable</c> ile client PID'ine ait TCP bağlantıları.
/// </summary>
public sealed partial class TcpPortMonitor : IDisposable
{
    private const int AfInet = 2;
    private const int TcpTableOwnerPidAll = 5;
    private const uint ErrorInsufficientBuffer = 122;

    private readonly string _listenIp;
    private readonly string _gatewayHost;
    private readonly Action<string>? _log;
    private readonly CancellationTokenSource _cts = new();
    private readonly ConcurrentDictionary<string, byte> _seen = new();
    private Process? _pktmonProc;
    private bool _pktmonStarted;
    private bool _disposed;

    [GeneratedRegex(@"(?<srcIp>\d+\.\d+\.\d+\.\d+)[\.:](?<srcPort>\d+)\s*>\s*(?<dstIp>\d+\.\d+\.\d+\.\d+)[\.:](?<dstPort>\d+)")]
    private static partial Regex PktmonEndpointRegex();

    public TcpPortMonitor(string listenIp, string gatewayHost, Action<string>? log = null)
    {
        _listenIp = listenIp.Trim();
        _gatewayHost = gatewayHost.Trim();
        _log = log;
    }

    /// <summary>
    /// Windows yerleşik <c>pktmon</c> ile loopback ve gateway IP için gerçek zamanlı TCP SYN izlemeyi başlatır.
    /// Yönetici yetkisi yoksa uyarı verip sessizce atlar; <see cref="StartPidMonitor"/> çalışmaya devam eder.
    /// </summary>
    public void StartSynCapture()
    {
        try
        {
            RunPktmon("stop");
            RunPktmon("filter", "remove");

            if (IsIPv4(_listenIp))
                RunPktmon("filter", "add", "NatanzLoopback", "-d", "IPv4", "-t", "TCP", "SYN", "-i", _listenIp);
            if (IsIPv4(_gatewayHost) && !_gatewayHost.Equals(_listenIp, StringComparison.OrdinalIgnoreCase))
                RunPktmon("filter", "add", "NatanzGateway", "-d", "IPv4", "-t", "TCP", "SYN", "-i", _gatewayHost);

            var psi = new ProcessStartInfo
            {
                FileName = "pktmon",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            psi.ArgumentList.Add("start");
            psi.ArgumentList.Add("--capture");
            psi.ArgumentList.Add("--comp");
            psi.ArgumentList.Add("all");
            psi.ArgumentList.Add("--pkt-size");
            psi.ArgumentList.Add("64");
            psi.ArgumentList.Add("--log-mode");
            psi.ArgumentList.Add("real-time");

            var proc = Process.Start(psi);
            if (proc == null)
            {
                Emit("[Portİzle] pktmon başlatılamadı.");
                return;
            }

            _pktmonProc = proc;
            _pktmonStarted = true;

            _ = Task.Run(() => ReadPktmonOutput(proc, _cts.Token));
            _ = Task.Run(() => ReadPktmonErrors(proc, _cts.Token));
            Thread.Sleep(250); // yakalamanın aktifleşmesi için kısa bekleme

            if (proc.HasExited)
            {
                _pktmonStarted = false;
                Emit($"[Portİzle] pktmon sonlandı (kod {proc.ExitCode}). Yönetici yetkisi gerekebilir.");
                return;
            }

            Emit($"[Portİzle] pktmon TCP SYN izleme aktif ({_listenIp}, {_gatewayHost}).");
        }
        catch (Exception ex)
        {
            Emit($"[Portİzle] pktmon başlatılamadı (yönetici yetkisi gerekebilir): {ex.Message}");
        }
    }

    /// <summary>Belirtilen PID'in tüm IPv4 TCP bağlantılarını <c>GetExtendedTcpTable</c> ile izler.</summary>
    public void StartPidMonitor(int pid)
    {
        Emit($"[Portİzle] GetExtendedTcpTable izleme aktif (pid {pid}).");
        _ = Task.Run(() => PollTcpTableLoop(pid, _cts.Token));
    }

    private async Task ReadPktmonOutput(Process proc, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                string? line = await proc.StandardOutput.ReadLineAsync(ct);
                if (line == null) break;

                // SYN-ACK satırlarını atla, yalnızca giden SYN paketlerini raporla.
                if (line.Contains("[S.]", StringComparison.Ordinal) || line.Contains("[S, A]", StringComparison.Ordinal))
                    continue;

                var m = PktmonEndpointRegex().Match(line);
                if (!m.Success) continue;

                string srcIp = m.Groups["srcIp"].Value;
                string srcPort = m.Groups["srcPort"].Value;
                string dstIp = m.Groups["dstIp"].Value;
                string dstPort = m.Groups["dstPort"].Value;

                if (_seen.TryAdd($"SYN|{dstIp}:{dstPort}", 0))
                    Emit($"[SYN] Hedef: {dstIp}:{dstPort} (kaynak {srcIp}:{srcPort})");
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Emit($"[Portİzle] pktmon okuma hatası: {ex.Message}");
        }
    }

    private async Task ReadPktmonErrors(Process proc, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                string? line = await proc.StandardError.ReadLineAsync(ct);
                if (line == null) break;
                if (!string.IsNullOrWhiteSpace(line))
                    Emit($"[Portİzle/pktmon] {line.Trim()}");
            }
        }
        catch (OperationCanceledException) { }
        catch { }
    }

    private async Task PollTcpTableLoop(int pid, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                foreach (var row in QueryTcpRowsForPid(pid))
                {
                    string key = $"TCP|{row.RemoteIp}:{row.RemotePort}|{row.State}";
                    if (_seen.TryAdd(key, 0))
                        Emit($"[TCP] pid {pid}: {row.RemoteIp}:{row.RemotePort} ({row.State})");
                }
            }
            catch (Exception ex)
            {
                Emit($"[Portİzle] GetExtendedTcpTable hatası: {ex.Message}");
                return;
            }

            try
            {
                using var p = Process.GetProcessById(pid);
                if (p.HasExited) return;
            }
            catch
            {
                return;
            }

            try { await Task.Delay(10, ct); }
            catch (OperationCanceledException) { return; }
        }
    }

    private void Emit(string message)
    {
        Console.WriteLine(message);
        _log?.Invoke(message);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cts.Cancel();

        try
        {
            if (_pktmonProc is { HasExited: false })
                _pktmonProc.Kill(entireProcessTree: true);
        }
        catch { }
        _pktmonProc?.Dispose();
        _pktmonProc = null;

        if (_pktmonStarted)
        {
            _pktmonStarted = false;
            try
            {
                RunPktmon("stop");
                RunPktmon("filter", "remove");
            }
            catch { }
        }
    }

    private static bool IsIPv4(string value) =>
        IPAddress.TryParse(value, out var ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork;

    private static void RunPktmon(params string[] args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "pktmon",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var arg in args)
            psi.ArgumentList.Add(arg);

        using var proc = Process.Start(psi);
        proc?.WaitForExit(3000);
    }

    // ---------------- GetExtendedTcpTable ----------------

    public readonly record struct TcpRowInfo(string RemoteIp, int RemotePort, string State);

    public static List<TcpRowInfo> QueryTcpRowsForPid(int pid)
    {
        var result = new List<TcpRowInfo>();
        foreach (var row in ReadOwnerPidRows())
        {
            if ((int)row.OwningPid != pid) continue;
            if (row.State == 2) continue; // LISTEN

            int remotePort = NetworkPort(row.RemotePort);
            if (remotePort == 0) continue;

            string remoteIp = new IPAddress(row.RemoteAddr).ToString();
            result.Add(new TcpRowInfo(remoteIp, remotePort, FormatState(row.State)));
        }
        return result;
    }

    /// <summary>
    /// Yerel <paramref name="clientPort"/> portundan <paramref name="serverPort"/> portuna bağlı TCP soketinin sahibi PID'i
    /// (ör. proxy'mize bağlanan client süreci). Bulunamazsa 0.
    /// </summary>
    public static int FindConnectionOwnerPid(int clientPort, int serverPort)
    {
        foreach (var row in ReadOwnerPidRows())
        {
            if (row.State == 2) continue; // LISTEN
            if (NetworkPort(row.LocalPort) == clientPort && NetworkPort(row.RemotePort) == serverPort)
                return (int)row.OwningPid;
        }
        return 0;
    }

    private static int NetworkPort(uint raw) => (int)(((raw & 0xFF) << 8) | ((raw >> 8) & 0xFF));

    private static List<MibTcpRowOwnerPid> ReadOwnerPidRows()
    {
        var result = new List<MibTcpRowOwnerPid>();
        int size = 0;
        uint ret = GetExtendedTcpTable(IntPtr.Zero, ref size, false, AfInet, TcpTableOwnerPidAll, 0);
        if (ret != ErrorInsufficientBuffer && ret != 0)
            return result;

        IntPtr buffer = Marshal.AllocHGlobal(size);
        try
        {
            ret = GetExtendedTcpTable(buffer, ref size, false, AfInet, TcpTableOwnerPidAll, 0);
            if (ret != 0) return result;

            int count = Marshal.ReadInt32(buffer);
            int rowSize = Marshal.SizeOf<MibTcpRowOwnerPid>();
            long offset = buffer.ToInt64() + sizeof(uint);
            for (int i = 0; i < count; i++)
                result.Add(Marshal.PtrToStructure<MibTcpRowOwnerPid>(new IntPtr(offset + (long)i * rowSize)));
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
        return result;
    }

    private static string FormatState(uint state) => state switch
    {
        1 => "CLOSED",
        2 => "LISTEN",
        3 => "SYN_SENT",
        4 => "SYN_RCVD",
        5 => "ESTABLISHED",
        6 => "FIN_WAIT1",
        7 => "FIN_WAIT2",
        8 => "CLOSE_WAIT",
        9 => "CLOSING",
        10 => "LAST_ACK",
        11 => "TIME_WAIT",
        12 => "DELETE_TCB",
        _ => state.ToString(),
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct MibTcpRowOwnerPid
    {
        public uint State;
        public uint LocalAddr;
        public uint LocalPort;
        public uint RemoteAddr;
        public uint RemotePort;
        public uint OwningPid;
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(
        IntPtr pTcpTable, ref int pdwSize, bool bOrder, int ulAf, int tableClass, uint reserved);
}
