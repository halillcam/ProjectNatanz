using System.Text;

namespace ProjectNatanz.Core.Data;

/// <summary>Client'ın bağlandığı gateway bölümü (division) ve adresleri.</summary>
public sealed record GatewayDivision(string Name, IReadOnlyList<string> Hosts);

/// <summary>
/// sro_client'ın Media.pk2 kökündeki <c>DIVISIONINFO.TXT</c> (gateway adresleri) ve
/// <c>GATEPORT.TXT</c> (gateway portu) dosyalarından okunan bağlantı bilgisi.
/// </summary>
public sealed record ClientGatewayInfo(byte Locale, IReadOnlyList<GatewayDivision> Divisions, int Port)
{
    /// <summary>İlk bölümün ilk gateway adresi (alan adı veya IP).</summary>
    public string? PrimaryHost => Divisions.SelectMany(d => d.Hosts).FirstOrDefault();

    /// <summary>sro_client.exe yolundan yanındaki Media.pk2'yi bulup okur (salt okunur).</summary>
    public static ClientGatewayInfo ReadFromClient(string clientExePath)
    {
        string mediaPath = Path.Combine(Path.GetDirectoryName(clientExePath) ?? "", "Media.pk2");
        using var pk2 = new Pk2Archive(mediaPath);
        var root = pk2.ReadRoot();

        if (!root.TryGetValue("DIVISIONINFO.TXT", out var divEntry) || !divEntry.IsFile)
            throw new InvalidDataException("Media.pk2 içinde DIVISIONINFO.TXT bulunamadı.");
        var (locale, divisions) = ParseDivisionInfo(pk2.ReadFile(divEntry));

        int port = 0;
        if (root.TryGetValue("GATEPORT.TXT", out var portEntry) && portEntry.IsFile)
            port = ParseGatePort(pk2.ReadFile(portEntry));

        return new ClientGatewayInfo(locale, divisions, port);
    }

    /// <summary>
    /// Biçim: locale(1), bölüm sayısı(1); her bölüm: ad uzunluğu(4) + ad + 0, adres sayısı(1);
    /// her adres: uzunluk(4) + adres + 0.
    /// </summary>
    public static (byte Locale, List<GatewayDivision> Divisions) ParseDivisionInfo(byte[] data)
    {
        int pos = 0;
        byte locale = ReadByte(data, ref pos);
        int divisionCount = ReadByte(data, ref pos);
        var divisions = new List<GatewayDivision>(divisionCount);
        for (int d = 0; d < divisionCount; d++)
        {
            string name = ReadString(data, ref pos);
            int hostCount = ReadByte(data, ref pos);
            var hosts = new List<string>(hostCount);
            for (int h = 0; h < hostCount; h++)
            {
                string host = ReadString(data, ref pos).Trim();
                if (host.Length > 0) hosts.Add(host);
            }
            divisions.Add(new GatewayDivision(name, hosts));
        }
        return (locale, divisions);
    }

    /// <summary>GATEPORT.TXT: sıfırla biten ASCII port numarası (ör. "15779").</summary>
    public static int ParseGatePort(byte[] data)
    {
        int end = Array.IndexOf(data, (byte)0);
        string text = Encoding.ASCII.GetString(data, 0, end < 0 ? data.Length : end).Trim();
        return int.TryParse(text, out int port) && port is > 0 and <= 65535 ? port : 0;
    }

    private static byte ReadByte(byte[] data, ref int pos)
    {
        if (pos >= data.Length) throw new InvalidDataException("DIVISIONINFO.TXT beklenenden kısa.");
        return data[pos++];
    }

    private static string ReadString(byte[] data, ref int pos)
    {
        if (pos + 4 > data.Length) throw new InvalidDataException("DIVISIONINFO.TXT beklenenden kısa.");
        int length = BitConverter.ToInt32(data, pos);
        pos += 4;
        if (length < 0 || pos + length > data.Length) throw new InvalidDataException("DIVISIONINFO.TXT bozuk.");
        string value = Encoding.ASCII.GetString(data, pos, length);
        pos += length;
        if (pos < data.Length && data[pos] == 0) pos++; // sondaki 0
        return value;
    }
}
