using System.Runtime.InteropServices;

namespace ProjectNatanz.Core.Platform;

/// <summary>
/// Windows "GPU Engine" performans sayacını PDH ile okur (ek paket gerekmez).
/// Sayaç yoksa (eski Windows, sürücü) <see cref="TryRead"/> false döner ve arayüz GPU kutusunu gizler.
/// </summary>
internal sealed class GpuUsageCounter : IDisposable
{
    private const string CounterPath = @"\GPU Engine(*)\Utilization Percentage";
    private const uint FormatDouble = 0x200;
    private const uint MoreData = 0x800007D2;
    private IntPtr _query;
    private IntPtr _counter;
    private bool _failed;

    public bool IsAvailable => !_failed;

    /// <summary>Toplam GPU kullanımı (en yoğun motor türüne göre, Görev Yöneticisi gibi) ve verilen sürecin GPU payı.</summary>
    public bool TryRead(int clientPid, out double total, out double client)
    {
        total = client = 0;
        if (_failed || !EnsureQuery()) return false;
        if (PdhCollectQueryData(_query) != 0) return false;

        var perEngine = new Dictionary<string, double>();
        string pidTag = $"pid_{clientPid}_";
        foreach (var (name, value) in ReadInstances())
        {
            int e = name.IndexOf("engtype_", StringComparison.OrdinalIgnoreCase);
            string engine = e >= 0 ? name[e..] : name;
            perEngine[engine] = perEngine.GetValueOrDefault(engine) + value;
            if (clientPid > 0 && name.Contains(pidTag, StringComparison.OrdinalIgnoreCase)) client += value;
        }

        if (perEngine.Count == 0) return false;
        total = Math.Min(100, perEngine.Values.Max());
        client = Math.Min(100, client);
        return true;
    }

    private bool EnsureQuery()
    {
        if (_query != IntPtr.Zero) return true;
        try
        {
            if (PdhOpenQueryW(null, IntPtr.Zero, out _query) != 0 ||
                PdhAddEnglishCounterW(_query, CounterPath, IntPtr.Zero, out _counter) != 0)
            {
                Close();
                _failed = true;
                return false;
            }
            PdhCollectQueryData(_query);
            return true;
        }
        catch (Exception)
        {
            Close();
            _failed = true;
            return false;
        }
    }

    private IEnumerable<(string Name, double Value)> ReadInstances()
    {
        uint size = 0, count = 0;
        if (PdhGetFormattedCounterArrayW(_counter, FormatDouble, ref size, out count, IntPtr.Zero) != MoreData || size == 0)
            yield break;

        IntPtr buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetFormattedCounterArrayW(_counter, FormatDouble, ref size, out count, buffer) != 0)
                yield break;
            int itemSize = IntPtr.Size == 8 ? 24 : 16;
            int valueOffset = IntPtr.Size == 8 ? 16 : 8;
            for (int i = 0; i < count; i++)
            {
                IntPtr item = buffer + i * itemSize;
                uint status = (uint)Marshal.ReadInt32(item, IntPtr.Size);
                if (status > 1) continue;
                string? name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(item));
                double value = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, valueOffset));
                if (name != null && value > 0) yield return (name, value);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private void Close()
    {
        if (_query != IntPtr.Zero) PdhCloseQuery(_query);
        _query = _counter = IntPtr.Zero;
    }

    public void Dispose() => Close();

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQueryW(string? dataSource, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounterW(IntPtr query, string path, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint bufferSize, out uint itemCount, IntPtr items);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}
