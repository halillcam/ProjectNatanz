using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ProjectNatanz.App.Ui;

/// <summary>Düzen panellerinin çocuk kontrollere eklediği özellikler (ağırlık, doldurma, satır kırma, gizleme).</summary>
internal sealed class LayoutProps
{
    public float Weight = 1f;
    public bool Fill;
    public int MinWidth;
    public bool Break;
    public bool Hidden;
    public bool NoStretch;
}

internal static class Lay
{
    private static readonly ConditionalWeakTable<Control, LayoutProps> Props = new();

    /// <summary>Düzen panelleri çocuk yerleştirirken &gt; 0 (kontrolün "tasarım boyutu" bu sırada güncellenmez).</summary>
    [ThreadStatic] public static int Arranging;

    public static LayoutProps Of(Control c) => Props.GetValue(c, _ => new LayoutProps());

    /// <summary>NRow içinde sütun ağırlığı ve yan yana sığmak için gereken en az genişlik.</summary>
    public static T Weight<T>(this T c, float weight, int minWidth = 0) where T : Control
    {
        var p = Of(c);
        p.Weight = weight;
        if (minWidth > 0) p.MinWidth = Theme.Px(minWidth);
        return c;
    }

    /// <summary>NFlow içinde satırda kalan genişliği doldurur (en az <paramref name="minWidth"/>).</summary>
    public static T Fill<T>(this T c, int minWidth = 120) where T : Control
    {
        var p = Of(c);
        p.Fill = true;
        p.MinWidth = Theme.Px(minWidth);
        return c;
    }

    /// <summary>NFlow içinde bu kontrolden önce yeni satıra geç.</summary>
    public static T Break<T>(this T c) where T : Control
    {
        Of(c).Break = true;
        return c;
    }

    /// <summary>NStack içinde tam genişliğe yayılmaz, kendi tercih genişliğini kullanır.</summary>
    public static T NoStretch<T>(this T c) where T : Control
    {
        Of(c).NoStretch = true;
        return c;
    }

    public static bool IsHidden(Control c) => Of(c).Hidden;

    public static void SetShown(Control c, bool shown)
    {
        var p = Of(c);
        if (p.Hidden == !shown && c.Visible == shown) return;
        p.Hidden = !shown;
        c.Visible = shown;
        c.Parent?.PerformLayout();
    }

    /// <summary>Kontrolün tercih yüksekliğini verilen genişlik için hesaplar.</summary>
    public static Size Pref(Control c, int width) => c.GetPreferredSize(new Size(Math.Max(1, width), 0));

    /// <summary>Kapsayıcı zincirindeki tüm NPanel'leri yukarıdan aşağı yeniden yerleştirir.</summary>
    public static void RelayoutTree(Control root)
    {
        root.PerformLayout();
        foreach (Control child in root.Controls)
            RelayoutTree(child);
    }
}

/// <summary>Fare tekerleği ile kaydırılabilen bileşenler. true dönerse olay tüketilir.</summary>
internal interface IWheelTarget
{
    bool OnWheel(int delta);
}

/// <summary>
/// WM_MOUSEWHEEL mesajını odak yerine imlecin altındaki ilk kaydırılabilir bileşene yönlendirir.
/// İç liste sınıra dayanınca sayfa kaydırmaya devam eder (scroll chaining).
/// </summary>
internal sealed class WheelMessageFilter : IMessageFilter
{
    private const int WmMouseWheel = 0x020A;

    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg != WmMouseWheel) return false;
        long lp = m.LParam.ToInt64();
        var pt = new POINT { X = (short)(lp & 0xFFFF), Y = (short)((lp >> 16) & 0xFFFF) };
        int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
        var c = Control.FromChildHandle(WindowFromPoint(pt));
        while (c != null)
        {
            if (c is IWheelTarget t && t.OnWheel(delta)) return true;
            c = c.Parent;
        }
        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(POINT p);
}

/// <summary>
/// Tüm özel kapsayıcıların temeli: çift tamponlu, zemini kendisi boyar (beyaz parlama yok),
/// çocuklarını <see cref="Arrange"/> ile yerleştirir ve boyu değişirse üst paneli haberdar eder.
/// </summary>
internal class NPanel : Control
{
    private bool _inLayout;

