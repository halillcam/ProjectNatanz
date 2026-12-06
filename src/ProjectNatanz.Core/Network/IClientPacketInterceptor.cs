namespace ProjectNatanz.Core.Network;

/// <summary>Tutulan bir client paketini sonradan sunucuya bırakan taraf (<see cref="ProxySession"/>).</summary>
public interface IHeldPacketSink
{
    /// <summary>Tutulan paketin yerine <paramref name="packet"/>'i iletir, ardından bekleyen client paketlerini sırayla gönderir.</summary>
    void ReleaseHeld(Packet packet);
}

/// <summary>
/// Client → sunucu paketlerini iletimden hemen önce görür. Dönen paket hemen iletilir; null dönerse paket
/// tutulur ve interceptor onu daha sonra <see cref="IHeldPacketSink.ReleaseHeld"/> ile bırakmak zorundadır.
/// Tutma sürerken gelen diğer client paketleri sıra bozulmasın diye bekletilir.
/// </summary>
public interface IClientPacketInterceptor
{
    Packet? Intercept(IHeldPacketSink sink, Packet packet);
}
