using System.Runtime.InteropServices;

namespace NetBot.App;

internal static class DarkTheme
{
    public static readonly Color Bg = Color.FromArgb(0x18, 0x1A, 0x20);
    public static readonly Color Surface = Color.FromArgb(0x22, 0x25, 0x2E);
    public static readonly Color Input = Color.FromArgb(0x1B, 0x1E, 0x26);
    public static readonly Color LogBg = Color.FromArgb(0x13, 0x15, 0x1B);
    public static readonly Color Border = Color.FromArgb(0x34, 0x3A, 0x4A);
    public static readonly Color ButtonBg = Color.FromArgb(0x2D, 0x33, 0x42);
    public static readonly Color ButtonHover = Color.FromArgb(0x38, 0x40, 0x52);
    public static readonly Color Text = Color.FromArgb(0xE4, 0xE6, 0xEB);
    public static readonly Color Muted = Color.FromArgb(0x9A, 0xA0, 0xB0);
    public static readonly Color Accent = Color.FromArgb(0x3B, 0x82, 0xF6);
    public static readonly Color AccentDark = Color.FromArgb(0x25, 0x55, 0xA8);
    public static readonly Color Success = Color.FromArgb(0x4A, 0xDE, 0x80);
    public static readonly Color SuccessBtn = Color.FromArgb(0x1F, 0x6F, 0x4A);
    public static readonly Color Danger = Color.FromArgb(0xF8, 0x71, 0x71);
    public static readonly Color DangerBtn = Color.FromArgb(0x8E, 0x2D, 0x35);
    public static readonly Color Warning = Color.FromArgb(0xFB, 0xBF, 0x24);
    public static readonly Color HpFill = Color.FromArgb(0xDC, 0x26, 0x26);
    public static readonly Color MpFill = Color.FromArgb(0x25, 0x63, 0xEB);

    public static readonly Font UiFont = new("Segoe UI", 9.5f, FontStyle.Regular);
    public static readonly Font BoldFont = new("Segoe UI", 9.5f, FontStyle.Bold);
    public static readonly Font MonoFont = new("Consolas", 9f, FontStyle.Regular);

    public static void ApplyDarkTitleBar(IntPtr handle)
    {
        if (handle == IntPtr.Zero) return;
        int dark = 1;
        // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (Win10 2004+ / Win11), 19 = older Win10 builds
        if (DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int)) != 0)
            DwmSetWindowAttribute(handle, 19, ref dark, sizeof(int));
    }

    public static void StyleButton(Button b, Color? back = null)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.BackColor = back ?? ButtonBg;
        b.ForeColor = Text;
        b.FlatAppearance.BorderColor = back.HasValue ? ControlPaint.Light(back.Value, 0.2f) : Border;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.MouseOverBackColor = back.HasValue ? ControlPaint.Light(back.Value, 0.12f) : ButtonHover;
        b.Padding = new Padding(8, 3, 8, 3);
        b.Cursor = Cursors.Hand;
        b.Font = UiFont;
    }

    public static void ApplyRecursive(Control root)
    {
        switch (root)
        {
            case Button btn:
                if (btn.FlatStyle != FlatStyle.Flat)
                    StyleButton(btn);
                break;

            case TextBox tb:
                tb.BackColor = tb.ReadOnly && tb.Multiline ? LogBg : Input;
                tb.ForeColor = Text;
                tb.BorderStyle = BorderStyle.FixedSingle;
                tb.Font = tb.Multiline ? MonoFont : UiFont;
                break;

            case ListBox lb:
                lb.BackColor = Input;
                lb.ForeColor = Text;
                lb.BorderStyle = BorderStyle.FixedSingle;
                lb.Font = UiFont;
                break;

            case ComboBox cb:
                cb.BackColor = Input;
                cb.ForeColor = Text;
                cb.FlatStyle = FlatStyle.Flat;
                cb.Font = UiFont;
                break;

            case NumericUpDown num:
                num.BackColor = Input;
                num.ForeColor = Text;
                num.BorderStyle = BorderStyle.FixedSingle;
                num.Font = UiFont;
                break;

            case TrackBar trk:
                trk.BackColor = Surface;
                break;

            case GroupBox gb:
                gb.BackColor = Surface;
                gb.ForeColor = Text;
                gb.Font = BoldFont;
                break;

            case CheckBox chk:
                chk.ForeColor = Text;
                chk.BackColor = Color.Transparent;
                chk.Font = UiFont;
                break;

            case Label lbl:
                if (lbl.ForeColor == SystemColors.ControlText || lbl.ForeColor == Color.Black)
                    lbl.ForeColor = Text;
                else if (lbl.ForeColor == Color.DimGray)
                    lbl.ForeColor = Muted;
                lbl.BackColor = Color.Transparent;
                if (lbl.Font == SystemFonts.DefaultFont)
                    lbl.Font = UiFont;
                break;

            case TabPage tp:
                tp.BackColor = Bg;
                tp.ForeColor = Text;
                break;

            case DarkTabControl:
                break;

            case Panel pnl:
                if (pnl.BackColor == SystemColors.Control || pnl.BackColor == SystemColors.ControlLight)
                    pnl.BackColor = Surface;
                pnl.ForeColor = Text;
                break;
        }

        foreach (Control child in root.Controls)
            ApplyRecursive(child);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}

