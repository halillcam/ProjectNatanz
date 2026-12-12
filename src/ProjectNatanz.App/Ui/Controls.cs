using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace ProjectNatanz.App.Ui;

/// <summary>Kendini çizen etkileşimli kontrollerin temeli: üzerine gelme / basılı durum takibi ve kapsayıcı zemini.</summary>
internal abstract class NControl : Control
{
    protected bool Hovered;
    protected bool Pressed;

    protected NControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Cursor = Cursors.Hand;
        Font = Theme.Label;
        ForeColor = Theme.OnSurface;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var b = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(b, ClientRectangle);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hovered = false; Pressed = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) { Pressed = true; Invalidate(); }
    }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Pressed = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
        Parent?.PerformLayout();
    }

    protected bool ShowFocus => Focused && ShowFocusCues;

    private Size _designSize;

    /// <summary>
    /// Kodun verdiği boyut (ctor veya Width/Size ataması) "tasarım boyutu" olarak saklanır;
    /// düzen panellerinin geçici küçültmeleri bunu değiştirmez, böylece tercih boyutu kalıcı küçülmez.
    /// </summary>
    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
    {
        if (Lay.Arranging == 0)
        {
            if ((specified & BoundsSpecified.Width) != 0) _designSize.Width = width;
            if ((specified & BoundsSpecified.Height) != 0) _designSize.Height = height;
        }
        base.SetBoundsCore(x, y, width, height, specified);
    }

    public override Size GetPreferredSize(Size proposedSize) =>
        _designSize.IsEmpty ? base.GetPreferredSize(proposedSize) : _designSize;
}

internal enum ButtonKind
{
    Default,
    Primary,
    Success,
    Danger,
    DangerOutline,
    Ghost,
}

/// <summary>Yuvarlak köşeli düğme; isteğe bağlı Segoe Fluent glif ikonu.</summary>
internal sealed class NButton : NControl
{
    private ButtonKind _kind;
    private string? _glyph;

    public NButton(string text = "", string? glyph = null, ButtonKind kind = ButtonKind.Default)
    {
        Text = text;
        _glyph = glyph;
        _kind = kind;
        Font = Theme.LabelStrong;
        Size = GetPreferredSize(Size.Empty);
    }

    public ButtonKind Kind { get => _kind; set { _kind = value; Invalidate(); } }
    public string? Glyph { get => _glyph; set { _glyph = value; Invalidate(); } }
    public bool Compact { get; set; }
    /// <summary>Glif yalnızca (kare düğme).</summary>
    public bool IconOnly { get; set; }

    public void PerformClick()
    {
        if (Enabled) OnClick(EventArgs.Empty);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        int h = Theme.Px(Compact ? 26 : Theme.ControlHeight);
        if (IconOnly) return new Size(h, h);
        int w = Theme.Measure(Text, Font).Width + Theme.Px(28);
        if (!string.IsNullOrEmpty(_glyph)) w += Theme.Px(22);
        return new Size(w, h);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Space or Keys.Enter) PerformClick();
    }

    private (Color Bg, Color Border, Color Fg) Colors()
    {
        if (!Enabled) return (Theme.SurfaceLow, Theme.OutlineVariant, Theme.Disabled);
        return _kind switch
        {
            ButtonKind.Primary => (Pressed ? Theme.Mix(Theme.PrimaryContainer, Color.Black, .15f) : Hovered ? Theme.Primary : Theme.PrimaryContainer,
                Color.Transparent, Theme.OnPrimaryContainer),
            ButtonKind.Success => (Pressed ? Theme.Mix(Theme.Success, Color.Black, .15f) : Hovered ? Theme.Mix(Theme.Success, Color.White, .12f) : Theme.Success,
                Color.Transparent, Theme.OnSuccess),
            ButtonKind.Danger => (Pressed ? Theme.Mix(Theme.Error, Color.Black, .15f) : Hovered ? Theme.Mix(Theme.Error, Color.White, .12f) : Theme.Error,
                Color.Transparent, Theme.OnError),
            ButtonKind.DangerOutline => (Pressed ? Theme.ErrorContainer : Theme.SurfaceHigh,
                Hovered ? Theme.Error : Theme.OutlineVariant, Theme.OnErrorContainer),
            ButtonKind.Ghost => (Pressed ? Theme.SurfaceHighest : Hovered ? Theme.SurfaceHigh : BackColor,
                Color.Transparent, Hovered ? Theme.OnSurface : Theme.OnSurfaceVariant),
            _ => (Pressed ? Theme.SurfaceHighest : Hovered ? Theme.Mix(Theme.SurfaceHigh, Theme.SurfaceHighest, .5f) : Theme.SurfaceHigh,
                Hovered ? Theme.Primary : Theme.OutlineVariant, Theme.OnSurface),
        };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var (bg, border, fg) = Colors();
        var r = new Rectangle(0, 0, Width, Height);
        Theme.FillRound(g, r, Theme.Px(Theme.Radius), bg, ShowFocus ? Theme.Primary : border);

        if (IconOnly)
        {
            Theme.Glyph(g, _glyph ?? "", r, fg, Theme.IconSmall);
            return;
        }
        int textW = Theme.Measure(Text, Font).Width;
        int glyphW = string.IsNullOrEmpty(_glyph) ? 0 : Theme.Px(22);
        int x = Math.Max(Theme.Px(8), (Width - textW - glyphW) / 2);
        if (Pressed) r.Offset(0, 1);
        if (glyphW > 0)
        {
            var gr = Theme.Mirror(new Rectangle(x, r.Y, Theme.Px(18), Height), Width);
            Theme.Glyph(g, _glyph!, gr, fg, Theme.IconSmall);
        }
        var tr = Theme.Mirror(new Rectangle(x + glyphW, r.Y, Math.Max(1, Width - x - glyphW - Theme.Px(6)), Height), Width);
        Theme.TextLeft(g, Text, Font, tr, fg);
    }
}

