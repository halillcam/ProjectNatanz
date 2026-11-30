using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NetBot.Core.Launch;

/// <summary>
/// Başlatılan <c>sro_client.exe</c> penceresini Win32 <c>ShowWindow</c> API ile
/// ekrandan ve görev çubuğundan tamamen gizler veya geri gösterir.
/// </summary>
public sealed class ClientWindowHelper
{
    private const int SwHide = 0;
    private const int SwShow = 5;
    private const int SwRestore = 9;
    private const uint GwOwner = 4;

    private readonly List<IntPtr> _hiddenWindows = new();
    private int _clientPid;

    public bool IsHidden { get; private set; }

    public void SetClientPid(int pid)
    {
        _clientPid = pid;
        _hiddenWindows.Clear();
        IsHidden = false;
    }

    /// <summary>Client penceresinin görünürlüğünü değiştirir. Yeni gizlilik durumunu döner.</summary>
    public bool Toggle(Action<string>? log = null)
    {
        if (IsHidden)
        {
            Show(log);
            return false;
        }
        return Hide(log);
    }

    public bool Hide(Action<string>? log = null)
    {
        var handles = FindClientWindows(onlyVisible: true);
        if (handles.Count == 0)
        {
            log?.Invoke("Gizlenecek açık sro_client.exe penceresi bulunamadı.");
            return false;
        }

        _hiddenWindows.Clear();
        foreach (var hwnd in handles)
        {
            ShowWindow(hwnd, SwHide);
            _hiddenWindows.Add(hwnd);
        }

        IsHidden = true;
        log?.Invoke("Client penceresi gizlendi.");
        return true;
    }

    public void Show(Action<string>? log = null)
    {
        var targets = new List<IntPtr>();
        foreach (var hwnd in _hiddenWindows)
        {
            if (IsWindow(hwnd))
                targets.Add(hwnd);
        }

        if (targets.Count == 0)
            targets = FindClientWindows(onlyVisible: false);

        foreach (var hwnd in targets)
        {
            ShowWindow(hwnd, IsIconic(hwnd) ? SwRestore : SwShow);
            SetForegroundWindow(hwnd);
        }

        _hiddenWindows.Clear();
        IsHidden = false;
        if (targets.Count > 0)
            log?.Invoke("Client penceresi gösterildi.");
    }

    public void EnsureVisible()
    {
        if (IsHidden || _hiddenWindows.Count > 0)
            Show();
    }

    private List<IntPtr> FindClientWindows(bool onlyVisible)
    {
        var pids = new HashSet<int>();
        if (_clientPid > 0)
        {
            try
            {
                using var p = Process.GetProcessById(_clientPid);
                if (!p.HasExited) pids.Add(_clientPid);
            }
            catch { }
        }

        if (pids.Count == 0)
        {
            foreach (var p in Process.GetProcessesByName("sro_client"))
            {
                try { pids.Add(p.Id); }
                finally { p.Dispose(); }
            }
        }

        var result = new List<IntPtr>();
        if (pids.Count == 0) return result;

        EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out uint pid);
            if (!pids.Contains((int)pid)) return true;
            if (GetWindow(hwnd, GwOwner) != IntPtr.Zero) return true;
            if (onlyVisible && !IsWindowVisible(hwnd)) return true;
            result.Add(hwnd);
            return true;
        }, IntPtr.Zero);

        return result;
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
