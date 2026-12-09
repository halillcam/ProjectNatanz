using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace ProjectNatanz.App.Ui;

/// <summary>
/// Project Natanz v2.2 tasarım belirteçleri (Stitch "Project Natanz UI Desing" paleti) ve ortak çizim yardımcıları.
/// Tüm kontroller buradaki renk/yazı tipi/boşluk değerlerini kullanır.
/// </summary>
internal static class Theme
{
    // ---- Yüzeyler ----
    public static readonly Color Background = Hex(0x0F1117);
    public static readonly Color SurfaceLowest = Hex(0x0A0C10);
    public static readonly Color SurfaceLow = Hex(0x141820);
    public static readonly Color Surface = Hex(0x181C26);
    public static readonly Color SurfaceHigh = Hex(0x212633);
    public static readonly Color SurfaceHighest = Hex(0x2B3140);
    public static readonly Color Outline = Hex(0x647082);
    public static readonly Color OutlineVariant = Hex(0x272D3B);

    // ---- Metin ----
    public static readonly Color OnSurface = Hex(0xE6EBF0);
    public static readonly Color OnSurfaceVariant = Hex(0x9AA5B5);
    public static readonly Color Disabled = Hex(0x4B5464);

    // ---- Vurgu ----
    public static readonly Color Primary = Hex(0x4FDBC8);
    public static readonly Color OnPrimary = Hex(0x003731);
    public static readonly Color PrimaryContainer = Hex(0x14B8A6);
    public static readonly Color OnPrimaryContainer = Hex(0x00201C);
    public static readonly Color SecondaryContainer = Hex(0x21514A);
    public static readonly Color OnSecondaryContainer = Hex(0xBBECE2);

    // ---- Durum ----
    public static readonly Color Success = Hex(0x22C55E);
    public static readonly Color OnSuccess = Hex(0x052E16);
    public static readonly Color SuccessContainer = Hex(0x122B1E);
    public static readonly Color OnSuccessContainer = Hex(0x86EFAC);
    public static readonly Color Warning = Hex(0xF59E0B);
    public static readonly Color WarningContainer = Hex(0x2B200E);
    public static readonly Color OnWarningContainer = Hex(0xFCD34D);
    public static readonly Color Error = Hex(0xEF4444);
    public static readonly Color OnError = Hex(0x1C1C1C);
    public static readonly Color ErrorContainer = Hex(0x2E1416);
    public static readonly Color OnErrorContainer = Hex(0xFCA5A5);
    public static readonly Color Info = Hex(0x38BDF8);
    public static readonly Color InfoContainer = Hex(0x112536);
    public static readonly Color OnInfoContainer = Hex(0x7DD3FC);
    public static readonly Color Network = Hex(0xFB923C);
    public static readonly Color NetworkContainer = Hex(0x2D1B10);
    public static readonly Color OnNetworkContainer = Hex(0xFDBA74);
    /// <summary>Ağ denetimi (ExternalConnectionAuditor) log satırları: v2.1'deki turuncu korunur.</summary>
    public static readonly Color NetAudit = Color.FromArgb(0xFF, 0x8C, 0x1A);

    // ---- Oyun ----
    public static readonly Color Hp = Hex(0xE11D48);
    public static readonly Color Mp = Hex(0x2563EB);
    public static readonly Color Berserk = Hex(0xF59E0B);

    // ---- Sohbet kanalları ----
    public static readonly Color ChatAll = Hex(0xCBD5E1);
    public static readonly Color ChatPm = Hex(0xE879F9);
    public static readonly Color ChatParty = Hex(0x60A5FA);
    public static readonly Color ChatGlobal = Hex(0xFACC15);
    public static readonly Color ChatGuild = Hex(0x4ADE80);
    public static readonly Color ChatUnion = Hex(0xFB923C);
    public static readonly Color ChatNotice = Hex(0x22D3EE);
    public static readonly Color ChatGm = Hex(0xF87171);
    public static readonly Color ChatAcademy = Hex(0x2DD4BF);