/// <summary>Açma/kapama anahtarı (switch) + etiket. Klasik onay kutusunun yerini alır.</summary>
internal sealed class NToggle : NControl
{
    private bool _checked;

    public NToggle(string text = "", bool isChecked = false)
    {
        Text = text;
        _checked = isChecked;
        Size = GetPreferredSize(Size.Empty);
    }

    public event EventHandler? CheckedChanged;

    /// <summary>Anahtar kapalıyken/açıkken etiket rengi (ör. kırmızı uyarı satırları için).</summary>
    public Color? LabelColor { get; set; }

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private int TrackW => Theme.Px(34);
    private int TrackH => Theme.Px(18);

    public override Size GetPreferredSize(Size proposedSize)
    {
        int textW = string.IsNullOrEmpty(Text) ? 0 : Theme.Measure(Text, Font).Width + Theme.Px(10);
        return new Size(TrackW + textW + Theme.Px(2), Theme.Px(26));
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Focus();
        Checked = !Checked;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Space) Checked = !Checked;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var track = Theme.Mirror(new Rectangle(Theme.Px(1), (Height - TrackH) / 2, TrackW, TrackH), Width);
        Color fill = !Enabled ? Theme.SurfaceHigh : _checked ? Theme.PrimaryContainer : Theme.SurfaceHighest;
        Color border = !Enabled ? Theme.OutlineVariant : _checked ? Theme.Primary : (Hovered || ShowFocus ? Theme.Outline : Theme.OutlineVariant);
        Theme.FillRound(g, track, TrackH / 2, fill, border);

        int knob = TrackH - Theme.Px(6);
        bool right = _checked ^ Theme.Rtl;
        int kx = right ? track.Right - knob - Theme.Px(3) : track.Left + Theme.Px(3);
        using (var kb = new SolidBrush(!Enabled ? Theme.Disabled : _checked ? Theme.OnPrimaryContainer : Theme.OnSurfaceVariant))
            g.FillEllipse(kb, kx, track.Top + Theme.Px(3), knob, knob);

        if (!string.IsNullOrEmpty(Text))
        {
            var tr = Theme.Mirror(new Rectangle(TrackW + Theme.Px(10), 0, Width - TrackW - Theme.Px(10), Height), Width);
            Theme.TextLeft(g, Text, Font, tr, !Enabled ? Theme.Disabled : LabelColor ?? Theme.OnSurface);
        }
    }
}

/// <summary>Hap şeklinde filtre çipi (log/sohbet filtreleri, derece seçimi). Vurgu rengi kanala göre değişir.</summary>
internal sealed class NChip : NControl
{
    private bool _checked;

    public NChip(string text, Color? accent = null, bool isChecked = false)
    {
        Text = text;
        Accent = accent ?? Theme.Primary;
        _checked = isChecked;
        Font = Theme.SmallStrong;
        Size = GetPreferredSize(Size.Empty);
    }

    public Color Accent { get; set; }
    /// <summary>true: tıklayınca kendi durumunu değiştirir; false: tek seçimli gruplar dışarıdan yönetir.</summary>
    public bool AutoCheck { get; set; } = true;
    public bool ShowDot { get; set; }

    public event EventHandler? CheckedChanged;

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        int w = Theme.Measure(Text, Font).Width + Theme.Px(ShowDot ? 34 : 34);
        return new Size(Math.Max(Theme.Px(36), w), Theme.Px(24));
    }

    protected override void OnClick(EventArgs e)
    {
        if (AutoCheck) Checked = !Checked;
        base.OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Space) OnClick(EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = new Rectangle(0, 0, Width, Height);
        Color bg = _checked ? Theme.Mix(Theme.SurfaceHigh, Accent, .28f) : Hovered ? Theme.SurfaceHighest : Theme.SurfaceLow;
        Color border = _checked ? Accent : ShowFocus || Hovered ? Theme.Outline : Theme.OutlineVariant;
        bool neutral = Accent.ToArgb() == Theme.Primary.ToArgb();
        Color fg = !Enabled ? Theme.Disabled
            : _checked ? Theme.OnSurface
            : neutral ? Theme.OnSurfaceVariant : Theme.Mix(Accent, Theme.OnSurfaceVariant, .45f);
        Theme.FillRound(g, r, Height / 2, bg, border, _checked ? 1.5f : 1f);
        int x = Theme.Px(12);
        if (_checked && !ShowDot && neutral)
        {
            Theme.Glyph(g, Glyphs.Check, Theme.Mirror(new Rectangle(Theme.Px(8), 0, Theme.Px(14), Height), Width), Accent, Theme.IconSmall);
            x += Theme.Px(10);
        }
        if (ShowDot)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var b = new SolidBrush(Accent);
            var dot = Theme.Mirror(new Rectangle(Theme.Px(10), (Height - Theme.Px(7)) / 2, Theme.Px(7), Theme.Px(7)), Width);
            g.FillEllipse(b, dot);
            x += Theme.Px(10);
        }
        Theme.TextLeft(g, Text, Font, Theme.Mirror(new Rectangle(x, 0, Width - x - Theme.Px(8), Height), Width), fg);
    }
}

