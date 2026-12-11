namespace ProjectNatanz.Core.Config;

public sealed class LoginSettings
{
    /// <summary>sro_client.exe dosyasının tam yolu.</summary>
    public string ClientPath { get; set; } = "";
    /// <summary>sro_client.exe argümanları. vSRO 1.188 için "0 /22 0 0" (22 = locale).</summary>
    public string ClientArguments { get; set; } = "0 /22 0 0";
    /// <summary>Gerçek gateway sunucusunun adresi (IP veya host).</summary>
    public string GatewayHost { get; set; } = "";
    /// <summary>Gerçek gateway portu.</summary>
    public int GatewayPort { get; set; } = 7001;
    /// <summary>Paketleri logs klasörüne kaydet (varsayılan kapalı — disk logu yazılmaz).</summary>
    public bool LogPackets { get; set; } = false;
    /// <summary>Bot'un client için dinleyeceği yerel gateway portu.</summary>
    public int LocalGatewayPort { get; set; } = 7001;
    /// <summary>Bot'un client için dinleyeceği yerel agent portu.</summary>
    public int LocalAgentPort { get; set; } = 16001;
    /// <summary>Windows netsh interface portproxy yönlendirmesi açılsın mı.</summary>
    public bool UsePortProxy { get; set; } = false;
    /// <summary>netsh portproxy dinleme IPv4 adresi (ör. 127.0.0.1 veya loopback alias IP).</summary>
    public string PortProxyListenAddress { get; set; } = "127.0.0.1";
    /// <summary>Client'ın bağlandığı sunucu alan adı (hosts yönlendirmesi için).</summary>
    public string GatewayDomain { get; set; } = "";
    /// <summary>Başlatırken Windows hosts dosyasına geçici 127.0.0.1 kaydı eklensin mi.</summary>
    public bool UseHostsRedirect { get; set; } = true;
    /// <summary>Client'ın bağlandığı hedef portları pktmon SYN + GetExtendedTcpTable ile logla.</summary>
    public bool MonitorClientPorts { get; set; }
    /// <summary>Oyundan "Çıkış" sonrası takılı kalan (beyaz ekran) sro_client.exe sürecini otomatik kapat.</summary>
    public bool AutoCloseClientOnExit { get; set; } = true;
    public AutoLoginSettings AutoLogin { get; set; } = new();
}
