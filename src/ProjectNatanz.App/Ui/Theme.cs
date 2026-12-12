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
    // ---- Renkler: Apply() ile seçili temadan doldurulur (varsayılan: Natanz) ----
    public static Color Background, SurfaceLowest, SurfaceLow, Surface, SurfaceHigh, SurfaceHighest, Outline, OutlineVariant;
    public static Color OnSurface, OnSurfaceVariant, Disabled;
    public static Color Primary, OnPrimary, PrimaryContainer, OnPrimaryContainer, SecondaryContainer, OnSecondaryContainer;
    public static Color Success, OnSuccess, SuccessContainer, OnSuccessContainer;
    public static Color Warning, WarningContainer, OnWarningContainer;
    public static Color Error, OnError, ErrorContainer, OnErrorContainer;
    public static Color Info, InfoContainer, OnInfoContainer;
    public static Color Network, NetworkContainer, OnNetworkContainer;
    /// <summary>Ağ denetimi (ExternalConnectionAuditor) log satırları: v2.1'deki turuncu korunur.</summary>
    public static Color NetAudit = Color.FromArgb(0xFF, 0x8C, 0x1A);
    public static Color Hp, Mp, Berserk;
    public static Color ChatAll, ChatPm, ChatParty, ChatGlobal, ChatGuild, ChatUnion, ChatNotice, ChatGm, ChatAcademy;

    /// <summary>Seçili tema açık mı (başlık çubuğu ve durum renkleri buna göre).</summary>
    public static bool IsLight { get; private set; }
    public static string CurrentThemeId { get; private set; } = "natanz";

    /// <summary>Tema tanımı: arka plan, yüzey, çizgi, yazı, soluk yazı, vurgu, vurgu üstü yazı.</summary>
    public sealed record ThemeDef(string Id, int Bg, int Surface, int Line, int Text, int Muted, int Accent, int OnAccent, bool Light = false);

    public static readonly ThemeDef[] Themes =
    {
        new("natanz", 0x0F1117, 0x181C26, 0x272D3B, 0xE6EBF0, 0x9AA5B5, 0x4FDBC8, 0x003731),
        new("github", 0x0D1117, 0x161B22, 0x30363D, 0xE6EDF3, 0x8B949E, 0x2F81F7, 0xFFFFFF),
        new("dracula", 0x282A36, 0x343746, 0x44475A, 0xF8F8F2, 0xA9AEC9, 0xBD93F9, 0x21222C),
        new("nord", 0x2E3440, 0x3B4252, 0x4C566A, 0xECEFF4, 0xB4BDCC, 0x88C0D0, 0x1F2530),
        new("onedark", 0x282C34, 0x2F343F, 0x3E4451, 0xD7DAE0, 0x8E96A5, 0x61AFEF, 0x10151D),
        new("tokyo", 0x1A1B26, 0x24283B, 0x363B54, 0xC0CAF5, 0x8089B3, 0x7AA2F7, 0x15161E),
        new("catppuccin", 0x1E1E2E, 0x313244, 0x45475A, 0xCDD6F4, 0xA6ADC8, 0xF5C2E7, 0x1E1E2E),
        new("monokai", 0x272822, 0x32332C, 0x49483E, 0xF8F8F2, 0xA8A794, 0xA6E22E, 0x1E1F1A),
        new("gruvbox", 0x282828, 0x32302F, 0x504945, 0xEBDBB2, 0xA89984, 0xFABD2F, 0x282828),
        new("solarized", 0x002B36, 0x073642, 0x16505E, 0xEEE8D5, 0x93A1A1, 0x2AA198, 0x002B36),
        new("silkroad", 0x17100C, 0x241812, 0x4A3322, 0xF3E6CC, 0xB49E7A, 0xE0B04A, 0x241812),
        new("light", 0xF6F8FA, 0xFFFFFF, 0xD0D7DE, 0x1F2328, 0x59636E, 0x0D9488, 0xFFFFFF, true),
    };

    static Theme() => Apply("natanz");

    /// <summary>Komut satırı <c>--theme &lt;id&gt;</c>: kayıtlı temayı değiştirmeden denemek / ekran görüntüsü almak için.</summary>
    public static string? OverrideId()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "--theme");
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    /// <summary>Temayı seçer ve tüm renkleri yeniden hesaplar. Arayüz kurulmadan önce çağrılmalıdır.</summary>
    public static void Apply(string? id)
    {
        var t = Themes.FirstOrDefault(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) ?? Themes[0];
        CurrentThemeId = t.Id;
        IsLight = t.Light;
        var bg = Hex(t.Bg); var surface = Hex(t.Surface); var line = Hex(t.Line);
        var text = Hex(t.Text); var muted = Hex(t.Muted); var accent = Hex(t.Accent);
        var light = t.Light;

        Background = bg;
        Surface = surface;
        OutlineVariant = line;
        OnSurface = text;
        OnSurfaceVariant = muted;
        SurfaceLowest = light ? Mix(bg, line, .45f) : Mix(bg, Color.Black, .4f);
        SurfaceLow = Mix(bg, surface, .5f);
        SurfaceHigh = Mix(surface, line, light ? .4f : .5f);
        SurfaceHighest = light ? Mix(line, text, .08f) : Mix(line, text, .07f);
        Outline = Mix(line, muted, .55f);
        Disabled = Mix(light ? surface : bg, muted, .45f);

        Primary = accent;
        OnPrimary = Hex(t.OnAccent);
        PrimaryContainer = Mix(accent, Color.Black, .2f);
        OnPrimaryContainer = Hex(t.OnAccent);
        SecondaryContainer = Mix(bg, accent, .22f);
        OnSecondaryContainer = Mix(accent, text, .5f);

        // Durum renkleri her temada okunur kalır: koyu temalarda parlak, açık temada koyulaştırılmış.
        Color Status(int dark, int lightRgb) => Hex(light ? lightRgb : dark);
        Color Soft(Color c) => Mix(bg, c, light ? .14f : .13f);
        Color OnSoft(Color c) => light ? Mix(c, Color.Black, .4f) : Mix(c, Color.White, .5f);
        Color OnSolid(Color c) => light ? Color.White : Mix(c, Color.Black, .8f);

        Success = Status(0x22C55E, 0x15803D); OnSuccess = OnSolid(Success); SuccessContainer = Soft(Success); OnSuccessContainer = OnSoft(Success);
        Warning = Status(0xF59E0B, 0xB45309); WarningContainer = Soft(Warning); OnWarningContainer = OnSoft(Warning);
        Error = Status(0xEF4444, 0xDC2626); OnError = light ? Color.White : Hex(0x1C1C1C); ErrorContainer = Soft(Error); OnErrorContainer = OnSoft(Error);
        Info = Status(0x38BDF8, 0x0369A1); InfoContainer = Soft(Info); OnInfoContainer = OnSoft(Info);
        Network = Status(0xFB923C, 0xC2410C); NetworkContainer = Soft(Network); OnNetworkContainer = OnSoft(Network);

        Hp = Hex(0xE11D48);
        Mp = light ? Hex(0x2563EB) : Hex(0x3B82F6);
        Berserk = Warning;

        Color Chat(int rgb) => light ? Mix(Hex(rgb), Color.Black, .45f) : Hex(rgb);
        ChatAll = text;
        ChatPm = Chat(0xE879F9); ChatParty = Chat(0x60A5FA); ChatGlobal = Chat(0xFACC15); ChatGuild = Chat(0x4ADE80);
        ChatUnion = Chat(0xFB923C); ChatNotice = Chat(0x22D3EE); ChatGm = Chat(0xF87171); ChatAcademy = Chat(0x2DD4BF);
        NetAudit = light ? Color.FromArgb(0xC2, 0x41, 0x0C) : Color.FromArgb(0xFF, 0x8C, 0x1A);
    }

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
    public static readonly Font Icon = MakeIconFont(12f);
    public static readonly Font IconSmall = MakeIconFont(10.5f);
    public static readonly Font IconLarge = MakeIconFont(14f);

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

    /// <summary>Gömülü Tabler Icons yazı tipini bu süreç için yükler (GDI TextRenderer ile çalışsın diye AddFontMemResourceEx).</summary>
    private static Font MakeIconFont(float size)
    {
        if (!_iconFontLoaded)
        {
            _iconFontLoaded = true;
            try
            {
                var asm = typeof(Theme).Assembly;
                string? res = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("tabler-icons.ttf", StringComparison.OrdinalIgnoreCase));
                if (res != null)
                {
                    using var stream = asm.GetManifestResourceStream(res)!;
                    var data = new byte[stream.Length];
                    stream.ReadExactly(data);
                    uint count = 0;
                    _iconFontHandle = AddFontMemResourceEx(data, (uint)data.Length, IntPtr.Zero, ref count);
                    // GDI+ (new Font) aile adını kendi koleksiyonundan çözer; GDI (TextRenderer) yukarıdaki kayıttan bulur.
                    _iconData = Marshal.AllocHGlobal(data.Length);
                    Marshal.Copy(data, 0, _iconData, data.Length);
                    (_iconFonts ??= new PrivateFontCollection()).AddMemoryFont(_iconData, data.Length);
                }
            }
            catch { /* simge yazı tipi yüklenemezse sistem yazı tipine düşer */ }
        }
        if (_iconFontHandle != IntPtr.Zero && _iconFonts is { Families.Length: > 0 })
            return new Font(_iconFonts.Families[0], size, FontStyle.Regular, GraphicsUnit.Point);
        return MakeFont(size, FontStyle.Regular, "tabler-icons", "Segoe Fluent Icons", "Segoe MDL2 Assets", "Segoe UI Symbol");
    }

    private static bool _iconFontLoaded;
    private static IntPtr _iconFontHandle;
    private static IntPtr _iconData;
    private static PrivateFontCollection? _iconFonts;

    [DllImport("gdi32.dll")]
    private static extern IntPtr AddFontMemResourceEx(byte[] pbFont, uint cbFont, IntPtr pdv, ref uint pcFonts);

    /// <summary>Rengi koyu temada aydınlatır, açık temada koyulaştırır (vurgu / üzerine gelme).</summary>
    public static Color Emphasize(Color c, float t) => Mix(c, IsLight ? Color.Black : Color.White, t);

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
        int dark = IsLight ? 0 : 1;
        if (DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int)) != 0)
            DwmSetWindowAttribute(handle, 19, ref dark, sizeof(int));
        // Windows 11: başlık çubuğu rengini uygulama zeminine eşitle (0x00BBGGRR).
        int caption = (Background.B << 16) | (Background.G << 8) | Background.R;
        DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}