    public NPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.ContainerControl, true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
    }

    /// <summary>true: yüksekliği içeriğe göre belirlenir (değişince üst panel yeniden düzenlenir).</summary>
    public bool AutoHeight { get; set; } = true;

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var b = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(b, e.ClipRectangle);
    }

    protected Rectangle Inner => new(
        Padding.Left, Padding.Top,
        Math.Max(0, Width - Padding.Horizontal),
        Math.Max(0, Height - Padding.Vertical));

    protected sealed override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (_inLayout || Width <= 0) return;
        _inLayout = true;
        try
        {
            Arrange();
        }
        finally
        {
            _inLayout = false;
        }

        if (AutoHeight && Parent is NPanel parent)
        {
            int want = GetPreferredSize(new Size(Width, 0)).Height;
            if (want != Height) parent.PerformLayout();
        }
    }

    protected virtual void Arrange() { }

    protected IEnumerable<Control> LaidOutChildren()
    {
        foreach (Control c in Controls)
            if (!Lay.IsHidden(c)) yield return c;
    }

    protected static void Place(Control c, Rectangle r, int containerWidth)
    {
        var m = Theme.Mirror(r, containerWidth);
        if (c.Bounds == m) return;
        Lay.Arranging++;
        try
        {
            c.SetBounds(m.X, m.Y, m.Width, m.Height);
        }
        finally
        {
            Lay.Arranging--;
        }
    }
}

/// <summary>Dikey yığın: çocuklar üst üste, tam genişlikte.</summary>
internal class NStack : NPanel
{
    public int Spacing { get; set; } = Theme.Px(Theme.Gap);

    protected override void Arrange()
    {
        var r = Inner;
        int y = r.Top;
        foreach (var c in LaidOutChildren())
        {
            var p = Lay.Of(c);
            var pref = Lay.Pref(c, r.Width);
            int w = p.NoStretch ? Math.Min(pref.Width, r.Width) : r.Width;
            Place(c, new Rectangle(r.Left, y, w, pref.Height), Width);
            y += pref.Height + Spacing;
        }
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        int width = proposedSize.Width > 0 ? proposedSize.Width : Width;
        int inner = Math.Max(1, width - Padding.Horizontal);
        int h = 0, n = 0;
        foreach (var c in LaidOutChildren())
        {
            h += Lay.Pref(c, inner).Height;
            n++;
        }
        if (n > 1) h += Spacing * (n - 1);
        return new Size(width, h + Padding.Vertical);
    }
}

/// <summary>
/// Ağırlıklı yatay satır: çocuklar ağırlıklarına göre genişlik alır ve aynı yükseklikte olur.
/// Toplam en az genişlik sığmazsa otomatik olarak dikey yığına döner (akışkan düzen).
/// </summary>
internal class NRow : NPanel
{
    public int Spacing { get; set; } = Theme.Px(Theme.Gap);
    public bool EqualHeight { get; set; } = true;
    /// <summary>true: çocuklar satırın tüm iç yüksekliğini kaplar (sabit yükseklikli alt dock).</summary>
    public bool FillHeight { get; set; }

    private bool Stacked(int inner, List<Control> kids)
    {
        int need = kids.Sum(c => Lay.Of(c).MinWidth > 0 ? Lay.Of(c).MinWidth : Theme.Px(160)) + Spacing * (kids.Count - 1);
        return kids.Count > 1 && inner < need;
    }

    private List<(Control C, Rectangle R)> Compute(int width)
    {
        var res = new List<(Control, Rectangle)>();
        var kids = LaidOutChildren().ToList();
        int inner = Math.Max(1, width - Padding.Horizontal);
        if (kids.Count == 0) return res;

        if (Stacked(inner, kids))
        {
            int y = Padding.Top;
            foreach (var c in kids)
            {
                int h = Lay.Pref(c, inner).Height;
                res.Add((c, new Rectangle(Padding.Left, y, inner, h)));
                y += h + Spacing;
            }
            return res;
        }

        float total = kids.Sum(c => Math.Max(0.01f, Lay.Of(c).Weight));
        int avail = inner - Spacing * (kids.Count - 1);
        int x = Padding.Left;
        var widths = new int[kids.Count];
        int used = 0;
        for (int i = 0; i < kids.Count; i++)
        {
            widths[i] = i == kids.Count - 1 ? avail - used : (int)(avail * Math.Max(0.01f, Lay.Of(kids[i]).Weight) / total);
            used += widths[i];
        }
        var heights = kids.Select((c, i) => Lay.Pref(c, widths[i]).Height).ToArray();
        int maxH = heights.Length == 0 ? 0 : heights.Max();
        if (FillHeight) maxH = Math.Max(maxH, Height - Padding.Vertical);
        for (int i = 0; i < kids.Count; i++)
        {
            res.Add((kids[i], new Rectangle(x, Padding.Top, widths[i], EqualHeight ? maxH : heights[i])));
            x += widths[i] + Spacing;
        }
        return res;
    }

