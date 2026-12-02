using ProjectNatanz.App.Ui;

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

    private Control BuildConnectionPage()
    {
        var page = NewPage(L.T("conn.title"), L.T("conn.subtitle"));
        var l = _settings.Login;

        _clientPath.Text = l.ClientPath;
        _clientPath.TextChanged += (_, _) => { l.ClientPath = _clientPath.Text.Trim(); AutoSaveSettings(); };
        var browse = new NButton(L.T("conn.browse"), Glyphs.Folder);
        browse.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "sro_client.exe|sro_client.exe|Exe|*.exe" };
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _clientPath.Text = dlg.FileName;
                l.ClientPath = dlg.FileName;
                AutoSaveSettings();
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
        _clientArgs.Width = Theme.Px(220);
        clientCard.Add(Field(L.T("conn.args"), _clientArgs, stretch: false));

        var gwCard = new NCard(L.T("conn.gatewayCard"));
        var gwRow = new NRow { EqualHeight = false, Spacing = Theme.Px(12) };
        gwRow.Controls.Add(Field(L.T("conn.gatewayIp"), _gatewayHost).Weight(1.3f, 150));
        gwRow.Controls.Add(Field(L.T("conn.port"), Number(() => l.GatewayPort, 1, 65535, v => l.GatewayPort = v), stretch: false).Weight(0.8f, 120));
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
        optCard.Add(Hint(L.T("conn.optionsHint")));

        var startCard = new NCard();
        startCard.Add(FlowRow(_startButton, _status));

        page.Controls.Add(clientCard);
        page.Controls.Add(CardRow(gwCard.Weight(1.2f, 320), optCard.Weight(1f, 300)));
        page.Controls.Add(startCard);
        return page;
    }
}