/// <summary>Tabler Icons (MIT) glif kodları; yazı tipi Assets/tabler-icons.ttf içinde gömülüdür.</summary>
internal static class Glyphs
{
    public const string Dashboard = "\uF02C"; // layout-dashboard
    public const string Connection = "\uF00A"; // plug-connected
    public const string Shield = "\uF358"; // shield-half
    public const string Attack = "\uF132"; // swords
    public const string Pickup = "\uEAFF"; // package
    public const string Party = "\uFA21"; // users-group
    public const string Target = "\uEC3E"; // crosshair
    public const string SmartTarget = "\uEBD3"; // focus-2
    public const string Pulse = "\uED23"; // activity
    public const string Memory = "\uEA88"; // database
    public const string Gpu = "\uEE77"; // device-desktop-analytics
    public const string Chat = "\uEB6C"; // messages
    public const string Alert = "\uEA35"; // bell
    public const string Extra = "\uEBCB"; // wand
    public const string Settings = "\uEB20"; // settings
    public const string ChevronLeft = "\uEA60"; // chevron-left
    public const string ChevronRight = "\uEA61"; // chevron-right
    public const string ChevronDown = "\uEA5F"; // chevron-down
    public const string ChevronUp = "\uEA62"; // chevron-up
    public const string ArrowUp = "\uEA25"; // arrow-up
    public const string ArrowDown = "\uEA16"; // arrow-down
    public const string Play = "\uED46"; // player-play
    public const string Stop = "\uED4A"; // player-stop
    public const string Save = "\uEB62"; // device-floppy
    public const string Home = "\uEAC1"; // home
    public const string Launch = "\uEC45"; // rocket
    public const string Close = "\uEB55"; // x
    public const string Hide = "\uECF0"; // eye-off
    public const string View = "\uEA9A"; // eye
    public const string Search = "\uEB1C"; // search
    public const string Clear = "\uEB8B"; // eraser
    public const string Delete = "\uEB41"; // trash
    public const string Add = "\uEB0B"; // plus
    public const string Remove = "\uEAF2"; // minus
    public const string Check = "\uEA5E"; // check
    public const string CheckCircle = "\uEA67"; // circle-check
    public const string Folder = "\uEAAD"; // folder
    public const string Location = "\uEAE8"; // map-pin
    public const string Wifi = "\uEB52"; // wifi
    public const string Robot = "\uF00B"; // robot
    public const string Timer = "\uFF9B"; // stopwatch
    public const string Person = "\uEB4D"; // user
    public const string Heart = "\uEABE"; // heart
    public const string Star = "\uEB2E"; // star
    public const string Coins = "\uF65D"; // coins
    public const string Bolt = "\uEA38"; // bolt
    public const string Desktop = "\uEA89"; // device-desktop
    public const string Clock = "\uEA70"; // clock
    public const string Refresh = "\uEB13"; // refresh
    public const string Reset = "\uEB16"; // rotate
    public const string Volume = "\uEB51"; // volume
    public const string PlaySound = "\uED46"; // player-play
    public const string Info = "\uEAC5"; // info-circle
    public const string Keyboard = "\uEBD6"; // keyboard
    public const string Language = "\uEBBE"; // language
    public const string Bag = "\uEF47"; // backpack
    public const string Paw = "\uEFF9"; // paw
    public const string Palette = "\uEB01"; // palette
}