/// <summary>Tam koyu temalı özel boyamalı TabControl (standart WinForms beyaz şeridini ortadan kaldırır).</summary>
internal sealed class DarkTabControl : TabControl
{
    public DarkTabControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SizeMode = TabSizeMode.Fixed;
        ItemSize = new Size(145, 34);
        Font = DarkTheme.BoldFont;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(DarkTheme.Bg);

        using var borderPen = new Pen(DarkTheme.Border);
        using var surfaceBrush = new SolidBrush(DarkTheme.Surface);
        using var inactiveBrush = new SolidBrush(DarkTheme.Bg);
        using var accentBrush = new SolidBrush(DarkTheme.Accent);

        for (int i = 0; i < TabCount; i++)
        {
            var rect = GetTabRect(i);
            bool selected = i == SelectedIndex;
            g.FillRectangle(selected ? surfaceBrush : inactiveBrush, rect);
            g.DrawRectangle(borderPen, rect.X, rect.Y, rect.Width - 1, rect.Height - 1);

            if (selected)
                g.FillRectangle(accentBrush, rect.X, rect.Bottom - 3, rect.Width, 3);

            TextRenderer.DrawText(
                g,
                TabPages[i].Text,
                selected ? DarkTheme.BoldFont : DarkTheme.UiFont,
                rect,
                selected ? DarkTheme.Text : DarkTheme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        if (TabCount > 0)
        {
            var pageRect = DisplayRectangle;
            g.DrawRectangle(borderPen, pageRect.X - 1, pageRect.Y - 1, pageRect.Width + 1, pageRect.Height + 1);
        }
    }
}

/// <summary>Koyu temaya uyumlu özel HP/MP doluluk çubuğu.</summary>
internal sealed class DarkBar : Control
{
    private int _value;
    public Color FillColor { get; set; } = DarkTheme.HpFill;
    public string OverlayText { get; set; } = "-";

    public int Value
    {
        get => _value;
        set
        {
            int clamped = Math.Clamp(value, 0, 100);
            if (_value == clamped) return;
            _value = clamped;
            Invalidate();
        }
    }

    public DarkBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        Size = new Size(320, 24);
        Font = DarkTheme.BoldFont;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var bgBrush = new SolidBrush(DarkTheme.Input);
        using var fillBrush = new SolidBrush(FillColor);
        using var borderPen = new Pen(DarkTheme.Border);

        g.FillRectangle(bgBrush, rect);
        if (_value > 0)
        {
            int w = (int)((Width - 2) * (_value / 100.0));
            if (w > 0)
                g.FillRectangle(fillBrush, 1, 1, w, Height - 2);
        }
        g.DrawRectangle(borderPen, rect);

        TextRenderer.DrawText(
            g,
            OverlayText,
            Font,
            ClientRectangle,
            DarkTheme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
