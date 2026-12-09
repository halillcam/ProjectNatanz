using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ProjectNatanz.Core.Platform;

/// <summary>Bir anlık sistem ölçümü. Client/GPU alanları ölçülemiyorsa null.</summary>
public sealed record SystemSample(
    double CpuPercent, double RamPercent, double RamUsedGb, double RamTotalGb,
    double? ClientCpuPercent, double? ClientRamMb, double? GpuPercent, double? ClientGpuPercent);

/// <summary>
/// Bilgisayarın ve oyun client'ının CPU / RAM / GPU kullanımını saniyede bir arka plan iş parçacığında ölçer.
/// Arayüz yalnızca <see cref="Latest"/> değerini okur.
/// </summary>
public sealed class SystemMonitor : IDisposable
{
    private readonly Func<int> _clientPid;
    private readonly Timer _timer;
    private readonly GpuUsageCounter _gpu = new();
    private ulong _prevIdle, _prevKernel, _prevUser;
    private Process? _clientProc;
    private TimeSpan _prevClientCpu;
    private long _prevClientTicks;
    private int _busy;
    private volatile SystemSample? _latest;

    public SystemMonitor(Func<int> clientPid)
    {
        _clientPid = clientPid;
        _timer = new Timer(_ => Tick(), null, 500, 1000);
    }

    public SystemSample? Latest => _latest;

    private void Tick()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        try
        {
            _latest = Sample();
        }
        catch (Exception)
        {
            // Ölçüm hatası arayüzü etkilemez; bir önceki değer kalır.
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    private SystemSample Sample()
    {
        double cpu = ReadSystemCpu();
        var (usedGb, totalGb, ramPct) = ReadRam();
        int pid = _clientPid();
        (double? cCpu, double? cRam) = ReadClient(pid);
        double? gpu = null, cGpu = null;
        if (_gpu.TryRead(pid, out double g, out double cg))
        {
            gpu = g;
            cGpu = pid > 0 ? cg : null;
        }
        return new SystemSample(cpu, ramPct, usedGb, totalGb, cCpu, cRam, gpu, cGpu);
    }

    private double ReadSystemCpu()
    {
        if (!GetSystemTimes(out long idleT, out long kernelT, out long userT)) return 0;
        ulong idle = (ulong)idleT, kernel = (ulong)kernelT, user = (ulong)userT;
        ulong dIdle = idle - _prevIdle, dTotal = kernel - _prevKernel + user - _prevUser;
        bool first = _prevKernel == 0;
        _prevIdle = idle; _prevKernel = kernel; _prevUser = user;
        return first || dTotal == 0 ? 0 : Math.Clamp((1.0 - (double)dIdle / dTotal) * 100, 0, 100);
    }

    private static (double UsedGb, double TotalGb, double Percent) ReadRam()
    {
        var m = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref m) || m.TotalPhys == 0) return (0, 0, 0);
        double total = m.TotalPhys / 1073741824.0;
        double used = (m.TotalPhys - m.AvailPhys) / 1073741824.0;
        return (used, total, m.MemoryLoad);
    }

    private (double? Cpu, double? RamMb) ReadClient(int pid)
    {
        if (pid <= 0) { _clientProc = null; return (null, null); }
        try
        {
            if (_clientProc == null || _clientProc.Id != pid)
            {
                _clientProc = Process.GetProcessById(pid);
                _prevClientCpu = _clientProc.TotalProcessorTime;
                _prevClientTicks = Stopwatch.GetTimestamp();
                return (0, _clientProc.WorkingSet64 / 1048576.0);
            }
            _clientProc.Refresh();
            if (_clientProc.HasExited) { _clientProc = null; return (null, null); }
            var cpuNow = _clientProc.TotalProcessorTime;
            long now = Stopwatch.GetTimestamp();
            double wallMs = (now - _prevClientTicks) * 1000.0 / Stopwatch.Frequency;
            double pct = wallMs <= 0 ? 0 : (cpuNow - _prevClientCpu).TotalMilliseconds / wallMs / Environment.ProcessorCount * 100;
            _prevClientCpu = cpuNow;
            _prevClientTicks = now;
            return (Math.Clamp(pct, 0, 100), _clientProc.WorkingSet64 / 1048576.0);
        }
        catch (Exception)
        {
            _clientProc = null;
            return (null, null);
        }
    }

    public void Dispose()
    {
        _timer.Dispose();
        _gpu.Dispose();
        _clientProc?.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
}
