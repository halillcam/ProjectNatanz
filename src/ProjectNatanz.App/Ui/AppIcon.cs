using System.Drawing.Drawing2D;
using System.Reflection;

namespace ProjectNatanz.App.Ui;

/// <summary>
/// Gömülü <c>app.ico</c> (16–256 px PNG kareleri) üzerinden uygulama logosu: form / tepsi ikonu ve
/// arayüz içinde çizilen marka işareti. İstenen boyuta en uygun kare seçilip yüksek kaliteyle ölçeklenir.
/// </summary>
internal static class AppIcon
{
    private static readonly byte[]? IcoBytes = LoadIcoBytes();
    private static readonly List<(int Size, byte[] Png)> Frames = ReadPngFrames(IcoBytes);
    private static readonly Dictionary<int, Bitmap> FrameCache = new();

    /// <summary>Form başlık çubuğu / görev çubuğu için tüm boyutları içeren ikon. Bulunamazsa null.</summary>
    public static Icon? CreateWindowIcon()
    {
        if (IcoBytes != null)
        {
            try { return new Icon(new MemoryStream(IcoBytes)); }
            catch { }
        }
        try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch { return null; }
    }

    /// <summary>Belirli boyutta ikon (ör. sistem tepsisi için <see cref="SystemInformation.SmallIconSize"/>).</summary>
    public static Icon? CreateIcon(Size size)
    {
        if (IcoBytes == null) return null;
        try { return new Icon(new MemoryStream(IcoBytes), size); }
        catch { return null; }
    }

    /// <summary>Logoyu <paramref name="r"/> içine çizer: r boyutuna eşit/büyük en küçük kare seçilir.</summary>
    public static void Paint(Graphics g, Rectangle r)
    {
        var bmp = FrameFor(Math.Max(r.Width, r.Height));
        if (bmp == null) return;

        var oldInterp = g.InterpolationMode;
        var oldPixel = g.PixelOffsetMode;
        var oldComp = g.CompositingQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        if (bmp.Width == r.Width && bmp.Height == r.Height)
            g.DrawImageUnscaled(bmp, r.Location);
        else
            g.DrawImage(bmp, r);
        g.InterpolationMode = oldInterp;
        g.PixelOffsetMode = oldPixel;
        g.CompositingQuality = oldComp;
    }

    private static Bitmap? FrameFor(int px)
    {
        if (Frames.Count == 0) return null;
        var frame = Frames.Where(f => f.Size >= px).OrderBy(f => f.Size).FirstOrDefault();
        if (frame.Png == null) frame = Frames.OrderByDescending(f => f.Size).First();

        lock (FrameCache)
        {
            if (!FrameCache.TryGetValue(frame.Size, out var bmp))
            {
                using var ms = new MemoryStream(frame.Png);
                using var img = Image.FromStream(ms);
                bmp = new Bitmap(img);
                FrameCache[frame.Size] = bmp;
            }
            return bmp;
        }
    }

    private static byte[]? LoadIcoBytes()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            string? resName = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith("app.ico", StringComparison.OrdinalIgnoreCase));
            if (resName == null) return null;
            using var stream = asm.GetManifestResourceStream(resName);
            if (stream == null) return null;
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return ms.ToArray();
        }
        catch
        {
            return null;
        }
    }

    /// <summary>ICO dizinini okur; yalnızca PNG kodlu kareleri döndürür (app.ico'nun tüm kareleri PNG'dir).</summary>
    private static List<(int Size, byte[] Png)> ReadPngFrames(byte[]? ico)
    {
        var frames = new List<(int, byte[])>();
        if (ico == null || ico.Length < 6) return frames;
        int count = BitConverter.ToUInt16(ico, 4);
        for (int i = 0; i < count; i++)
        {
            int entry = 6 + i * 16;
            if (entry + 16 > ico.Length) break;
            int size = ico[entry] == 0 ? 256 : ico[entry];
            int length = BitConverter.ToInt32(ico, entry + 8);
            int offset = BitConverter.ToInt32(ico, entry + 12);
            if (offset < 0 || length <= 8 || offset + length > ico.Length) continue;
            bool isPng = ico[offset] == 0x89 && ico[offset + 1] == (byte)'P' && ico[offset + 2] == (byte)'N' && ico[offset + 3] == (byte)'G';
            if (isPng)
                frames.Add((size, ico.AsSpan(offset, length).ToArray()));
        }
        return frames;
    }
}
