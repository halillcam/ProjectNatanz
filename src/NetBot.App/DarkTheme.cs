using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;

namespace NetBot.App;

/// <summary>
/// Klasik Silkroad Online Option (Seçenekler) penceresi renk paleti ve sıfır parlamalı (flicker-free) özel GDI+ kontrolleri.
/// </summary>
internal static class DarkTheme
{
    private static readonly PropertyInfo? DoubleBufferedProp =
        typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);

    // Klasik Silkroad Online Option Penceresi Paleti
    public static readonly Color Bg = Color.FromArgb(0x12, 0x12, 0x12);               // Koyu taş antrasit ana zemin
    public static readonly Color Surface = Color.FromArgb(0x1C, 0x1C, 0x1C);          // Koyu şerit panel / kart
    public static readonly Color StripBg = Color.FromArgb(0x22, 0x22, 0x22);          // Ayar satırı şerit kutusu
    public static readonly Color Input = Color.FromArgb(0x08, 0x08, 0x08);            // Koyu girdi zemini
    public static readonly Color LogBg = Color.FromArgb(0x0B, 0x0B, 0x0B);            // Alt konsol zemini

    // Antik Altın / Bronz Çerçeveler
    public static readonly Color Border = Color.FromArgb(0x8C, 0x7A, 0x4E);           // Ana antik altın/bronz çerçeve
    public static readonly Color BorderLight = Color.FromArgb(0xD6, 0xC0, 0x80);      // Açık altın kenar vurgusu
    public static readonly Color BorderSubtle = Color.FromArgb(0x4C, 0x4C, 0x4C);     // İç şerit ince kenarlık
    public static readonly Color GoldTitle = Color.FromArgb(0xEC, 0xC8, 0x6A);        // Kart başlık altın-krem rengi

    // Sekme Renkleri (Aktif Buz Mavisi / Pasif Koyu Antrasit)
    public static readonly Color TabActiveTop = Color.FromArgb(0x5C, 0x95, 0xD4);     // Parlak buz mavisi üst
    public static readonly Color TabActiveBottom = Color.FromArgb(0x23, 0x4F, 0x8E);  // Parlak buz mavisi alt
    public static readonly Color TabActiveBorder = Color.FromArgb(0xA4, 0xC8, 0xF2);  // Buz mavisi kenar parlaması
    public static readonly Color TabInactiveTop = Color.FromArgb(0x2C, 0x30, 0x48);   // Pasif sekme üst
    public static readonly Color TabInactiveBottom = Color.FromArgb(0x1A, 0x1C, 0x2C);// Pasif sekme alt
    public static readonly Color TabHoverTop = Color.FromArgb(0x2E, 0x34, 0x4C);

    // Klasik SRO Antik Altın-Bronz Buton Gradyanı
    public static readonly Color ButtonTop = Color.FromArgb(0x8E, 0x7D, 0x4E);
    public static readonly Color ButtonBottom = Color.FromArgb(0x57, 0x4A, 0x29);
    public static readonly Color ButtonHoverTop = Color.FromArgb(0xA6, 0x93, 0x5E);
    public static readonly Color ButtonHoverBottom = Color.FromArgb(0x68, 0x58, 0x32);
    public static readonly Color ButtonPressedTop = Color.FromArgb(0x48, 0x3C, 0x20);
    public static readonly Color ButtonPressedBottom = Color.FromArgb(0x66, 0x57, 0x31);
    public static readonly Color ButtonDisabledBg = Color.FromArgb(0x2A, 0x2A, 0x2A);

    // Checkbox Tik (Parlak Turuncu-Kırmızı)
    public static readonly Color CheckTick = Color.FromArgb(0xE3, 0x36, 0x24);
    public static readonly Color CheckTickHighlight = Color.FromArgb(0xFF, 0x7C, 0x5C);

    // Metin & Durum Renkleri
    public static readonly Color Text = Color.FromArgb(0xEC, 0xEC, 0xEC);             // Krem / Beyaz
    public static readonly Color Muted = Color.FromArgb(0xA2, 0xA2, 0xA2);            // Açık taş grisi
    public static readonly Color Accent = Color.FromArgb(0x5C, 0x95, 0xD4);
    public static readonly Color AccentDark = Color.FromArgb(0x23, 0x4F, 0x8E);
    public static readonly Color Success = Color.FromArgb(0x65, 0xDF, 0x8A);
    public static readonly Color Danger = Color.FromArgb(0xFF, 0x52, 0x52);
    public static readonly Color AlarmRed = Color.FromArgb(0xFF, 0x42, 0x42);
    public static readonly Color Warning = Color.FromArgb(0xF5, 0xBE, 0x4F);
    public static readonly Color HpFill = Color.FromArgb(0xC9, 0x2A, 0x2A);
    public static readonly Color MpFill = Color.FromArgb(0x2B, 0x6C, 0xB0);

    public static readonly Font UiFont = new("Tahoma", 8.75f, FontStyle.Regular);
    public static readonly Font BoldFont = new("Tahoma", 8.75f, FontStyle.Bold);
    public static readonly Font TitleFont = new("Tahoma", 9f, FontStyle.Bold);
    public static readonly Font MonoFont = new("Consolas", 9f, FontStyle.Regular);
    public static readonly Font MonoBoldFont = new("Consolas", 9f, FontStyle.Bold);

    public static void ApplyDarkTitleBar(IntPtr handle)
    {
        if (handle == IntPtr.Zero) return;
        int dark = 1;
        if (DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int)) != 0)
            DwmSetWindowAttribute(handle, 19, ref dark, sizeof(int));
    }

    /// <summary>
    /// Reflection ile form, TabControl, TabPage, Panel, FlowLayoutPanel ve tüm alt kontrollere
    /// DoubleBuffered = true uygulayarak sekme geçişlerindeki beyaz parlamayı ortadan kaldırır.
    /// </summary>
    public static void EnableDoubleBufferRecursive(Control root)
    {
        if (root is not RichTextBox && root is not TextBox && root is not NumericUpDown)
        {
            try { DoubleBufferedProp?.SetValue(root, true, null); }
            catch { }
        }

        foreach (Control child in root.Controls)
            EnableDoubleBufferRecursive(child);
    }

    public static void ApplyRecursive(Control root)
    {
        switch (root)
        {
            case SroButton:
            case SroCheckBox:
            case SroGroupBox:
            case SroTabControl:
            case SroSettingStrip:
            case SroBar:
                break;

            case RichTextBox rtb:
                rtb.BackColor = LogBg;
                rtb.ForeColor = Text;
                rtb.BorderStyle = BorderStyle.None;
                rtb.Font = MonoFont;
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

/// <summary>Sıfır beyaz parlamalı, çift tamponlamalı TabPage.</summary>
internal sealed class SroTabPage : TabPage
{
    private const int WmEraseBkgnd = 0x0014;

    public SroTabPage(string text) : base(text)
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        DoubleBuffered = true;
        BackColor = DarkTheme.Bg;
        ForeColor = DarkTheme.Text;
        Padding = new Padding(12);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmEraseBkgnd)
        {
            m.Result = (IntPtr)1;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var b = new SolidBrush(DarkTheme.Bg);
        e.Graphics.FillRectangle(b, e.ClipRectangle);
    }
}

/// <summary>Çift tamponlamalı, WM_ERASEBKGND beyaz parlaması bastırılmış FlowLayoutPanel.</summary>
internal sealed class SroFlowPanel : FlowLayoutPanel
{
    private const int WmEraseBkgnd = 0x0014;

    public SroFlowPanel()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        DoubleBuffered = true;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmEraseBkgnd)
        {
            m.Result = (IntPtr)1;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Color col = BackColor == Color.Transparent ? (Parent?.BackColor ?? DarkTheme.Bg) : BackColor;
        if (col == Color.Transparent) col = DarkTheme.Bg;
        using var b = new SolidBrush(col);
        e.Graphics.FillRectangle(b, e.ClipRectangle);
    }
}