    protected override void Arrange()
    {
        foreach (var (c, r) in Compute(Width))
            Place(c, r, Width);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        int width = proposedSize.Width > 0 ? proposedSize.Width : Width;
        var items = Compute(width);
        int bottom = items.Count == 0 ? Padding.Top : items.Max(i => i.R.Bottom);
        return new Size(width, bottom + Padding.Bottom);
    }
}

/// <summary>
/// Satır kaydıran akış: küçük kontroller tercih boyutlarında yan yana dizilir, satır içinde dikeyde ortalanır.
/// <see cref="Lay.Fill{T}"/> işaretli kontrol satırda kalan alanı doldurur.
/// </summary>
internal class NFlow : NPanel
{
    public int SpacingX { get; set; } = Theme.Px(10);
    public int SpacingY { get; set; } = Theme.Px(8);

    private List<(Control C, Rectangle R)> Compute(int width)
    {
        var res = new List<(Control, Rectangle)>();
        int inner = Math.Max(1, width - Padding.Horizontal);
        var lines = new List<List<(Control C, int W, int H)>>();
        var cur = new List<(Control C, int W, int H)>();
        int curW = 0;
        foreach (var c in LaidOutChildren())
        {
            var p = Lay.Of(c);
            var pref = c.GetPreferredSize(Size.Empty);
            int w = p.Fill ? Math.Max(p.MinWidth, 1) : Math.Min(pref.Width, inner);
            if (cur.Count > 0 && (p.Break || curW + SpacingX + w > inner))
            {
                lines.Add(cur);
                cur = new();
                curW = 0;
            }
            curW += (cur.Count > 0 ? SpacingX : 0) + w;
            cur.Add((c, w, pref.Height));
        }
        if (cur.Count > 0) lines.Add(cur);

        int y = Padding.Top;
        foreach (var line in lines)
        {
            int lineW = line.Sum(i => i.W) + SpacingX * (line.Count - 1);
            int fills = line.Count(i => Lay.Of(i.C).Fill);
            int extra = fills > 0 ? Math.Max(0, inner - lineW) / fills : 0;
            int lineH = line.Max(i => i.H);
            int x = Padding.Left;
            foreach (var (c, w0, h0) in line)
            {
                int w = Lay.Of(c).Fill ? w0 + extra : w0;
                int h = h0;
                if (Lay.Of(c).Fill && c is NLabel) h = Lay.Pref(c, w).Height;
                res.Add((c, new Rectangle(x, y + (lineH - h) / 2, w, h)));
                x += w + SpacingX;
            }
            y += lineH + SpacingY;
        }
        return res;
    }

    protected override void Arrange()
    {
        foreach (var (c, r) in Compute(Width))
            Place(c, r, Width);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        int width = proposedSize.Width > 0 ? proposedSize.Width : Width;
        var items = Compute(width);
        int bottom = items.Count == 0 ? Padding.Top : items.Max(i => i.R.Bottom);
        return new Size(width, bottom + Padding.Bottom);
    }
}

/// <summary>Tüm çocukları kendi alanını tamamen kaplayacak şekilde yerleştirir (sayfa yığını).</summary>
internal sealed class NFill : NPanel
{
    public NFill() { AutoHeight = false; }

    protected override void Arrange()
    {
        var r = Inner;
        foreach (Control c in Controls)
            if (c.Bounds != r) c.SetBounds(r.X, r.Y, r.Width, r.Height);
    }
}

/// <summary>
/// Dikey yığın; son çocuk kalan yüksekliği doldurur (log paneli, sohbet sayfası).
/// <see cref="FillParent"/> açıksa tercih yüksekliği üst kabın yüksekliğidir (kaydırma yerine sığdırma).
/// </summary>
internal sealed class NFillLast : NPanel
{
    public int Spacing { get; set; } = Theme.Px(8);
    public bool FillParent { get; set; }
    public int MinFillHeight { get; set; } = Theme.Px(160);

