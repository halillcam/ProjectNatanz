using System.Runtime.InteropServices;

namespace ProjectNatanz.Core.Platform;

public readonly record struct HotkeyBinding(bool Ctrl, bool Alt, bool Shift, int VirtualKey, string DisplayText)
{
    public bool IsValid => VirtualKey != 0;
}

/// <summary>
/// Oyun penceresi odaktayken bile klavye/fare kısayollarını (F1, Alt+Q, XButton1 vb.)
/// <c>GetAsyncKeyState</c> ile düşük gecikmeli ve pencere bağımsız izler.
/// </summary>
public sealed class GlobalHotkeyMonitor : IDisposable
{
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12; // Alt
    private const int VkShift = 0x10;
    private const int PollIntervalMs = 25;

    private readonly Timer _timer;
    private readonly object _lock = new();
    private HotkeyBinding _binding;
    private bool _wasDown;
    private bool _disposed;

    public bool IsConfigured
    {
        get { lock (_lock) return _binding.IsValid; }
    }

    public bool IsPressed
    {
        get { lock (_lock) return _binding.IsValid && _wasDown; }
    }

    public string CurrentDisplayText
    {
        get { lock (_lock) return _binding.IsValid ? _binding.DisplayText : ""; }
    }

    public event Action? Pressed;
    public event Action? Released;

    public GlobalHotkeyMonitor()
    {
        _timer = new Timer(_ => Poll(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Configure(string? hotkeySpec)
    {
        lock (_lock)
        {
            if (_disposed) return;
            _wasDown = false;
            if (TryParse(hotkeySpec, out var parsed))
            {
                _binding = parsed;
                _timer.Change(PollIntervalMs, PollIntervalMs);
            }
            else
            {
                _binding = default;
                _timer.Change(Timeout.Infinite, Timeout.Infinite);
            }
        }
    }

    private void Poll()
    {
        HotkeyBinding b;
        lock (_lock)
        {
            if (_disposed || !_binding.IsValid) return;
            b = _binding;
        }

        bool down = IsKeyDown(b.VirtualKey)
                    && (!b.Ctrl || IsKeyDown(VkControl))
                    && (!b.Alt || IsKeyDown(VkMenu))
                    && (!b.Shift || IsKeyDown(VkShift));

        bool triggerPress = false;
        bool triggerRelease = false;

        lock (_lock)
        {
            if (!_binding.IsValid || _binding.VirtualKey != b.VirtualKey)
                return;
            if (down && !_wasDown)
            {
                _wasDown = true;
                triggerPress = true;
            }
            else if (!down && _wasDown)
            {
                _wasDown = false;
                triggerRelease = true;
            }
        }

        if (triggerPress) Pressed?.Invoke();
        else if (triggerRelease) Released?.Invoke();
    }

    private static bool IsKeyDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    public static bool TryParse(string? spec, out HotkeyBinding binding)
    {
        binding = default;
        if (string.IsNullOrWhiteSpace(spec))
            return false;

        bool ctrl = false, alt = false, shift = false;
        int mainVk = 0;
        string mainName = "";

        var parts = spec.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var raw in parts)
        {
            if (raw.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) ||
                raw.Equals("Control", StringComparison.OrdinalIgnoreCase))
            {
                ctrl = true;
                continue;
            }
            if (raw.Equals("Alt", StringComparison.OrdinalIgnoreCase))
            {
                alt = true;
                continue;
            }
            if (raw.Equals("Shift", StringComparison.OrdinalIgnoreCase))
            {
                shift = true;
                continue;
            }

            if (TryMapKeyNameToVk(raw, out int vk, out string canonical))
            {
                mainVk = vk;
                mainName = canonical;
            }
            else
            {
                return false;
            }
        }

        if (mainVk == 0)
            return false;

        var tokens = new List<string>(4);
        if (ctrl) tokens.Add("Ctrl");
        if (alt) tokens.Add("Alt");
        if (shift) tokens.Add("Shift");
        tokens.Add(mainName);

        binding = new HotkeyBinding(ctrl, alt, shift, mainVk, string.Join("+", tokens));
        return true;
    }

    private static bool TryMapKeyNameToVk(string token, out int vk, out string canonical)
    {
        vk = 0;
        canonical = token;
        string u = token.Trim().ToUpperInvariant();

        if (u.Length == 1)
        {
            char c = u[0];
            if (c is >= 'A' and <= 'Z') { vk = c; canonical = u; return true; }
            if (c is >= '0' and <= '9') { vk = c; canonical = u; return true; }
        }

        if (u.Length == 2 && u[0] == 'D' && u[1] is >= '0' and <= '9')
        {
            vk = u[1];
            canonical = u[1].ToString();
            return true;
        }

        if (u.StartsWith("F") && int.TryParse(u[1..], out int fNum) && fNum is >= 1 and <= 24)
        {
            vk = 0x70 + (fNum - 1);
            canonical = $"F{fNum}";
            return true;
        }

        if (u.StartsWith("NUMPAD") && int.TryParse(u[6..], out int nNum) && nNum is >= 0 and <= 9)
        {
            vk = 0x60 + nNum;
            canonical = $"NumPad{nNum}";
            return true;
        }

        switch (u)
        {
            case "XBUTTON1": case "MOUSE4": vk = 0x05; canonical = "XButton1"; return true;
            case "XBUTTON2": case "MOUSE5": vk = 0x06; canonical = "XButton2"; return true;
            case "MBUTTON": case "MIDDLE": case "MOUSE3": vk = 0x04; canonical = "MButton"; return true;
            case "SPACE": vk = 0x20; canonical = "Space"; return true;
            case "TAB": vk = 0x09; canonical = "Tab"; return true;
            case "CAPSLOCK": case "CAPITAL": vk = 0x14; canonical = "CapsLock"; return true;
            case "ENTER": case "RETURN": vk = 0x0D; canonical = "Enter"; return true;
            case "BACK": case "BACKSPACE": vk = 0x08; canonical = "Back"; return true;
            case "INSERT": vk = 0x2D; canonical = "Insert"; return true;
            case "DELETE": vk = 0x2E; canonical = "Delete"; return true;
            case "HOME": vk = 0x24; canonical = "Home"; return true;
            case "END": vk = 0x23; canonical = "End"; return true;
            case "PAGEUP": case "PRIOR": vk = 0x21; canonical = "PageUp"; return true;
            case "PAGEDOWN": case "NEXT": vk = 0x22; canonical = "PageDown"; return true;
            case "UP": vk = 0x26; canonical = "Up"; return true;
            case "DOWN": vk = 0x28; canonical = "Down"; return true;
            case "LEFT": vk = 0x25; canonical = "Left"; return true;
            case "RIGHT": vk = 0x27; canonical = "Right"; return true;
            case "OEMTILDE": case "OEM3": case "TILDE": case "`": vk = 0xC0; canonical = "Oemtilde"; return true;
            case "OEMMINUS": case "-": vk = 0xBD; canonical = "OemMinus"; return true;
            case "OEMPLUS": case "=": vk = 0xBB; canonical = "OemPlus"; return true;
        }

        return false;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            _timer.Change(Timeout.Infinite, Timeout.Infinite);
        }
        _timer.Dispose();
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);
}
