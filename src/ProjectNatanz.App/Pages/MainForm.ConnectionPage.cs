using ProjectNatanz.Core.Platform;
using System.Net;
using System.Net.Sockets;
using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.Data;

namespace ProjectNatanz.App;

/// <summary>1. Silkroad Bağlantısı sayfası.</summary>
public sealed partial class MainForm
{
    private readonly NTextBox _clientPath = new("", "C:\\...\\sro_client.exe", Glyphs.Folder);
    private readonly NTextBox _clientArgs = new();
    private readonly NTextBox _gatewayHost = new("", "0.0.0.0", mono: true);
    private readonly NTextBox _gatewayDomain = new("", "gateway.example.com");
    private readonly NTextBox _portProxyListen = new("", "127.0.0.1", mono: true);
    private readonly NButton _startButton = new(L.T("conn.login"), Glyphs.Launch, ButtonKind.Primary);
    private readonly NPill _status = new("-", Theme.OnSurfaceVariant, Glyphs.Wifi);
    private NStepper? _gatewayPortBox;

    private Control BuildConnectionPage()
    {
        var page = NewPage(L.T("conn.title"), L.T("conn.subtitle"));
        var l = _settings.Login;

        _clientPath.Text = l.ClientPath;
        _clientPath.TextChanged += (_, _) => { l.ClientPath = _clientPath.Text.Trim(); AutoSaveSettings(); };
        var browse = new NButton(L.T("conn.browse"), Glyphs.Folder);
        browse.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "Client (*.exe)|*.exe" };
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _clientPath.Text = dlg.FileName;
                l.ClientPath = dlg.FileName;
                AutoSaveSettings();
                AutoFillGatewayFromClient(dlg.FileName);
                Task.Run(() => EnsureItemDatabaseLoaded(dlg.FileName));
            }
        };

        _startButton.Click += (_, _) => StartBot();
        _clientArgs.Text = l.ClientArguments;
        _clientArgs.TextChanged += (_, _) => { l.ClientArguments = _clientArgs.Text.Trim(); AutoSaveSettings(); };
        _gatewayHost.Text = l.GatewayHost;
        _gatewayHost.TextChanged += (_, _) => { l.GatewayHost = _gatewayHost.Text.Trim(); AutoSaveSettings(); };
        _gatewayDomain.Text = l.GatewayDomain;
        _gatewayDomain.TextChanged += (_, _) => { l.GatewayDomain = _gatewayDomain.Text.Trim(); AutoSaveSettings(); };
        _portProxyListen.Text = l.PortProxyListenAddress;
        _portProxyListen.TextChanged += (_, _) => { l.PortProxyListenAddress = _portProxyListen.Text.Trim(); AutoSaveSettings(); };

        var clientCard = new NCard(L.T("conn.clientCard"), L.T("conn.clientCardSub"));
        clientCard.Add(Field(L.T("conn.clientPath"), FlowRow(_clientPath.Fill(240), browse)));
        clientCard.Add(FlowRow(_startButton, _status));

        _clientArgs.Width = Theme.Px(220);
        var argsField = Field(L.T("conn.args"), _clientArgs, stretch: false);

        var gwCard = new NCard(L.T("conn.gatewayCard"));
        var gwRow = new NRow { EqualHeight = false, Spacing = Theme.Px(12) };
        gwRow.Controls.Add(Field(L.T("conn.gatewayIp"), _gatewayHost).Weight(1.3f, 150));
        _gatewayPortBox = Number(() => l.GatewayPort, 1, 65535, v => l.GatewayPort = v);
        gwRow.Controls.Add(Field(L.T("conn.port"), _gatewayPortBox, stretch: false).Weight(0.8f, 120));
        gwCard.Add(gwRow);
        gwCard.Add(Field(L.T("conn.domain"), _gatewayDomain));
        gwCard.Add(Check(L.T("conn.hostsRedirect"), () => l.UseHostsRedirect, v => l.UseHostsRedirect = v).NoStretch());
        var ppRow = new NFlow();
        ppRow.Controls.Add(Check(L.T("conn.portProxy"), () => l.UsePortProxy, v => l.UsePortProxy = v));
        ppRow.Controls.Add(Lbl(L.T("conn.listenIp")));
        _portProxyListen.Width = Theme.Px(150);
        ppRow.Controls.Add(_portProxyListen);
        gwCard.Add(ppRow);

        var optCard = new NCard(L.T("conn.optionsCard"));
        optCard.Add(Check(L.T("conn.monitorPorts"), () => l.MonitorClientPorts, v => l.MonitorClientPorts = v).NoStretch());
        optCard.Add(Check(L.T("conn.autoClose"), () => l.AutoCloseClientOnExit, v => l.AutoCloseClientOnExit = v).NoStretch());
        optCard.Add(Check(L.T("conn.logPackets"), () => l.LogPackets, v => l.LogPackets = v).NoStretch());
        var noteBox = new NTextBox("", L.T("conn.noteHint"));
        var noteBtn = new NButton(L.T("conn.addNote"), Glyphs.Add);
        noteBtn.Click += (_, _) => AddPacketLogNote(noteBox);
        noteBox.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { AddPacketLogNote(noteBox); e.SuppressKeyPress = true; } };
        var noteRow = new NRow { EqualHeight = false, Spacing = Theme.Px(8) };
        noteRow.Controls.Add(noteBox.Weight(1f, 200));
        noteRow.Controls.Add(noteBtn);
        optCard.Add(noteRow);
        optCard.Add(BuildMarkKeyRow());
        optCard.Add(Hint(L.T("conn.optionsHint")));

        var advanced = new NStack { Spacing = Theme.Px(Theme.Gap) };
        advanced.Controls.Add(new NCard().Add(argsField));
        advanced.Controls.Add(CardRow(gwCard.Weight(1.2f, 320), optCard.Weight(1f, 300)));
        Lay.SetShown(advanced, false);
        var bar = new NCollapseBar(L.T("conn.advanced"));
        bar.ExpandedChanged += (_, _) => Lay.SetShown(advanced, bar.Expanded);

        WithInfo(clientCard, "client");
        WithInfo(gwCard, "gateway");
        WithInfo(optCard, "connOptions");
        page.Controls.Add(clientCard);
        page.Controls.Add(BuildAutoLoginCard());
        page.Controls.Add(bar);
        page.Controls.Add(advanced);
        return page;
    }

    /// <summary>
    /// Seçilen client'ın Media.pk2 dosyasındaki DIVISIONINFO.TXT / GATEPORT.TXT'den gateway alan adını,
    /// IP'sini (DNS ile) ve portunu okuyup Bağlantı alanlarına yazar.
    /// </summary>
    private void AutoFillGatewayFromClient(string clientPath)
    {
        Task.Run(() =>
        {
            ClientGatewayInfo info;
            try
            {
                info = ClientGatewayInfo.ReadFromClient(clientPath);
            }
            catch (Exception ex)
            {
                AppendLog(L.F("log.gwReadFailed", ex.Message));
                return;
            }

            string? host = info.PrimaryHost;
            if (host == null)
            {
                AppendLog(L.F("log.gwReadFailed", "DIVISIONINFO.TXT"));
                return;
            }

            bool hostIsIp = IPAddress.TryParse(host, out _);
            string? ip = hostIsIp ? host : ResolveGatewayIp(host);
            if (ip == null)
                AppendLog(L.F("log.gwDnsFailed", host));
            AppendLog(L.F("log.gwFilled", host, ip ?? "-", info.Port > 0 ? info.Port.ToString() : "-"));
            RunOnUi(() => ApplyGatewayInfo(hostIsIp ? null : host, ip, info.Port));
        });
    }

    /// <summary>
    /// Alan adının gerçek IPv4 adresi. Botun hosts yönlendirmesi açıksa sistem çözümlemesi yerel dinleme IP'sini
    /// döndürebilir; bu yüzden loopback ve portproxy dinleme adresi elenir.
    /// </summary>
    private string? ResolveGatewayIp(string domain)
    {
        try
        {
            string listenIp = _settings.Login.PortProxyListenAddress.Trim();
            return Dns.GetHostAddresses(domain)
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
                .Select(a => a.ToString())
                .FirstOrDefault(a => a != listenIp);
        }
        catch
        {
            return null;
        }
    }

    private void ApplyGatewayInfo(string? domain, string? ip, int port)
    {
        if (domain != null) _gatewayDomain.Text = domain;
        if (ip != null) _gatewayHost.Text = ip;
        if (port > 0 && _gatewayPortBox != null) _gatewayPortBox.Value = port;
    }

    /// <summary>Paket kaydı açıksa kutudaki notu kayda işaret olarak yazar.</summary>
    private void AddPacketLogNote(NTextBox box)
    {
        string note = box.Text.Trim();
        if (note.Length == 0) return;
        var logger = _proxy?.PacketLogger;
        if (logger == null)
        {
            AppendLog(L.T("log.packetNoteOff"));
            return;
        }
        logger.Mark(note);
        AppendLog(L.F("log.packetNote", note));
        box.Text = "";
    }

    private readonly GlobalHotkeyMonitor _markKeyMonitor = new();
    private string _markKeySpec = "";

    /// <summary>
    /// Kayıt işaret tuşu: oyundaki bir tuşun (ör. Target Enemy) basıldığı anı milisaniyesiyle paket kaydına işaretler.
    /// Ayara kaydedilmez; yalnızca bu oturumda geçerlidir. Sadece seçilen tuş izlenir, başka tuşlar kaydedilmez.
    /// </summary>
    private Control BuildMarkKeyRow()
    {
        var box = new NHotkeyBox { Text = L.T("conn.markKeyNone") };
        box.KeyCaptured += (_, e) =>
        {
            if (e.KeyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LControlKey or Keys.RControlKey
                or Keys.LShiftKey or Keys.RShiftKey or Keys.LMenu or Keys.RMenu)
                return;
            string spec = e.KeyCode == Keys.Escape ? "" : FormatMarkKey(e);
            if (spec.Length > 0 && !GlobalHotkeyMonitor.TryParse(spec, out HotkeyBinding _)) return;
            _markKeySpec = spec;
            _markKeyMonitor.Configure(spec);
            box.Text = spec.Length == 0 ? L.T("conn.markKeyNone") : spec;
            if (spec.Length > 0) AppendLog(L.F("log.markKeySet", spec));
        };
        _markKeyMonitor.Pressed += () => _proxy?.PacketLogger?.Mark($"TUŞ BASILDI ({_markKeySpec})");
        Disposed += (_, _) => _markKeyMonitor.Dispose();
        return Field(L.T("conn.markKey"), box);
    }

    private static string FormatMarkKey(KeyEventArgs e)
    {
        var parts = new List<string>(4);
        if (e.Control) parts.Add("Ctrl");
        if (e.Alt) parts.Add("Alt");
        if (e.Shift) parts.Add("Shift");
        parts.Add(e.KeyCode is >= Keys.D0 and <= Keys.D9 ? ((char)('0' + (e.KeyCode - Keys.D0))).ToString() : e.KeyCode.ToString());
        return string.Join("+", parts);
    }
}