/// <summary>Durum hapı (bağlantı/bot durumu, "Giant/Unique" rozetleri). Tıklanamaz.</summary>
internal sealed class NPill : Control
{
    private Color _accent = Theme.OnSurfaceVariant;
    private string? _glyph;

    public NPill(string text = "", Color? accent = null, string? glyph = null)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        Text = text;
        _accent = accent ?? Theme.OnSurfaceVariant;
        _glyph = glyph;
        Font = Theme.SmallStrong;
        Size = GetPreferredSize(Size.Empty);
    }

    public Color Accent { get => _accent; set { _accent = value; Invalidate(); } }
    public string? Glyph { get => _glyph; set { _glyph = value; Invalidate(); Parent?.PerformLayout(); } }

    public override Size GetPreferredSize(Size proposedSize)
    {
        int w = Theme.Measure(Text, Font).Width + Theme.Px(22) + (string.IsNullOrEmpty(_glyph) ? 0 : Theme.Px(18));
        return new Size(w, Theme.Px(24));
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
        Parent?.PerformLayout();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var b = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(b, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e) => Draw(e.Graphics, ClientRectangle, Text, _accent, Font, _glyph);

    public static void Draw(Graphics g, Rectangle r, string text, Color accent, Font font, string? glyph = null)
    {
        Color bg = Theme.Mix(Theme.SurfaceLowest, accent, .16f);
        Color border = Color.FromArgb(110, accent);
        Color fg = Theme.Emphasize(accent, .35f);
        Theme.FillRound(g, r, r.Height / 2, bg, border);
        int x = r.X + Theme.Px(10);
        if (!string.IsNullOrEmpty(glyph))
        {
            Theme.Glyph(g, glyph, Theme.Mirror(new Rectangle(x - Theme.Px(2), r.Y, Theme.Px(16), r.Height), r.Width + 2 * r.X), fg, Theme.IconSmall);
            x += Theme.Px(18);
        }
        Theme.TextLeft(g, text, font, Theme.Mirror(new Rectangle(x, r.Y, r.Right - x - Theme.Px(6), r.Height), r.Width + 2 * r.X), fg);
    }

    public static Size Measure(string text, Font font) =>
        new(Theme.Measure(text, font).Width + Theme.Px(20), Theme.Px(20));
}

/// <summary>Sayısal adımlayıcı: [ − | değer birim | + ]; değer elle yazılabilir, basılı tutunca tekrarlar.</summary>
internal sealed class NStepper : NControl, IWheelTarget
{
    private readonly TextBox _edit = new()
    {
        BorderStyle = BorderStyle.None,
        TextAlign = HorizontalAlignment.Center,
        BackColor = Theme.SurfaceLowest,
        ForeColor = Theme.OnSurface,
        Font = Theme.Mono,
    };
    private readonly System.Windows.Forms.Timer _repeat = new() { Interval = 380 };
    private int _value;
    private int _repeatDir;
    private int _hoverZone;

