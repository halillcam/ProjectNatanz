using System.Runtime.InteropServices;
using System.Text;

namespace ProjectNatanz.Core.Platform;

/// <summary>
/// Windows DPAPI (CurrentUser): yalnızca aynı Windows kullanıcısı çözebilir.
/// Ayar dosyasına şifre ve PIN yalnızca bu biçimde yazılır.
/// </summary>
public static class SecretProtector
{
    private const int UiForbidden = 0x1;

    public static string Protect(string plain)
    {
        if (string.IsNullOrEmpty(plain)) return "";
        return Convert.ToBase64String(Run(Encoding.UTF8.GetBytes(plain), protect: true));
    }

    /// <summary>Çözülemezse (başka kullanıcı / bilgisayar, bozuk veri) boş döner.</summary>
    public static string Unprotect(string protectedText)
    {
        if (string.IsNullOrEmpty(protectedText)) return "";
        try
        {
            return Encoding.UTF8.GetString(Run(Convert.FromBase64String(protectedText), protect: false));
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException)
        {
            return "";
        }
    }

    private static byte[] Run(byte[] input, bool protect)
    {
        var handle = GCHandle.Alloc(input, GCHandleType.Pinned);
        var output = default(Blob);
        try
        {
            var data = new Blob { Size = input.Length, Data = handle.AddrOfPinnedObject() };
            bool ok = protect
                ? CryptProtectData(ref data, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, UiForbidden, ref output)
                : CryptUnprotectData(ref data, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, UiForbidden, ref output);
            if (!ok)
                throw new InvalidOperationException($"DPAPI hatası {Marshal.GetLastWin32Error()}");
            var result = new byte[output.Size];
            Marshal.Copy(output.Data, result, 0, output.Size);
            return result;
        }
        finally
        {
            handle.Free();
            if (output.Data != IntPtr.Zero) LocalFree(output.Data);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob
    {
        public int Size;
        public IntPtr Data;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(ref Blob dataIn, string? description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, ref Blob dataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(ref Blob dataIn, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, ref Blob dataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr handle);
}