    protected override void Arrange()
    {
        var r = Inner;
        var kids = LaidOutChildren().ToList();
        int y = r.Top;
        for (int i = 0; i < kids.Count; i++)
        {
            var c = kids[i];
            int h = i == kids.Count - 1 ? Math.Max(Theme.Px(40), r.Bottom - y) : Lay.Pref(c, r.Width).Height;
            Place(c, new Rectangle(r.Left, y, r.Width, h), Width);
            y += h + Spacing;
        }
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        int width = proposedSize.Width > 0 ? proposedSize.Width : Width;
        int fixedH = 0;
        var kids = LaidOutChildren().ToList();
        for (int i = 0; i < kids.Count - 1; i++)
            fixedH += Lay.Pref(kids[i], width - Padding.Horizontal).Height + Spacing;
        int min = fixedH + MinFillHeight + Padding.Vertical;
        int h = FillParent && Parent != null ? Math.Max(min, Parent.Height) : Math.Max(min, Height);
        return new Size(width, h);
    }
}

/// <summary>Tek çocuğu (sayfa) dikeyde kaydıran, Windows kaydırma çubuğu yerine özel çizilmiş ince çubuk kullanan kap.</summary>
internal sealed class NScrollHost : NPanel, IWheelTarget
{
    private Control? _content;
    private int _offset;
    private int _contentHeight;
    private bool _dragging;
    private int _dragStartY;
    private int _dragStartOffset;
    private bool _hoverBar;

    public NScrollHost()
    {
        AutoHeight = false;
    }

    private int BarWidth => Theme.Px(10);

    public Control? Content
    {
        get => _content;
        set
        {
            if (_content != null) Controls.Remove(_content);
            _content = value;
            _offset = 0;
            if (value != null) Controls.Add(value);
            PerformLayout();
        }
    }

    private int MaxOffset => Math.Max(0, _contentHeight - Height);

    protected override void Arrange()
    {
        if (_content == null) return;
        int w = Math.Max(1, Width - BarWidth - Theme.Px(4));
        _contentHeight = Lay.Pref(_content, w).Height;
        _offset = Math.Clamp(_offset, 0, MaxOffset);
        var r = Theme.Mirror(new Rectangle(0, -_offset, w, _contentHeight), Width);
        if (_content.Bounds != r) _content.SetBounds(r.X, r.Y, r.Width, r.Height);
        Invalidate();
    }

    public void ScrollToTop()
    {
        _offset = 0;
        PerformLayout();
    }

    public bool OnWheel(int delta)
    {
        if (MaxOffset == 0) return false;
        int next = Math.Clamp(_offset - delta * Theme.Px(64) / 120, 0, MaxOffset);
        if (next == _offset) return false;
        _offset = next;
        PerformLayout();
        return true;
    }

    private Rectangle TrackRect => Theme.Mirror(new Rectangle(Width - BarWidth, Theme.Px(2), BarWidth - Theme.Px(2), Height - Theme.Px(4)), Width);

