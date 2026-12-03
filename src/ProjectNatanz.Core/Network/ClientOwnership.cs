namespace ProjectNatanz.Core.Network;

/// <summary>
/// hosts yönlendirmesi makine genelinde olduğu için başka bir bot / düz oyun client'ı da proxy'mize bağlanır.
/// Bot (GameState, paket işleyici) yalnızca botun başlattığı client'a bağlanır; diğerleri işlenmeden aktarılır.
/// </summary>
public static class ClientOwnership
{
    /// <summary>
    /// Bağlantı botun kendi client'ına mı ait?
    /// Sahip PID bilinmiyorsa (client bot tarafından açılmadı) veya bağlantının PID'i bulunamazsa eski davranış: bot bağlanır.
    /// netsh portproxy kullanılıyorsa gateway bağlantısı svchost'tan gelir; bu da botun kendi bağlantısı sayılır.
    /// </summary>
    public static bool IsOwnClient(int ownerPid, int peerPid, string? peerProcessName)
    {
        if (ownerPid <= 0 || peerPid <= 0) return true;
        if (peerPid == ownerPid) return true;
        if (peerPid == 4) return true; // System
        return string.Equals(peerProcessName, "svchost", StringComparison.OrdinalIgnoreCase);
    }
}