    public NStepper(int min, int max, int value, string suffix = "")
    {
        Minimum = min;
        Maximum = max;
        Suffix = suffix;
        _value = Math.Clamp(value, min, max);
        Cursor = Cursors.Default;
        Controls.Add(_edit);
        _edit.Text = _value.ToString();
        _edit.Leave += (_, _) => Commit();
        _edit.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { Commit(); e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Up) { Value += Step; e.Handled = true; }
            else if (e.KeyCode == Keys.Down) { Value -= Step; e.Handled = true; }
        };
        _edit.KeyPress += (_, e) =>
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar) && !(e.KeyChar == '-' && Minimum < 0))
                e.Handled = true;
        };
        _edit.GotFocus += (_, _) => Invalidate();
        _edit.LostFocus += (_, _) => Invalidate();
        _repeat.Tick += (_, _) =>
        {
            _repeat.Interval = 60;
            Value += _repeatDir * Step;
        };
        Size = new Size(Theme.Px(116), Theme.Px(Theme.ControlHeight));
    }

    public int Minimum { get; }
    public int Maximum { get; }
    public int Step { get; set; } = 1;
    public string Suffix { get; }
    public event EventHandler? ValueChanged;

    public int Value
    {
        get => _value;
        set
        {
            int v = Math.Clamp(value, Minimum, Maximum);
            if (!_edit.Focused || _edit.Text != v.ToString()) _edit.Text = v.ToString();
            if (v == _value) return;
            _value = v;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Commit()
    {
        if (int.TryParse(_edit.Text.Trim(), out int v)) Value = v;
        _edit.Text = _value.ToString();
    }

    private int Zone => Theme.Px(26);
    private int SuffixW => string.IsNullOrEmpty(Suffix) ? 0 : Theme.Measure(Suffix, Theme.Small).Width + Theme.Px(4);

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int editH = _edit.PreferredHeight;
        int w = Width - 2 * Zone - SuffixW - Theme.Px(4);
        _edit.SetBounds(Zone + Theme.Px(2), (Height - editH) / 2, Math.Max(10, w), editH);
    }

    public bool OnWheel(int delta)
    {
        if (!_edit.Focused && !Focused) return false;
        Value += Math.Sign(delta) * Step;
        return true;
    }

    private int ZoneAt(Point p) => p.X < Zone ? -1 : p.X > Width - Zone ? 1 : 0;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int z = ZoneAt(e.Location);
        if (z != _hoverZone) { _hoverZone = z; Cursor = z == 0 ? Cursors.IBeam : Cursors.Hand; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hoverZone = 0;
        StopRepeat();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        int z = ZoneAt(e.Location);
        if (z == 0)
        {
            _edit.Focus();
            return;
        }
        Commit();
        _repeatDir = z;
        Value += z * Step;
        _repeat.Interval = 380;
        _repeat.Start();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        StopRepeat();
    }

    private void StopRepeat()
    {
        _repeat.Stop();
        _repeatDir = 0;
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        _edit.Enabled = Enabled;
        _edit.ForeColor = Enabled ? Theme.OnSurface : Theme.Disabled;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _repeat.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = new Rectangle(0, 0, Width, Height);
        bool focus = _edit.Focused;
        Theme.FillRound(g, r, Theme.Px(Theme.Radius), Theme.SurfaceLowest, focus ? Theme.Primary : Hovered ? Theme.Outline : Theme.OutlineVariant);
        using (var pen = new Pen(Theme.OutlineVariant))
        {
            g.DrawLine(pen, Zone, Theme.Px(5), Zone, Height - Theme.Px(6));
            g.DrawLine(pen, Width - Zone, Theme.Px(5), Width - Zone, Height - Theme.Px(6));
        }
        Color minus = !Enabled ? Theme.Disabled : _hoverZone == -1 ? Theme.Primary : Theme.OnSurfaceVariant;
        Color plus = !Enabled ? Theme.Disabled : _hoverZone == 1 ? Theme.Primary : Theme.OnSurfaceVariant;
        Theme.Glyph(g, Glyphs.Remove, new Rectangle(0, 0, Zone, Height), minus, Theme.IconSmall);
        Theme.Glyph(g, Glyphs.Add, new Rectangle(Width - Zone, 0, Zone, Height), plus, Theme.IconSmall);
        if (SuffixW > 0)
        {
            var sr = new Rectangle(Width - Zone - SuffixW - Theme.Px(2), 0, SuffixW, Height);
            Theme.TextLeft(g, Suffix, Theme.Small, sr, Theme.OnSurfaceVariant, ellipsis: false);
        }
    }
}

/// <summary>Kaydırıcı (ses seviyesi, yarıçap). Değer etiketi sağda.</summary>
internal sealed class NSlider : NControl, IWheelTarget
{
    private int _value;
    private bool _drag;

    public NSlider(int min, int max, int value)
    {
        Minimum = min;
        Maximum = max;
        _value = Math.Clamp(value, min, max);
        Size = new Size(Theme.Px(220), Theme.Px(26));
    }

    public int Minimum { get; }
    public int Maximum { get; }
    public Func<int, string> Format { get; set; } = v => $"%{v}";
    public event EventHandler? ValueChanged;