    private Rectangle ThumbRect
    {
        get
        {
            var t = TrackRect;
            if (_contentHeight <= 0 || MaxOffset == 0) return Rectangle.Empty;
            int h = Math.Max(Theme.Px(32), t.Height * Height / _contentHeight);
            int y = t.Top + (int)((t.Height - h) * (_offset / (float)MaxOffset));
            return new Rectangle(t.X + Theme.Px(2), y, t.Width - Theme.Px(3), h);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (MaxOffset == 0) return;
        var thumb = ThumbRect;
        Theme.FillRound(e.Graphics, thumb, thumb.Width / 2, _dragging || _hoverBar ? Theme.Outline : Theme.SurfaceHighest);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (MaxOffset == 0 || e.Button != MouseButtons.Left) return;
        var thumb = ThumbRect;
        if (thumb.Contains(e.Location))
        {
            _dragging = true;
            _dragStartY = e.Y;
            _dragStartOffset = _offset;
            Capture = true;
        }
        else if (TrackRect.Contains(e.Location))
        {
            _offset = Math.Clamp(_offset + (e.Y < thumb.Top ? -Height : Height) * 9 / 10, 0, MaxOffset);
            PerformLayout();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool hover = TrackRect.Contains(e.Location);
        if (hover != _hoverBar)
        {
            _hoverBar = hover;
            Invalidate();
        }
        if (!_dragging) return;
        var t = TrackRect;
        int thumbH = ThumbRect.Height;
        float ratio = (float)MaxOffset / Math.Max(1, t.Height - thumbH);
        _offset = Math.Clamp(_dragStartOffset + (int)((e.Y - _dragStartY) * ratio), 0, MaxOffset);
        PerformLayout();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _dragging = false;
        Capture = false;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hoverBar = false;
        Invalidate();
    }
}

/// <summary>Yuvarlak köşeli kart: isteğe bağlı başlık + sağda başlık kontrolleri + gövde (NStack).</summary>
internal class NCard : NPanel
{
    private readonly NFlow _header = new() { SpacingX = Theme.Px(12) };
    private string? _title;
    private string? _subtitle;

    public NCard(string? title = null, string? subtitle = null)
    {
        _title = title;
        _subtitle = subtitle;
        BackColor = Theme.Surface;
        Padding = new Padding(Theme.Px(Theme.Gap));
        Body = new NStack { Spacing = Theme.Px(12) };
        Controls.Add(_header);
        Controls.Add(Body);
        // Başlıktaki bir hap/anahtarın metni değişince kart başlık alanını yeniden hesaplar.
        _header.Layout += (_, _) => PerformLayout();
    }

    public NStack Body { get; }

    /// <summary>Başlığın sağındaki kontroller (anahtarlar, açılır liste vb.).</summary>
    public NFlow Header => _header;

    public Color Border { get; set; } = Theme.OutlineVariant;
    public int Radius { get; set; } = Theme.Px(Theme.RadiusCard);

    public string? Title
    {
        get => _title;
        set { _title = value; Invalidate(); PerformLayout(); }
    }

    public string? Subtitle
    {
        get => _subtitle;
        set { _subtitle = value; Invalidate(); PerformLayout(); }
    }

    public NCard Add(params Control[] controls)
    {
        Body.Controls.AddRange(controls);
        return this;
    }

    private bool HasHeader => !string.IsNullOrEmpty(_title) || _header.Controls.Count > 0;

    private int TitleBlockHeight
    {
        get
        {
            if (!HasHeader) return 0;
            int h = string.IsNullOrEmpty(_title) ? 0 : Theme.Measure(_title!, Theme.CardTitle).Height;
            if (!string.IsNullOrEmpty(_subtitle)) h += Theme.Measure(_subtitle!, Theme.Small).Height + Theme.Px(2);
            return h;
        }
    }

    private int HeaderHeight(int innerWidth)
    {
        if (!HasHeader) return 0;
        int titleW = string.IsNullOrEmpty(_title) ? 0 : Theme.Measure(_title!, Theme.CardTitle).Width + Theme.Px(24);
        int hh = _header.Controls.Count > 0 ? Lay.Pref(_header, Math.Max(Theme.Px(80), innerWidth - titleW)).Height : 0;
        return Math.Max(TitleBlockHeight, hh) + Theme.Px(10);
    }

    protected override void Arrange()
    {
        var r = Inner;
        int headerH = HeaderHeight(r.Width);
        int titleW = string.IsNullOrEmpty(_title) ? 0 : Theme.Measure(_title!, Theme.CardTitle).Width + Theme.Px(24);
        if (_header.Controls.Count > 0)
        {
            int hw = Math.Max(Theme.Px(80), r.Width - titleW);
            var hp = Lay.Pref(_header, hw);
            int used = HeaderContentWidth(hw);
            Place(_header, new Rectangle(r.Right - used, r.Top + (headerH - Theme.Px(10) - hp.Height) / 2, used, hp.Height), Width);
        }
        else
        {
            Place(_header, new Rectangle(r.Right, r.Top, 0, 0), Width);
        }
        int bodyTop = r.Top + (headerH > 0 ? headerH + Theme.Px(12) : 0);
        Place(Body, new Rectangle(r.Left, bodyTop, r.Width, Lay.Pref(Body, r.Width).Height), Width);
    }

    /// <summary>Başlık kontrolleri tek satıra sığıyorsa sağa yaslı, sığmıyorsa tüm alanı kullanır.</summary>
    private int HeaderContentWidth(int maxWidth)
    {
        int sum = 0, n = 0;
        foreach (Control c in _header.Controls)
        {
            if (Lay.IsHidden(c)) continue;
            sum += c.GetPreferredSize(Size.Empty).Width;
            n++;
        }
        sum += Math.Max(0, n - 1) * _header.SpacingX;
        return Math.Min(maxWidth, sum + 1);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        int width = proposedSize.Width > 0 ? proposedSize.Width : Width;
        int inner = Math.Max(1, width - Padding.Horizontal);
        int headerH = HeaderHeight(inner);
        int h = Padding.Vertical + (headerH > 0 ? headerH + Theme.Px(12) : 0) + Lay.Pref(Body, inner).Height;
        return new Size(width, h);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var b = new SolidBrush(Parent?.BackColor ?? Theme.Background))
            g.FillRectangle(b, ClientRectangle);
        Theme.FillRound(g, new Rectangle(0, 0, Width, Height), Radius, BackColor, Border);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (!HasHeader) return;
        var g = e.Graphics;
        var r = Inner;
        int y = r.Top;
        int headerH = HeaderHeight(r.Width);
        int titleH = TitleBlockHeight;
        int ty = r.Top + Math.Max(0, (headerH - Theme.Px(10) - titleH) / 2);
        if (!string.IsNullOrEmpty(_title))
        {
            var th = Theme.Measure(_title!, Theme.CardTitle).Height;
            Theme.TextLeft(g, _title!, Theme.CardTitle, Theme.Mirror(new Rectangle(r.Left, ty, r.Width, th), Width), Theme.OnSurface);
            ty += th + Theme.Px(2);
        }
        if (!string.IsNullOrEmpty(_subtitle))
        {
            var sh = Theme.Measure(_subtitle!, Theme.Small).Height;
            Theme.TextLeft(g, _subtitle!, Theme.Small, Theme.Mirror(new Rectangle(r.Left, ty, r.Width, sh), Width), Theme.OnSurfaceVariant);
        }
        int lineY = y + headerH;
        using var pen = new Pen(Theme.OutlineVariant);
        g.DrawLine(pen, r.Left, lineY, r.Right, lineY);
    }
}

/// <summary>Başlıksız iç kutu (ör. Berserk kural kutuları, durum paneli).</summary>
internal sealed class NBox : NCard
{
    public NBox(Color? fill = null, int padding = 10) : base()
    {
        BackColor = fill ?? Theme.SurfaceLow;
        Padding = new Padding(Theme.Px(padding));
        Radius = Theme.Px(Theme.Radius);
        Body.Spacing = Theme.Px(8);
    }
}

/// <summary>Arka planı kapsayıcıdan alan, kendini çizen etiket. Wrap açıkken genişliğe göre satır kaydırır.</summary>
internal sealed class NLabel : Control
{
    private bool _wrap;
    private Size _lastPref;

