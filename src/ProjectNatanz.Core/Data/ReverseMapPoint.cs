using ProjectNatanz.Core.State;

namespace ProjectNatanz.Core.Data;

/// <summary>Reverse Return Scroll'un "harita noktası" listesindeki bir satır (refoptionalteleport.txt).</summary>
public sealed record ReverseMapPoint(uint Id, Position Position);