    public int Value
    {
        get => _value;
        set
        {
            int v = Math.Clamp(value, Minimum, Maximum);
            if (v == _value) return;
            _value = v;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private int LabelW => Theme.Px(46);
    private Rectangle Track => new(Theme.Px(8), Height / 2 - Theme.Px(3), Math.Max(10, Width - LabelW - Theme.Px(16)), Theme.Px(6));

    private void SetFromX(int x)
    {
        var t = Track;
        float ratio = Math.Clamp((x - t.Left) / (float)t.Width, 0f, 1f);
        if (Theme.Rtl) ratio = 1f - ratio;
        Value = Minimum + (int)Math.Round(ratio * (Maximum - Minimum));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        _drag = true;
        Capture = true;
        SetFromX(Theme.Rtl ? Width - e.X : e.X);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_drag) SetFromX(Theme.Rtl ? Width - e.X : e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _drag = false;
        Capture = false;
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Right or Keys.Up) Value += 1;
        else if (e.KeyCode is Keys.Left or Keys.Down) Value -= 1;
        else if (e.KeyCode == Keys.PageUp) Value += 10;
        else if (e.KeyCode == Keys.PageDown) Value -= 10;
    }

    public bool OnWheel(int delta)
    {
        if (!Focused) return false;
        Value += Math.Sign(delta) * Math.Max(1, (Maximum - Minimum) / 20);
        return true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var t = Theme.Mirror(Track, Width);
        Theme.FillRound(g, t, t.Height / 2, Theme.SurfaceLowest, Theme.OutlineVariant);
        float ratio = Maximum == Minimum ? 0 : (_value - Minimum) / (float)(Maximum - Minimum);
        int fillW = (int)(Track.Width * ratio);
        if (fillW > 0)
        {
            var fr = Theme.Mirror(new Rectangle(Track.X, Track.Y, fillW, Track.Height), Width);
            Theme.FillRound(g, fr, fr.Height / 2, Enabled ? Theme.PrimaryContainer : Theme.SurfaceHighest);
        }
        int knob = Theme.Px(14);
        int cx = Track.X + fillW;
        var kr = Theme.Mirror(new Rectangle(cx - knob / 2, Height / 2 - knob / 2, knob, knob), Width);
        using (var kb = new SolidBrush(Enabled ? (Hovered || _drag || ShowFocus ? Theme.Emphasize(Theme.Primary, .2f) : Theme.Primary) : Theme.Disabled))
            g.FillEllipse(kb, kr);
        using (var kp = new Pen(Theme.Surface, Theme.Px(2)))
            g.DrawEllipse(kp, kr);
        var lr = Theme.Mirror(new Rectangle(Width - LabelW, 0, LabelW, Height), Width);
        Theme.Text(g, Format(_value), Theme.Mono, lr, Theme.Primary,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

/// <summary>Kenarlıksız yerel TextBox'ı saran, yuvarlak çerçeveli metin kutusu (yer tutucu + isteğe bağlı ikon).</summary>
internal sealed class NTextBox : NControl
{
    private const int EmSetCueBanner = 0x1501;
    private string _placeholder = "";

    public NTextBox(string text = "", string placeholder = "", string? glyph = null, bool mono = false)
    {
        Glyph = glyph;
        Cursor = Cursors.IBeam;
        Inner = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.SurfaceLowest,
            ForeColor = Theme.OnSurface,
            Font = mono ? Theme.Mono : Theme.Body,
            Text = text,
        };
        Controls.Add(Inner);
        Inner.GotFocus += (_, _) => Invalidate();
        Inner.LostFocus += (_, _) => Invalidate();
        Inner.TextChanged += (_, _) => OnTextChanged(EventArgs.Empty);
        Inner.HandleCreated += (_, _) => ApplyCue();
        _placeholder = placeholder;
        Size = new Size(Theme.Px(200), Theme.Px(Theme.ControlHeight));
    }

    public TextBox Inner { get; }
    public string? Glyph { get; set; }

    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string Text
    {
        get => Inner?.Text ?? "";
        set { if (Inner != null && Inner.Text != (value ?? "")) Inner.Text = value ?? ""; }
    }

    protected override void OnTextChanged(EventArgs e)
    {
        // NControl.OnTextChanged düzen tetikler; metin kutusu boyutu metne bağlı değil.
        Invalidate();
        TextChangedProxy?.Invoke(this, e);
    }

    /// <summary>İçerideki TextBox metni değiştiğinde tetiklenir.</summary>
    public new event EventHandler? TextChanged
    {
        add => TextChangedProxy += value;
        remove => TextChangedProxy -= value;
    }

    private event EventHandler? TextChangedProxy;

    public string Placeholder
    {
        get => _placeholder;
        set { _placeholder = value; ApplyCue(); }
    }

    public bool ReadOnly
    {
        get => Inner.ReadOnly;
        set => Inner.ReadOnly = value;
    }

    private void ApplyCue()
    {
        if (Inner.IsHandleCreated)
            SendMessage(Inner.Handle, EmSetCueBanner, (IntPtr)1, _placeholder);
    }

    private int GlyphW => string.IsNullOrEmpty(Glyph) ? 0 : Theme.Px(22);

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int h = Inner.PreferredHeight;
        var r = Theme.Mirror(new Rectangle(Theme.Px(10) + GlyphW, (Height - h) / 2, Math.Max(10, Width - Theme.Px(20) - GlyphW), h), Width);
        Inner.SetBounds(r.X, r.Y, r.Width, r.Height);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Inner.Focus();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Inner.Enabled = Enabled;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        bool focus = Inner.Focused;
        Theme.FillRound(g, new Rectangle(0, 0, Width, Height), Theme.Px(Theme.Radius), Theme.SurfaceLowest,
            focus ? Theme.Primary : Hovered ? Theme.Outline : Theme.OutlineVariant);
        if (GlyphW > 0)
            Theme.Glyph(g, Glyph!, Theme.Mirror(new Rectangle(Theme.Px(8), 0, Theme.Px(18), Height), Width), Theme.OnSurfaceVariant, Theme.IconSmall);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
}

/// <summary>
/// Özel çizimli açılır liste: kapalı hâl, ok ikonu ve açılan liste (NListView) tamamen tema renklerindedir.
/// API'si ComboBox'a yakındır (Items, SelectedIndex, SelectedItem, DroppedDown).
/// </summary>
internal sealed class NComboBox : NControl
{
    private readonly List<object> _items = new();
    private int _selected = -1;
    private ToolStripDropDown? _popup;

    public NComboBox(int width = 260)
    {
        Size = new Size(Theme.Px(width), Theme.Px(Theme.ControlHeight));
        Font = Theme.Body;
    }

    public event EventHandler? SelectedIndexChanged;
    public Func<object, Color?>? ItemColor { get; set; }
    public int MaxVisibleItems { get; set; } = 10;
    /// <summary>Seçili öğenin önünde gösterilen etiket ("Tema: Dracula"); açılır listede yalnızca öğeler görünür.</summary>
    public string Prefix { get; set; } = "";

    public IReadOnlyList<object> Items => _items;
    public bool DroppedDown => _popup is { Visible: true };

    public void SetItems(IEnumerable<object> items, int selectedIndex)
    {
        _items.Clear();
        _items.AddRange(items);
        _selected = -1;
        SelectedIndex = _items.Count == 0 ? -1 : Math.Clamp(selectedIndex, 0, _items.Count - 1);
        Invalidate();
    }

    public int SelectedIndex
    {
        get => _selected;
        set
        {
            int v = value < 0 || value >= _items.Count ? -1 : value;
            if (v == _selected) return;
            _selected = v;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public object? SelectedItem => _selected >= 0 && _selected < _items.Count ? _items[_selected] : null;

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Focus();
        if (DroppedDown) _popup!.Close();
        else OpenPopup();
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Down && e.Alt || e.KeyCode is Keys.F4 or Keys.Enter or Keys.Space) OpenPopup();
        else if (e.KeyCode == Keys.Down) SelectedIndex = Math.Min(_items.Count - 1, _selected + 1);
        else if (e.KeyCode == Keys.Up && _selected > 0) SelectedIndex = _selected - 1;
    }

    private void OpenPopup()
    {
        if (_items.Count == 0) return;
        var list = new NListView
        {
            RowHeight = Theme.Px(28),
            Font = Theme.Body,
            ItemColor = ItemColor,
            Bordered = true,
            HoverSelect = true,
        };
        list.SetItems(_items);
        list.SelectedIndex = _selected;
        int rows = Math.Min(MaxVisibleItems, _items.Count);
        list.Size = new Size(Width, rows * list.RowHeight + Theme.Px(4));
        list.EnsureVisible(_selected);
        var host = new ToolStripControlHost(list) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = list.Size };
        _popup = new ToolStripDropDown
        {
            Padding = Padding.Empty,
            Margin = Padding.Empty,
            DropShadowEnabled = false,
            BackColor = Theme.Background,
            Renderer = new NMenuRenderer(),
        };
        _popup.Items.Add(host);
        list.ItemClicked += (_, _) =>
        {
            SelectedIndex = list.SelectedIndex;
            _popup?.Close();
        };
        _popup.Closed += (_, _) =>
        {
            Invalidate();
            var p = _popup;
            _popup = null;
            BeginInvoke(() => p?.Dispose());
        };
        _popup.Show(this, new Point(0, Height + Theme.Px(2)));
        list.Focus();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        bool open = DroppedDown;
        Theme.FillRound(g, new Rectangle(0, 0, Width, Height), Theme.Px(Theme.Radius), Theme.SurfaceLowest,
            open || ShowFocus ? Theme.Primary : Hovered ? Theme.Outline : Theme.OutlineVariant);
        int arrowW = Theme.Px(28);
        string text = SelectedItem?.ToString() ?? "";
        Color fg = !Enabled ? Theme.Disabled : (SelectedItem != null ? ItemColor?.Invoke(SelectedItem) : null) ?? Theme.OnSurface;
        int textX = Theme.Px(10);
        if (Prefix.Length > 0 && text.Length > 0)
        {
            // Etiket vurgu renginde ("Tema:"), seçili öğe normal renkte.
            string label = Prefix + ": ";
            int lw = Theme.Measure(label.TrimEnd(), Font).Width + Theme.Px(6);
            Theme.TextLeft(g, label.TrimEnd(), Font, Theme.Mirror(new Rectangle(textX, 0, lw, Height), Width), Enabled ? Theme.Primary : Theme.Disabled, false);
            textX += lw;
        }
        Theme.TextLeft(g, text, Font, Theme.Mirror(new Rectangle(textX, 0, Width - arrowW - textX - Theme.Px(2), Height), Width), fg);
        Theme.Glyph(g, open ? Glyphs.ChevronUp : Glyphs.ChevronDown,
            Theme.Mirror(new Rectangle(Width - arrowW, 0, arrowW - Theme.Px(4), Height), Width),
            Enabled ? Theme.OnSurfaceVariant : Theme.Disabled, Theme.IconSmall);
    }
}

/// <summary>Kısayol tuşu yakalayıcı: odaklanınca basılan tuş kombinasyonunu veya fare yan tuşunu alır.</summary>
internal sealed class NHotkeyBox : NControl
{
    public NHotkeyBox()
    {
        Size = new Size(Theme.Px(190), Theme.Px(Theme.ControlHeight));
        Font = Theme.LabelStrong;
    }

    public event KeyEventHandler? KeyCaptured;

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (Focused)
        {
            KeyCaptured?.Invoke(this, new KeyEventArgs(keyData));
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override bool IsInputKey(Keys keyData) => true;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        e.Handled = true;
        e.SuppressKeyPress = true;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        base.OnMouseDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        bool f = Focused;
        Theme.FillRound(g, new Rectangle(0, 0, Width, Height), Theme.Px(Theme.Radius),
            f ? Theme.Mix(Theme.SurfaceLowest, Theme.Primary, .12f) : Theme.SurfaceLowest,
            f ? Theme.Primary : Hovered ? Theme.Outline : Theme.OutlineVariant);
        Theme.Glyph(g, Glyphs.Keyboard, Theme.Mirror(new Rectangle(Theme.Px(8), 0, Theme.Px(18), Height), Width), Theme.OnSurfaceVariant, Theme.IconSmall);
        Theme.TextCenter(g, Text, Font, new Rectangle(Theme.Px(26), 0, Width - Theme.Px(30), Height), f ? Theme.Primary : Theme.OnSurface);
    }
}

/// <summary>İki/üç seçenekli bölümlü seçici (Berserk Evet/Hayır, dil TR/EN/AR).</summary>
internal sealed class NSegmented : NControl
{
    private readonly string[] _options;
    private readonly Color[] _colors;
    private int _selected;
    private int _hover = -1;

    public NSegmented(string[] options, Color[]? colors = null, int selected = 0)
    {
        _options = options;
        _colors = colors ?? options.Select(_ => Theme.PrimaryContainer).ToArray();
        _selected = selected;
        Font = Theme.SmallStrong;
        Size = GetPreferredSize(Size.Empty);
    }

    public event EventHandler? SelectedIndexChanged;
    /// <summary>Devre dışı seçenekler (ör. henüz çevirisi olmayan diller).</summary>
    public HashSet<int> DisabledOptions { get; } = new();

    public int SelectedIndex
    {
        get => _selected;
        set
        {
            if (value == _selected || value < 0 || value >= _options.Length) return;
            _selected = value;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private int SegW => _options.Max(o => Theme.Measure(o, Font).Width) + Theme.Px(20);

    public override Size GetPreferredSize(Size proposedSize) =>
        new(SegW * _options.Length + Theme.Px(4), Theme.Px(26));

    private int IndexAt(Point p)
    {
        int seg = (Width - Theme.Px(4)) / _options.Length;
        int x = Theme.Rtl ? Width - p.X : p.X;
        return Math.Clamp((x - Theme.Px(2)) / Math.Max(1, seg), 0, _options.Length - 1);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int i = IndexAt(e.Location);
        if (i != _hover) { _hover = i; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int i = IndexAt(e.Location);
        if (!DisabledOptions.Contains(i)) SelectedIndex = i;
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int dir = e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Left ? -1 : 0;
        if (dir == 0) return;
        int i = _selected + dir;
        while (i >= 0 && i < _options.Length && DisabledOptions.Contains(i)) i += dir;
        if (i >= 0 && i < _options.Length) SelectedIndex = i;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.FillRound(g, new Rectangle(0, 0, Width, Height), Theme.Px(6), Theme.SurfaceLowest, ShowFocus ? Theme.Outline : Theme.OutlineVariant);
        int seg = (Width - Theme.Px(4)) / _options.Length;
        for (int i = 0; i < _options.Length; i++)
        {
            var r = Theme.Mirror(new Rectangle(Theme.Px(2) + i * seg, Theme.Px(2), seg, Height - Theme.Px(4)), Width);
            bool sel = i == _selected;
            bool dis = DisabledOptions.Contains(i);
            if (sel)
                Theme.FillRound(g, r, Theme.Px(4), _colors[i]);
            else if (i == _hover && !dis)
                Theme.FillRound(g, r, Theme.Px(4), Theme.SurfaceHigh);
            Color fg = dis ? Theme.Disabled
                : sel ? (_colors[i].GetBrightness() > 0.45f ? Theme.OnPrimaryContainer : Theme.OnSurface)
                : Theme.OnSurfaceVariant;
            Theme.TextCenter(g, _options[i], Font, r, fg);
        }
    }
}

/// <summary>Sekme başlıkları + seçili sekmenin içeriği (Saldırı / Buff skilleri).</summary>
internal sealed class NTabs : NPanel
{
    private readonly List<(string Title, string? Glyph, Control Page)> _tabs = new();
    private int _selected;
    private int _hover = -1;

    public NTabs()
    {
        Cursor = Cursors.Default;
    }

    public event EventHandler? SelectedIndexChanged;

    private int HeaderH => Theme.Px(36);

    public void AddTab(string title, string? glyph, Control page)
    {
        _tabs.Add((title, glyph, page));
        Controls.Add(page);
        Lay.SetShown(page, _tabs.Count - 1 == _selected);
        PerformLayout();
    }

    public int SelectedIndex
    {
        get => _selected;
        set
        {
            if (value == _selected || value < 0 || value >= _tabs.Count) return;
            _selected = value;
            for (int i = 0; i < _tabs.Count; i++)
                Lay.SetShown(_tabs[i].Page, i == _selected);
            Invalidate();
            PerformLayout();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void SetTitle(int index, string title)
    {
        var t = _tabs[index];
        _tabs[index] = (title, t.Glyph, t.Page);
        Invalidate();
    }

    private List<Rectangle> TabRects()
    {
        var res = new List<Rectangle>();
        int x = 0;
        foreach (var t in _tabs)
        {
            int w = Theme.Measure(t.Title, Theme.LabelStrong).Width + Theme.Px(32) + (t.Glyph != null ? Theme.Px(22) : 0);
            res.Add(Theme.Mirror(new Rectangle(x, 0, w, HeaderH), Width));
            x += w + Theme.Px(4);
        }
        return res;
    }

    protected override void Arrange()
    {
        if (_tabs.Count == 0) return;
        var page = _tabs[_selected].Page;
        int top = HeaderH + Theme.Px(14);
        var r = new Rectangle(0, top, Width, Lay.Pref(page, Width).Height);
        if (page.Bounds != r) page.SetBounds(r.X, r.Y, r.Width, r.Height);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        int width = proposedSize.Width > 0 ? proposedSize.Width : Width;
        int h = HeaderH + Theme.Px(14);
        if (_tabs.Count > 0) h += Lay.Pref(_tabs[_selected].Page, width).Height;
        return new Size(width, h);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int idx = TabRects().FindIndex(r => r.Contains(e.Location));
        if (idx != _hover)
        {
            _hover = idx;
            Cursor = idx >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate(new Rectangle(0, 0, Width, HeaderH + 2));
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1;
        Invalidate(new Rectangle(0, 0, Width, HeaderH + 2));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int idx = TabRects().FindIndex(r => r.Contains(e.Location));
        if (idx >= 0) SelectedIndex = idx;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var rects = TabRects();
        using (var pen = new Pen(Theme.OutlineVariant))
            g.DrawLine(pen, 0, HeaderH, Width, HeaderH);
        for (int i = 0; i < _tabs.Count; i++)
        {
            var r = rects[i];
            bool sel = i == _selected;
            if (sel || i == _hover)
                Theme.FillRound(g, new Rectangle(r.X, r.Y + Theme.Px(2), r.Width, r.Height - Theme.Px(6)), Theme.Px(Theme.Radius),
                    sel ? Theme.SecondaryContainer : Theme.SurfaceHigh);
            Color fg = sel ? Theme.Primary : Theme.OnSurfaceVariant;
            int x = r.X + Theme.Px(16);
            if (_tabs[i].Glyph is { } glyph)
            {
                Theme.Glyph(g, glyph, new Rectangle(x - Theme.Px(2), r.Y, Theme.Px(18), r.Height - Theme.Px(2)), fg, Theme.IconSmall);
                x += Theme.Px(22);
            }
            Theme.TextLeft(g, _tabs[i].Title, Theme.LabelStrong, new Rectangle(x, r.Y, r.Right - x - Theme.Px(8), r.Height - Theme.Px(2)), fg);
            if (sel)
            {
                using var b = new SolidBrush(Theme.Primary);
                g.FillRectangle(b, r.X + Theme.Px(10), HeaderH - Theme.Px(2), r.Width - Theme.Px(20), Theme.Px(2));
            }
        }
    }
}

/// <summary>Yuvarlak dolum çubuğu (HP/MP).</summary>
internal sealed class NBar : Control
{
    private int _value;

    public NBar(Color fill, int height = 12)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        FillColor = fill;
        Size = new Size(Theme.Px(200), Theme.Px(height));
    }

    public Color FillColor { get; set; }

    public int Value
    {
        get => _value;
        set
        {
            int v = Math.Clamp(value, 0, 100);
            if (v == _value) return;
            _value = v;
            Invalidate();
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var b = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(b, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e) => Draw(e.Graphics, ClientRectangle, _value, FillColor);

    public static void Draw(Graphics g, Rectangle r, int value, Color fill)
    {
        Theme.FillRound(g, r, r.Height / 2, Theme.SurfaceLowest, Theme.OutlineVariant);
        int w = (int)((r.Width - 2) * Math.Clamp(value, 0, 100) / 100.0);
        if (w > 0)
        {
            var fr = Theme.Mirror(new Rectangle(r.X + 1, r.Y + 1, Math.Max(w, r.Height - 2), r.Height - 2), r.Width + 2 * r.X);
            Theme.FillRound(g, fr, fr.Height / 2, fill);
        }
    }
}

/// <summary>5 parçalı Berserk göstergesi.</summary>
internal sealed class NSegmentBar : Control
{
    private int _value;

    public NSegmentBar(int height = 12)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        Size = new Size(Theme.Px(200), Theme.Px(height));
    }

    public int Segments { get; set; } = 5;

    public int Value
    {
        get => _value;
        set
        {
            int v = Math.Clamp(value, 0, Segments);
            if (v == _value) return;
            _value = v;
            Invalidate();
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var b = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(b, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e) => Draw(e.Graphics, ClientRectangle, _value, Segments, Theme.Px(6));

    public static void Draw(Graphics g, Rectangle r, int value, int segments, int gap)
    {
        int w = (r.Width - gap * (segments - 1)) / segments;
        for (int i = 0; i < segments; i++)
        {
            var sr = Theme.Mirror(new Rectangle(r.X + i * (w + gap), r.Y, w, r.Height), r.Width + 2 * r.X);
            if (i < value) Theme.FillRound(g, sr, Theme.Px(3), Theme.Berserk);
            else Theme.FillRound(g, sr, Theme.Px(3), Theme.SurfaceHighest, Theme.OutlineVariant);
        }
    }
}
