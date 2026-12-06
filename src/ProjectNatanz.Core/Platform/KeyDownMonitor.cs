using System.Runtime.InteropServices;

namespace ProjectNatanz.Core.Platform;

/// <summary>
/// Düşük seviyeli klavye kancası (WH_KEYBOARD_LL): atanan tuşa basıldığı anı, oyun tuşu işlemeden önce yakalar.
/// Yoklama (polling) yapan <see cref="GlobalHotkeyMonitor"/>'den farkı gecikmesiz olmasıdır; her basış
/// (basılı tutmadaki tekrarlar dahil) <see cref="Pressed"/> olayını tetikler. Olay kanca thread'inde çalışır: kısa tutulmalı.
/// </summary>
public sealed class KeyDownMonitor : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;
    private const int WmQuit = 0x0012;

    private readonly object _lock = new();
    private HotkeyBinding _binding;
    private Thread? _thread;
    private uint _threadId;
    private LowLevelKeyboardProc? _proc;

    public event Action? Pressed;

    public string CurrentDisplayText
    {
        get { lock (_lock) return _binding.IsValid ? _binding.DisplayText : ""; }
    }

    /// <summary>Tuşu ayarlar; geçersiz/boş ise kanca kaldırılır.</summary>
    public void Configure(string? hotkeySpec)
    {
        bool valid = GlobalHotkeyMonitor.TryParse(hotkeySpec, out var parsed);
        lock (_lock) _binding = valid ? parsed : default;
        if (valid) EnsureHook();
        else StopHook();
    }

    private void EnsureHook()
    {
        lock (_lock)
        {
            if (_thread != null) return;
            using var ready = new ManualResetEventSlim();
            _thread = new Thread(() => HookLoop(ready)) { IsBackground = true, Name = "KeyDownMonitor" };
            _thread.Start();
            ready.Wait(1000);
        }
    }

    private void HookLoop(ManualResetEventSlim ready)
    {
        _threadId = GetCurrentThreadId();
        _proc = HookProc;
        IntPtr hook = SetWindowsHookEx(WhKeyboardLl, _proc, GetModuleHandle(null), 0);
        ready.Set();
        if (hook == IntPtr.Zero) return;
        while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }
        UnhookWindowsHookEx(hook);
    }

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam == WmKeyDown || wParam == WmSysKeyDown))
        {
            int vk = Marshal.ReadInt32(lParam);
            if (Matches(vk))
            {
                try { Pressed?.Invoke(); }
                catch { }
            }
        }
        return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }

    private bool Matches(int vk)
    {
        HotkeyBinding b;
        lock (_lock) b = _binding;
        if (!b.IsValid || b.VirtualKey != vk) return false;
        return (!b.Ctrl || IsDown(0x11)) && (!b.Alt || IsDown(0x12)) && (!b.Shift || IsDown(0x10));
    }

    private static bool IsDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    private void StopHook()
    {
        Thread? t;
        lock (_lock)
        {
            t = _thread;
            _thread = null;
        }
        if (t == null) return;
        PostThreadMessage(_threadId, WmQuit, IntPtr.Zero, IntPtr.Zero);
        t.Join(1000);
    }

    public void Dispose() => StopHook();

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr Hwnd;
        public uint Message;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern int GetMessage(out Msg lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);
    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Msg lpMsg);
    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref Msg lpMsg);
    [DllImport("user32.dll")]
    private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);
    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
}
