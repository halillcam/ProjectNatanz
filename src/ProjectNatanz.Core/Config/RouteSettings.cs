using System.Text.Json.Serialization;
using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Config;

/// <summary>Yol üzerindeki bir nokta: yürüme noktası veya teleport (NPC / kapı) kullanımı.</summary>
public sealed class RoutePoint
{
    public byte XSector { get; set; }
    public byte YSector { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    /// <summary>0 değilse bu noktada, bu RefObjId'li NPC / kapı ile ışınlanılır.</summary>
    public uint TeleportRefObjId { get; set; }
    /// <summary>Client'ın teleport paketinde (0x705A) NPC kimliğinden sonra gönderdiği baytlar.</summary>
    public byte[] TeleportData { get; set; } = Array.Empty<byte>();

    [JsonIgnore]
    public Position Position => new(XSector, YSector, X, Y, Z);
    [JsonIgnore]
    public bool IsTeleport => TeleportRefObjId != 0;

    public static RoutePoint At(Position p) => new() { XSector = p.XSector, YSector = p.YSector, X = p.X, Y = p.Y, Z = p.Z };
}

/// <summary>Kayıtlı yol ve kasılma alanına dönüş ayarları.</summary>
public sealed class RouteSettings
{
    public bool ReturnEnabled { get; set; }
    /// <summary>Ölünce "belirlenen noktada diril" (şehir) seçeneğini bot onaylasın.</summary>
    public bool ResurrectInTown { get; set; } = true;
    /// <summary>Yol şehirden başlıyor (Return Scroll ile ulaşılabilir).</summary>
    public bool StartsInTown { get; set; } = true;
    /// <summary>Kayıtta Reverse Return Scroll ile seçilen harita noktası (0 = kullanılmadı).</summary>
    public uint ReverseMapId { get; set; }
    public List<RoutePoint> Points { get; set; } = new();
}
