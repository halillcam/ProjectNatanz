using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ProjectNatanz.Core.Platform;

/// <summary>
/// Teşhis kaydı (<c>logs\diagnostics.log</c>): yakalanmamış hataları ve dakikada bir sağlık satırını
/// (bellek, handle, thread, GDI/USER nesneleri) yazar. Uzun süre açık kalınca oluşan yavaşlama,
/// bellek artışı veya çökmenin sebebini sonradan görebilmek içindir. Dosya 2 MB'ı geçince yenilenir.
/// </summary>
public static class DiagnosticsLog
{
    private const long MaxBytes = 2 * 1024 * 1024;
    private const int HealthIntervalMs = 60_000;

    private static readonly object Sync = new();
    private static string _path = "";
    private static Timer? _timer;
    private static Func<string>? _extra;

    public static void Install(string directory, Func<string>? extraInfo = null)
    {
        _extra = extraInfo;
        try
        {
            Directory.CreateDirectory(directory);
            _path = Path.Combine(directory, "diagnostics.log");
        }
        catch { return; }

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Write("ÇÖKME (yakalanmamış hata)", e.ExceptionObject?.ToString() ?? "?");
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Write("Gözlenmeyen görev hatası", e.Exception?.ToString() ?? "?");
            e.SetObserved();
        };
        Write("Başladı", $"sürüm {typeof(DiagnosticsLog).Assembly.GetName().Version}, pid {Environment.ProcessId}");
        _timer = new Timer(_ => Health(), null, HealthIntervalMs, HealthIntervalMs);
    }

    public static void Error(string what, Exception ex) => Write(what, ex.ToString());

    private static void Health()
    {
        try
        {
            using var p = Process.GetCurrentProcess();
            long ws = p.WorkingSet64 / (1024 * 1024);
            long heap = GC.GetTotalMemory(false) / (1024 * 1024);
            int gdi = GetGuiResources(p.Handle, 0), user = GetGuiResources(p.Handle, 1);
            string extra = _extra?.Invoke() ?? "";
            Write("sağlık", $"WS {ws} MB, heap {heap} MB, handle {p.HandleCount}, thread {p.Threads.Count}, GDI {gdi}, USER {user}, GC0/1/2 {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)} {extra}");
        }
        catch { }
    }

    private static void Write(string kind, string text)
    {
        if (_path.Length == 0) return;
        try
        {
            lock (Sync)
            {
                if (File.Exists(_path) && new FileInfo(_path).Length > MaxBytes)
                    File.Move(_path, _path + ".old", true);
                File.AppendAllText(_path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {kind}: {text}{Environment.NewLine}", Encoding.UTF8);
            }
        }
        catch { }
    }

    [DllImport("user32.dll")]
    private static extern int GetGuiResources(IntPtr hProcess, int flags);
}
