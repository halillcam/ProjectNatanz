using System.Diagnostics;
using System.Reflection;

namespace ProjectNatanz.App.Ui;

/// <summary>
/// Hakkında bölümündeki sosyal bağlantı kartı: marka simgesi + başlık + adres.
/// Tıklayınca varsayılan tarayıcıda açılır (<see cref="Url"/>) veya adres yoksa <see cref="CopyText"/> panoya kopyalanır.
/// </summary>
internal sealed class NSocialLink : NControl
{
    private static readonly Dictionary<string, Bitmap?> IconCache = new();
    private readonly string _title;
    private readonly string _subtitle;
    private readonly Bitmap? _icon;
    private readonly System.Windows.Forms.Timer _flash = new() { Interval = 1400 };
    private bool _copied;

    /// <param name="iconName">Gömülü <c>Assets/&lt;ad&gt;.png</c> adı (github, youtube, discord).</param>
    public NSocialLink(string iconName, string title, string subtitle)
    {
        _icon = LoadIcon(iconName);
        _title = title;
        _subtitle = subtitle;
        Font = Theme.LabelStrong;
        Size = GetPreferredSize(Size.Empty);
        _flash.Tick += (_, _) => { _flash.Stop(); _copied = false; Invalidate(); };
    }

    /// <summary>Tıklayınca tarayıcıda açılacak adres (https).</summary>
    public string? Url { get; init; }

    /// <summary>Url yoksa tıklayınca panoya kopyalanacak metin (ör. Discord kullanıcı adı).</summary>
    public string? CopyText { get; init; }

    /// <summary>Kopyalama sonrası kartta kısa süre görünen metin.</summary>
    public string CopiedText { get; init; } = "Copied";

    /// <summary>Adres açılamazsa/kopyalanamazsa hata metni için bildirim.</summary>
    public event Action<string>? Failed;

    public override Size GetPreferredSize(Size proposedSize)
    {
        int titleW = Theme.Measure(_title, Theme.LabelStrong).Width;
        int subW = Theme.Measure(_subtitle, Theme.Small).Width;
        return new Size(Theme.Px(56) + Math.Max(titleW, subW) + Theme.Px(18), Theme.Px(48));
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        try
        {
            if (!string.IsNullOrEmpty(Url))
            {
                Process.Start(new ProcessStartInfo(Url) { UseShellExecute = true });
            }
            else if (!string.IsNullOrEmpty(CopyText))
            {
                Clipboard.SetText(CopyText);
                _copied = true;
                _flash.Stop();
                _flash.Start();
                Invalidate();
            }
        }
        catch (Exception ex)
        {
            Failed?.Invoke(ex.Message);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = new Rectangle(0, 0, Width, Height);
        var bg = Pressed ? Theme.SurfaceHighest : Hovered ? Theme.Mix(Theme.SurfaceHigh, Theme.SurfaceHighest, .5f) : Theme.SurfaceHigh;
        Theme.FillRound(g, r, Theme.Px(Theme.Radius), bg, _copied ? Theme.Success : Hovered ? Theme.Primary : Theme.OutlineVariant);

        int icon = Theme.Px(26);
        var iconRect = Theme.Mirror(new Rectangle(Theme.Px(14), (Height - icon) / 2, icon, icon), Width);
        if (_icon != null)
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.DrawImage(_icon, iconRect);
        }

        int textX = Theme.Px(14) + icon + Theme.Px(12);
        var titleRect = Theme.Mirror(new Rectangle(textX, Theme.Px(7), Width - textX - Theme.Px(8), Theme.Px(18)), Width);
        var subRect = Theme.Mirror(new Rectangle(textX, Theme.Px(24), Width - textX - Theme.Px(8), Theme.Px(16)), Width);
        Theme.TextLeft(g, _title, Theme.LabelStrong, titleRect, Theme.OnSurface);
        Theme.TextLeft(g, _copied ? CopiedText : _subtitle, Theme.Small, subRect, _copied ? Theme.Success : Theme.OnSurfaceVariant);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _flash.Dispose();
        base.Dispose(disposing);
    }

    private static Bitmap? LoadIcon(string name)
    {
        if (IconCache.TryGetValue(name, out var cached)) return cached;
        Bitmap? bmp = null;
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            string? res = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith($"{name}.png", StringComparison.OrdinalIgnoreCase));
            if (res != null)
            {
                using var s = asm.GetManifestResourceStream(res);
                if (s != null) bmp = new Bitmap(s);
            }
        }
        catch
        {
            bmp = null;
        }
        IconCache[name] = bmp;
        return bmp;
    }
}