    // ---- Yazı tipleri (Instrument Sans / Alatsi / Source Code Pro yoksa Windows eşdeğerleri) ----
    public static readonly Font Body = MakeFont(9.5f, FontStyle.Regular, "Instrument Sans", "Segoe UI");
    public static readonly Font BodyBold = MakeFont(9.5f, FontStyle.Bold, "Instrument Sans", "Segoe UI");
    public static readonly Font Label = MakeFont(9f, FontStyle.Regular, "Instrument Sans", "Segoe UI");
    public static readonly Font LabelStrong = MakeFont(9f, FontStyle.Regular, "Instrument Sans SemiBold", "Segoe UI Semibold", "Segoe UI");
    public static readonly Font Small = MakeFont(8.25f, FontStyle.Regular, "Instrument Sans", "Segoe UI");
    public static readonly Font SmallStrong = MakeFont(8.25f, FontStyle.Regular, "Instrument Sans SemiBold", "Segoe UI Semibold", "Segoe UI");
    public static readonly Font CardTitle = MakeFont(11f, FontStyle.Regular, "Instrument Sans SemiBold", "Segoe UI Semibold", "Segoe UI");
    public static readonly Font PageTitle = MakeFont(16f, FontStyle.Regular, "Alatsi", "Segoe UI Semibold", "Segoe UI");
    public static readonly Font Brand = MakeFont(12f, FontStyle.Regular, "Alatsi", "Segoe UI Semibold", "Segoe UI");
    public static readonly Font TileValue = MakeFont(15f, FontStyle.Regular, "Source Code Pro", "Segoe UI Semibold", "Segoe UI");
    public static readonly Font Mono = MakeFont(9f, FontStyle.Regular, "Source Code Pro", "Cascadia Mono", "Consolas");
    public static readonly Font MonoBold = MakeFont(9f, FontStyle.Bold, "Source Code Pro", "Cascadia Mono", "Consolas");
    public static readonly Font MonoSmall = MakeFont(8.25f, FontStyle.Regular, "Source Code Pro", "Cascadia Mono", "Consolas");
    public static readonly Font Icon = MakeFont(11f, FontStyle.Regular, "Segoe Fluent Icons", "Segoe MDL2 Assets", "Segoe UI Symbol");
    public static readonly Font IconSmall = MakeFont(9f, FontStyle.Regular, "Segoe Fluent Icons", "Segoe MDL2 Assets", "Segoe UI Symbol");
    public static readonly Font IconLarge = MakeFont(13f, FontStyle.Regular, "Segoe Fluent Icons", "Segoe MDL2 Assets", "Segoe UI Symbol");

    // ---- Ölçüler ----
    public const int Radius = 8;
    public const int RadiusCard = 10;
    public const int Gap = 16;
    public const int GapSm = 8;
    public const int ControlHeight = 30;
    public const int PageMargin = 20;

    private static float _scale = 1f;

    /// <summary>Uygulama DPI'ına göre ölçek (form oluşturulurken bir kez ayarlanır).</summary>
    public static void InitScale(int dpi) => _scale = Math.Max(1f, dpi / 96f);

    /// <summary>96 DPI piksel değerini mevcut DPI'a ölçekler.</summary>
    public static int Px(int value) => (int)Math.Round(value * _scale);

    /// <summary>Arapça vb. sağdan sola düzen açık mı? (Yerelleştirme hazırlığı.)</summary>
    public static bool Rtl { get; set; }

    public static Color Hex(int rgb) => Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    public static Color Mix(Color a, Color b, float t) => Color.FromArgb(
        255,
        (int)(a.R + (b.R - a.R) * t),
        (int)(a.G + (b.G - a.G) * t),
        (int)(a.B + (b.B - a.B) * t));