/// <summary>
/// Klasik Silkroad Online kesik köşeli (chamfered) sekme kontrolü.
/// Aktif sekme parlak buz mavisi (#4DA6E8 -> #2D7BB8) ve beyaz yazılı,
/// pasif sekmeler koyu antrasit gri ve antik bronz (#6E6245) kenarlıklıdır.
/// </summary>
internal sealed class SroTabControl : TabControl
{
    private const int WmEraseBkgnd = 0x0014;
    private int _hoverIndex = -1;

    public SroTabControl()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        DoubleBuffered = true;
        SizeMode = TabSizeMode.Fixed;
        ItemSize = new Size(156, 34);
        Padding = new Point(12, 4);
        Font = DarkTheme.BoldFont;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmEraseBkgnd)
        {
            m.Result = (IntPtr)1;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnSelecting(TabControlCancelEventArgs e)
    {
        SuspendLayout();
        base.OnSelecting(e);
    }

    protected override void OnSelected(TabControlEventArgs e)
    {
        base.OnSelected(e);
        ResumeLayout(false);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int idx = -1;
        for (int i = 0; i < TabCount; i++)
        {
            if (GetTabRect(i).Contains(e.Location))
            {
                idx = i;
                break;
            }
        }
        if (idx != _hoverIndex)
        {
            _hoverIndex = idx;
            Invalidate(new Rectangle(0, 0, Width, ItemSize.Height + 6));
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverIndex != -1)
        {
            _hoverIndex = -1;
            Invalidate(new Rectangle(0, 0, Width, ItemSize.Height + 6));
        }
    }

    private static GraphicsPath CreateChamferedTabPath(Rectangle r, int cut)
    {
        var path = new GraphicsPath();
        int left = r.Left;
        int right = r.Right - 1;
        int top = r.Top;
        int bottom = r.Bottom;

        path.AddLine(left, bottom, left, top + cut);
        path.AddLine(left, top + cut, left + cut, top);
        path.AddLine(left + cut, top, right - cut, top);
        path.AddLine(right - cut, top, right, top + cut);
        path.AddLine(right, top + cut, right, bottom);
        path.CloseFigure();
        return path;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var bgBrush = new SolidBrush(DarkTheme.Bg))
            g.FillRectangle(bgBrush, ClientRectangle);

        var pageRect = DisplayRectangle;
        var frameRect = new Rectangle(pageRect.X - 2, pageRect.Y - 2, pageRect.Width + 3, pageRect.Height + 3);

        for (int i = 0; i < TabCount; i++)
        {
            var raw = GetTabRect(i);
            bool selected = i == SelectedIndex;
            bool hovered = i == _hoverIndex;

            var rect = new Rectangle(
                raw.X + 2,
                selected ? raw.Y + 1 : raw.Y + 4,
                raw.Width - 4,
                selected ? raw.Height - 1 : raw.Height - 4);

            using var path = CreateChamferedTabPath(rect, 7);
            if (selected)
            {
                using var fill = new LinearGradientBrush(rect, DarkTheme.TabActiveTop, DarkTheme.TabActiveBottom, LinearGradientMode.Vertical);
                g.FillPath(fill, path);

                using var glowPen = new Pen(DarkTheme.TabActiveBorder, 1.2f);
                g.DrawLine(glowPen, rect.Left + 7, rect.Top + 1, rect.Right - 8, rect.Top + 1);
                g.DrawPath(glowPen, path);
            }
            else
            {
                Color topCol = hovered ? DarkTheme.TabHoverTop : DarkTheme.TabInactiveTop;
                using var fill = new LinearGradientBrush(rect, topCol, DarkTheme.TabInactiveBottom, LinearGradientMode.Vertical);
                g.FillPath(fill, path);

                using var borderPen = new Pen(hovered ? DarkTheme.BorderLight : DarkTheme.Border, 1f);
                g.DrawPath(borderPen, path);
            }

            TextRenderer.DrawText(
                g,
                TabPages[i].Text,
                selected ? DarkTheme.BoldFont : DarkTheme.UiFont,
                rect,
                selected ? Color.White : (hovered ? DarkTheme.Text : DarkTheme.Muted),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        if (TabCount > 0)
        {
            using var outerPen = new Pen(DarkTheme.Border, 1f);
            using var innerPen = new Pen(DarkTheme.BorderSubtle, 1f);
            g.DrawRectangle(outerPen, frameRect);
            g.DrawRectangle(innerPen, frameRect.X + 1, frameRect.Y + 1, frameRect.Width - 2, frameRect.Height - 2);

            if (SelectedIndex >= 0 && SelectedIndex < TabCount)
            {
                var selRect = GetTabRect(SelectedIndex);
                using var seamPen = new Pen(DarkTheme.TabActiveBottom, 2f);
                g.DrawLine(seamPen, selRect.Left + 3, frameRect.Top, selRect.Right - 4, frameRect.Top);
            }
        }
    }
}

/// <summary>
/// Klasik Silkroad Online antik altın-bronz gradyanlı (#6B5D42 -> #4A3F2C),
/// ince açık altın kenarlıklı ve krem/beyaz (#F2ECE1) yazılı buton.
/// </summary>
internal sealed class SroButton : Button
{
    private bool _hovered;
    private bool _pressed;

    public Color? AccentIndicator { get; set; }

    public SroButton()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        DoubleBuffered = true;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Font = DarkTheme.UiFont;
        ForeColor = DarkTheme.Text;
        BackColor = DarkTheme.ButtonBottom;
        Padding = new Padding(10, 4, 10, 4);
        MinimumSize = new Size(76, 28);
        Margin = new Padding(3, 2, 4, 2);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        base.OnMouseDown(mevent);
        if (mevent.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        base.OnMouseUp(mevent);
        _pressed = false;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        if (rect.Width <= 1 || rect.Height <= 1) return;

        if (!Enabled)
        {
            using var disBrush = new SolidBrush(DarkTheme.ButtonDisabledBg);
            g.FillRectangle(disBrush, rect);
            using var disBorder = new Pen(DarkTheme.BorderSubtle);
            g.DrawRectangle(disBorder, rect);
        }
        else
        {
            Color top = _pressed
                ? DarkTheme.ButtonPressedTop
                : _hovered ? DarkTheme.ButtonHoverTop : DarkTheme.ButtonTop;
            Color bot = _pressed
                ? DarkTheme.ButtonPressedBottom
                : _hovered ? DarkTheme.ButtonHoverBottom : DarkTheme.ButtonBottom;

            using var grad = new LinearGradientBrush(rect, top, bot, LinearGradientMode.Vertical);
            g.FillRectangle(grad, rect);

            using var hiPen = new Pen(Color.FromArgb(_pressed ? 40 : 95, 0xE6, 0xD3, 0xA3));
            g.DrawLine(hiPen, 1, 1, Width - 2, 1);

            using var borderPen = new Pen(_hovered ? DarkTheme.BorderLight : Color.FromArgb(0xB8, 0xA4, 0x6C));
            g.DrawRectangle(borderPen, rect);
            using var innerPen = new Pen(Color.FromArgb(110, 0, 0, 0));
            g.DrawRectangle(innerPen, 1, 1, Width - 3, Height - 3);

            if (AccentIndicator.HasValue)
            {
                using var dotBrush = new SolidBrush(AccentIndicator.Value);
                g.FillRectangle(dotBrush, 3, 4, 3, Height - 8);
            }
        }

        var textRect = ClientRectangle;
        if (AccentIndicator.HasValue)
            textRect = new Rectangle(textRect.X + 4, textRect.Y, textRect.Width - 4, textRect.Height);
        if (_pressed && Enabled)
            textRect.Offset(0, 1);

        if (Enabled)
        {
            var shadowRect = textRect;
            shadowRect.Offset(1, 1);
            TextRenderer.DrawText(g, Text, Font, shadowRect, Color.FromArgb(180, 14, 12, 10),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            Enabled ? DarkTheme.Text : Color.FromArgb(0x74, 0x6F, 0x66),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

/// <summary>
/// Klasik Silkroad Online Option onay kutusu:
/// Antik altın/bronz kare çerçeve, koyu iç zemin ve işaretliyken parlak turuncu-kırmızı (#D94E28) tik işareti.
/// </summary>
internal sealed class SroCheckBox : CheckBox
{
    private bool _hovered;

    public SroCheckBox()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        DoubleBuffered = true;
        AutoSize = true;
        Cursor = Cursors.Hand;
        Font = DarkTheme.UiFont;
        ForeColor = DarkTheme.Text;
        BackColor = Color.Transparent;
        Padding = new Padding(4, 2, 4, 2);
        Margin = new Padding(3, 4, 8, 4);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var textSize = TextRenderer.MeasureText(Text, Font);
        return new Size(textSize.Width + 28, Math.Max(22, textSize.Height + 6));
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        Color parentBg = Parent?.BackColor ?? DarkTheme.StripBg;
        if (parentBg == Color.Transparent) parentBg = DarkTheme.Surface;
        using (var clearBrush = new SolidBrush(parentBg))
            g.FillRectangle(clearBrush, ClientRectangle);

        const int boxSize = 15;
        int boxY = (Height - boxSize) / 2;
        var boxRect = new Rectangle(2, boxY, boxSize, boxSize);

        using (var bgBrush = new SolidBrush(DarkTheme.Input))
            g.FillRectangle(bgBrush, boxRect);

        using (var borderPen = new Pen(_hovered ? Color.FromArgb(0xB4, 0xB4, 0xB4) : Color.FromArgb(0x7A, 0x7A, 0x7A), 1f))
            g.DrawRectangle(borderPen, boxRect);

        using (var innerPen = new Pen(Color.FromArgb(140, 8, 8, 10), 1f))
            g.DrawRectangle(innerPen, boxRect.X + 1, boxRect.Y + 1, boxRect.Width - 2, boxRect.Height - 2);

        if (Checked)
        {
            using var glowBrush = new SolidBrush(Color.FromArgb(35, DarkTheme.CheckTick));
            g.FillRectangle(glowBrush, boxRect.X + 2, boxRect.Y + 2, boxRect.Width - 3, boxRect.Height - 3);

            var p1 = new PointF(boxRect.Left + 3.2f, boxRect.Top + 7.6f);
            var p2 = new PointF(boxRect.Left + 6.4f, boxRect.Bottom - 3.2f);
            var p3 = new PointF(boxRect.Right - 2.6f, boxRect.Top + 3.2f);

            using var tickPen = new Pen(DarkTheme.CheckTick, 2.5f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round,
            };
            g.DrawLines(tickPen, new[] { p1, p2, p3 });

            using var hiPen = new Pen(DarkTheme.CheckTickHighlight, 0.9f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
            };
            g.DrawLine(hiPen, p2.X, p2.Y - 0.8f, p3.X - 0.5f, p3.Y + 0.4f);
        }

        var textRect = new Rectangle(boxRect.Right + 7, 0, Width - boxRect.Right - 7, Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            Enabled ? DarkTheme.Text : DarkTheme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

/// <summary>
/// Klasik Silkroad Online Option grup paneli: koyu antrasit (#242529) gövde,
/// antik altın/bronz (#6E6245) dış çerçeve ve üst başlık şeridi.
/// </summary>
internal sealed class SroGroupBox : Panel
{
    private const int HeaderHeight = 26;
    private readonly Panel _content = new()
    {
        Dock = DockStyle.Fill,
        BackColor = DarkTheme.Surface,
        Padding = new Padding(8, 6, 8, 6),
    };

    public string Title { get; set; } = "";
    public Panel ContentPanel => _content;

    public SroGroupBox(string title, int width, int height)
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        DoubleBuffered = true;
        Title = title;
        Width = width;
        Height = height;
        BackColor = DarkTheme.Surface;
        ForeColor = DarkTheme.Text;
        Padding = new Padding(2, HeaderHeight + 1, 2, 2);
        Margin = new Padding(0, 0, 12, 12);
        Controls.Add(_content);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);

        using (var bgBrush = new SolidBrush(DarkTheme.Surface))
            g.FillRectangle(bgBrush, rect);

        var headerRect = new Rectangle(1, 1, Width - 2, HeaderHeight - 1);
        using (var hdrGrad = new LinearGradientBrush(
            headerRect,
            Color.FromArgb(0x32, 0x2F, 0x28),
            Color.FromArgb(0x21, 0x20, 0x1E),
            LinearGradientMode.Vertical))
        {
            g.FillRectangle(hdrGrad, headerRect);
        }

        var titleRect = new Rectangle(10, 1, Width - 20, HeaderHeight - 1);
        TextRenderer.DrawText(
            g,
            Title,
            DarkTheme.TitleFont,
            titleRect,
            DarkTheme.GoldTitle,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        using var goldPen = new Pen(DarkTheme.Border, 1f);
        using var subPen = new Pen(DarkTheme.BorderSubtle, 1f);
        g.DrawLine(goldPen, 1, HeaderHeight, Width - 2, HeaderHeight);
        g.DrawRectangle(goldPen, rect);
        g.DrawRectangle(subPen, 1, 1, Width - 3, Height - 3);
    }
}

/// <summary>Klasik Silkroad Option koyu şerit ayar satırı kutusu (#242529 + ince bronz kenar).</summary>
internal sealed class SroSettingStrip : FlowLayoutPanel
{
    public SroSettingStrip()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        DoubleBuffered = true;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FlowDirection = FlowDirection.LeftToRight;
        WrapContents = false;
        BackColor = DarkTheme.StripBg;
        Padding = new Padding(6, 3, 6, 3);
        Margin = new Padding(0, 2, 0, 4);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        if (rect.Width <= 1 || rect.Height <= 1) return;
        using var bg = new System.Drawing.Drawing2D.LinearGradientBrush(rect,
            Color.FromArgb(0x2A, 0x2A, 0x2A), Color.FromArgb(0x1B, 0x1B, 0x1B),
            System.Drawing.Drawing2D.LinearGradientMode.Vertical);
        using var border = new Pen(DarkTheme.BorderSubtle);
        g.FillRectangle(bg, rect);
        g.DrawRectangle(border, rect);
    }
}

/// <summary>Klasik SRO tarzı antik bronz çerçeveli HP/MP doluluk çubuğu.</summary>
internal sealed class SroBar : Control
{
    private int _value;
    private string _overlayText = "-";
    public Color FillColor { get; set; } = DarkTheme.HpFill;

    public string OverlayText
    {
        get => _overlayText;
        set
        {
            if (_overlayText == value) return;
            _overlayText = value;
            Invalidate();
        }
    }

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

    public SroBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        DoubleBuffered = true;
        Size = new Size(340, 24);
        Font = DarkTheme.BoldFont;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var bgBrush = new SolidBrush(DarkTheme.Input);
        using var borderPen = new Pen(DarkTheme.Border);

        g.FillRectangle(bgBrush, rect);
        if (_value > 0)
        {
            int w = (int)((Width - 2) * (_value / 100.0));
            if (w > 0)
            {
                var fillRect = new Rectangle(1, 1, w, Height - 2);
                using var grad = new LinearGradientBrush(
                    fillRect,
                    ControlPaint.Light(FillColor, 0.25f),
                    ControlPaint.Dark(FillColor, 0.25f),
                    LinearGradientMode.Vertical);
                g.FillRectangle(grad, fillRect);
            }
        }
        g.DrawRectangle(borderPen, rect);

        var shadow = ClientRectangle;
        shadow.Offset(1, 1);
        TextRenderer.DrawText(g, _overlayText, Font, shadow, Color.FromArgb(190, 0, 0, 0),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, _overlayText, Font, ClientRectangle, DarkTheme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Sistem tepsisi sağ tık menüsünü klasik SRO koyu-bronz görünümüyle ve net onay tikiyle (✓) boyar.</summary>
internal sealed class SroMenuRenderer : ToolStripProfessionalRenderer
{
    public SroMenuRenderer() : base(new SroColorTable()) { }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = DarkTheme.Text;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var r = e.ImageRectangle;
        var box = new Rectangle(r.X + 1, r.Y + 1, Math.Min(16, r.Width - 2), Math.Min(16, r.Height - 2));
        using (var bg = new SolidBrush(DarkTheme.Input))
            g.FillRectangle(bg, box);
        using (var border = new Pen(DarkTheme.BorderLight))
            g.DrawRectangle(border, box);

        var p1 = new PointF(box.Left + 3.2f, box.Top + 8.0f);
        var p2 = new PointF(box.Left + 6.5f, box.Bottom - 3.3f);
        var p3 = new PointF(box.Right - 2.8f, box.Top + 3.3f);
        using var pen = new Pen(DarkTheme.CheckTick, 2.3f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        g.DrawLines(pen, new[] { p1, p2, p3 });
    }

    private sealed class SroColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => DarkTheme.Surface;
        public override Color MenuBorder => DarkTheme.Border;
        public override Color MenuItemBorder => DarkTheme.TabActiveTop;
        public override Color MenuItemSelected => DarkTheme.TabActiveBottom;
        public override Color CheckBackground => DarkTheme.Input;
        public override Color CheckPressedBackground => DarkTheme.Input;
        public override Color CheckSelectedBackground => DarkTheme.TabActiveBottom;
        public override Color ImageMarginGradientBegin => DarkTheme.Bg;
        public override Color ImageMarginGradientMiddle => DarkTheme.Bg;
        public override Color ImageMarginGradientEnd => DarkTheme.Bg;
        public override Color SeparatorDark => DarkTheme.BorderSubtle;
        public override Color SeparatorLight => DarkTheme.Border;
    }
}