    public NLabel(string text = "", Font? font = null, Color? color = null)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
        Text = text;
        Font = font ?? Theme.Label;
        ForeColor = color ?? Theme.OnSurface;
    }

    public bool Wrap
    {
        get => _wrap;
        set { _wrap = value; Invalidate(); }
    }

    /// <summary>Sabit genişlik (form etiketlerini hizalamak için). 0 = metne göre.</summary>
    public int FixedWidth { get; set; }

    public bool Center { get; set; }

    private TextFormatFlags Flags =>
        TextFormatFlags.NoPrefix | (Wrap ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis) |
        (Center ? TextFormatFlags.HorizontalCenter : (Theme.Rtl ? TextFormatFlags.Right : TextFormatFlags.Left)) |
        (Wrap ? 0 : TextFormatFlags.VerticalCenter);

    public override Size GetPreferredSize(Size proposedSize)
    {
        string t = string.IsNullOrEmpty(Text) ? " " : Text;
        if (Wrap && proposedSize.Width > 0)
        {
            var s = TextRenderer.MeasureText(t, Font, new Size(proposedSize.Width, int.MaxValue), Flags);
            return new Size(proposedSize.Width, s.Height + Theme.Px(2));
        }
        var single = TextRenderer.MeasureText(t, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        int w = FixedWidth > 0 ? FixedWidth : single.Width + Theme.Px(2);
        return new Size(w, single.Height + Theme.Px(2));
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
        var pref = GetPreferredSize(new Size(Wrap ? Width : 0, 0));
        if (pref != _lastPref)
        {
            _lastPref = pref;
            Parent?.PerformLayout();
        }
    }

    protected override void OnForeColorChanged(EventArgs e)
    {
        base.OnForeColorChanged(e);
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var b = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(b, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var flags = Flags;
        if (Theme.Rtl) flags |= TextFormatFlags.RightToLeft;
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Enabled ? ForeColor : Theme.Disabled, flags);
    }
}