    private static Font MakeFont(float size, FontStyle style, params string[] families)
    {
        using var installed = new InstalledFontCollection();
        foreach (string name in families)
        {
            if (installed.Families.Any(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                return new Font(name, size, style, GraphicsUnit.Point);
        }
        return new Font(FontFamily.GenericSansSerif, size, style, GraphicsUnit.Point);
    }

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 1)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Yumuşak kenarlı dolu + kenarlıklı yuvarlak dikdörtgen.</summary>
    public static void FillRound(Graphics g, Rectangle r, int radius, Color fill, Color? border = null, float borderWidth = 1f)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        var old = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rf = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);
        using (var path = RoundRect(rf, radius))
        {
            if (fill.A > 0)
            {
                using var b = new SolidBrush(fill);
                g.FillPath(b, path);
            }
            if (border is { A: > 0 } bc)
            {
                using var p = new Pen(bc, borderWidth);
                g.DrawPath(p, path);
            }
        }
        g.SmoothingMode = old;
    }

    public static void Text(Graphics g, string text, Font font, Rectangle r, Color color, TextFormatFlags flags)
    {
        if (Rtl) flags |= TextFormatFlags.RightToLeft;
        TextRenderer.DrawText(g, text, font, r, color, flags | TextFormatFlags.NoPrefix);
    }

    public static void TextLeft(Graphics g, string text, Font font, Rectangle r, Color color, bool ellipsis = true)
    {
        var flags = (Rtl ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
        if (ellipsis) flags |= TextFormatFlags.EndEllipsis;
        Text(g, text, font, r, color, flags);
    }

    public static void TextCenter(Graphics g, string text, Font font, Rectangle r, Color color) =>
        Text(g, text, font, r, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

    public static void Glyph(Graphics g, string glyph, Rectangle r, Color color, Font? font = null) =>
        TextRenderer.DrawText(g, glyph, font ?? Icon, r, color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

    public static Size Measure(string text, Font font) =>
        TextRenderer.MeasureText(string.IsNullOrEmpty(text) ? " " : text, font, new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

    /// <summary>Ayna düzen: RTL açıksa x konumunu kap genişliğine göre yansıtır.</summary>
    public static Rectangle Mirror(Rectangle r, int containerWidth) =>
        Rtl ? new Rectangle(containerWidth - r.Right, r.Y, r.Width, r.Height) : r;

    public static void ApplyDarkTitleBar(IntPtr handle)
    {
        if (handle == IntPtr.Zero) return;
        int dark = 1;
        if (DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int)) != 0)
            DwmSetWindowAttribute(handle, 19, ref dark, sizeof(int));
        // Windows 11: başlık çubuğu rengini uygulama zeminine eşitle (0x00BBGGRR).
        int caption = (Background.B << 16) | (Background.G << 8) | Background.R;
        DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}

/// <summary>Segoe Fluent Icons / MDL2 glif kodları.</summary>
internal static class Glyphs
{
    public const string Dashboard = "";
    public const string Connection = "";
    public const string Shield = "";
    public const string Attack = "";
    public const string Pickup = "";
    public const string Party = "";
    public const string Target = "";
    public const string SmartTarget = "";
    public const string Pulse = "";
    public const string Memory = "";
    public const string Gpu = "";
    public const string Chat = "";
    public const string Alert = "";
    public const string Extra = "";
    public const string Settings = "";
    public const string ChevronLeft = "";
    public const string ChevronRight = "";
    public const string ChevronDown = "";
    public const string ChevronUp = "";
    public const string ArrowUp = "";
    public const string ArrowDown = "";
    public const string Play = "";
    public const string Stop = "";
    public const string Save = "";
    public const string Home = "";
    public const string Launch = "";
    public const string Close = "";
    public const string Hide = "";
    public const string View = "";
    public const string Search = "";
    public const string Clear = "";
    public const string Delete = "";
    public const string Add = "";
    public const string Remove = "";
    public const string Check = "";
    public const string CheckCircle = "";
    public const string Folder = "";
    public const string Location = "";
    public const string Wifi = "";
    public const string Robot = "";
    public const string Timer = "";
    public const string Person = "";
    public const string Heart = "";
    public const string Star = "";
    public const string Coins = "";
    public const string Bolt = "";
    public const string Desktop = "";
    public const string Clock = "";
    public const string Refresh = "";
    public const string Reset = "";
    public const string Volume = "";
    public const string PlaySound = "";
    public const string Info = "";
    public const string Keyboard = "";
    public const string Language = "";
    public const string Bag = "";
}
