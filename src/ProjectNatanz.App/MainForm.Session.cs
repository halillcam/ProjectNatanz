using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Launch;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.Platform;
using ProjectNatanz.Core.Protocol;

namespace ProjectNatanz.App;

/// <summary>Oturum başlatma: proxy, portproxy, hosts yönlendirmesi, client açma, Media.pk2 yükleme.</summary>
public sealed partial class MainForm
{
    /// <summary>Client "Oyundan Çık" istedi mi (0x7005 mod 1); bağlantı kopunca asılı client kapatılır.</summary>
    private volatile bool _exitRequested;

    /// <summary>Client açılıyor (Media.pk2 yükleme + başlatma sürüyor).</summary>
    private bool _clientLaunching;

    /// <summary>
    /// Yeni oturum başlatır: önceki proxy / yönlendirmeleri kapatır, yerel gateway + agent proxy'sini,
    /// isteğe bağlı portproxy ve hosts yönlendirmesini açar, ardından client'ı arka planda başlatır.
    /// </summary>
    /// <param name="byUser">False: oto giriş yeniden açıyor (deneme sayacı korunur).</param>
    private void StartBot(bool byUser = true)
    {
        if (_clientLaunching || _clientWindow.IsClientRunning())
            return;
        var login = _settings.Login;
        login.ClientPath = _clientPath.Text.Trim();
        if (!ValidateLoginSettings(login))
            return;

        ResetSession();
        _autoLogin.OnClientLaunching(byUser);
        var agentHandler = CreateAgentHandler();

        int localGatewayPort = login.UsePortProxy ? login.LocalGatewayPort : login.GatewayPort;
        if (!TryStartProxy(login, localGatewayPort, agentHandler))
            return;

        string listenIp = string.IsNullOrWhiteSpace(login.PortProxyListenAddress) ? "127.0.0.1" : login.PortProxyListenAddress.Trim();
        if (login.UsePortProxy && !TryStartPortProxy(login, listenIp))
            return;
        if (login.UseHostsRedirect && !string.IsNullOrWhiteSpace(login.GatewayDomain) && !TryStartHostsRedirect(login, listenIp))
            return;

        LaunchClientInBackground(login, listenIp, localGatewayPort);
    }

    private bool ValidateLoginSettings(LoginSettings login)
    {
        if (!File.Exists(login.ClientPath))
        {
            NDialog.Info(this, AppTitle, L.T("dlg.clientNotFound"), L.T("dlg.ok"));
            return false;
        }
        if (login.GatewayHost == "")
        {
            NDialog.Info(this, AppTitle, L.T("dlg.enterGateway"), L.T("dlg.ok"));
            return false;
        }
        return true;
    }

    /// <summary>Önceki oturumun proxy, portproxy, hosts ve port izleyicisini kapatır; modül durumlarını sıfırlar.</summary>
    private void ResetSession()
    {
        _engine.OnAgentDisconnected();
        _protection.ResetCooldowns();
        _gmRadar.ResetCooldowns();
        _game.InGame = false;
        _loadedProfileChar = null;
        _exitRequested = false;
        _portMonitor?.Dispose();
        _portMonitor = null;
        _hostsRedirect?.Dispose();
        _hostsRedirect = null;
        _portProxy?.Dispose();
        _portProxy = null;
        _proxy?.Dispose();
    }

    private AgentPacketHandler CreateAgentHandler()
    {
        var agentHandler = new AgentPacketHandler(_game, () => _itemDb);
        agentHandler.Log += AppendLog;
        agentHandler.LogoutRequested += mode =>
        {
            _exitRequested = mode == 1;
            AppendLog(mode == 1 ? L.T("log.exitRequested") : L.T("log.toCharSelect"));
        };
        return agentHandler;
    }

    private bool TryStartProxy(LoginSettings login, int localGatewayPort, AgentPacketHandler agentHandler)
    {
        string? redirectedDomain = login.UseHostsRedirect ? login.GatewayDomain : null;

        _proxy = new BotProxy(login.GatewayHost, login.GatewayPort, localGatewayPort, login.LocalAgentPort, redirectedDomain)
        {
            AgentPacketHandler = (session, source, packet) =>
            {
                var forwarded = _autoLogin.OnAgentPacket(session, source, packet);
                if (source == PacketSource.Client)
                    _returnToArea.OnClientPacket(forwarded);
                return agentHandler.Handle(session, source, forwarded);
            },
            GatewayWatcher = _autoLogin.OnGatewayPacket,
            OwnerPid = () => _clientWindow.ClientPid,
#if !NO_TARGET_SUPPORT
            AgentClientInterceptor = _smartTarget.Interceptor,
#endif
        };
        _proxy.Log += AppendLog;
        if (login.LogPackets)
        {
            // Yalnızca istenen oturum için: dosya exe'nin yanındaki logs\ klasörüne yazılır, ID/şifre paketleri gizlenir.
            _proxy.PacketLogger = new PacketLogger(Path.Combine(AppContext.BaseDirectory, "logs"));
            AppendLog(L.F("log.packetLog", _proxy.PacketLogger.FilePath));
        }
        _proxy.AgentConnected += () =>
        {
            _engine.OnAgentConnected();
            RunOnUi(() => SetConnectionStatus(L.T("conn.connecting"), Theme.Warning));
        };
        _proxy.AgentDisconnected += () => OnAgentDisconnected(agentHandler);
        try
        {
            _proxy.Start();
            return true;
        }
        catch (Exception ex)
        {
            AppendLog(L.F("log.proxyFailed", ex.Message));
            return false;
        }
    }

    private void OnAgentDisconnected(AgentPacketHandler agentHandler)
    {
        bool botWasRunning = _engine.IsRunning;
        bool userExit = _exitRequested;
        _game.InGame = false;
        _inGameSince = null;
        _engine.OnAgentDisconnected();
        _protection.ResetCooldowns();
        _gmRadar.ResetCooldowns();
        agentHandler.Reset();
        RunOnUi(() => SetConnectionStatus(L.T("conn.disconnected"), Theme.Error));
        _autoLogin.OnDisconnected(userExit, botWasRunning);

        if (_exitRequested && _settings.Login.AutoCloseClientOnExit)
        {
            _exitRequested = false;
            CloseClientIfStuckAfterExit();
        }
    }

    /// <summary>Oyundan "Çıkış" sonrası client beyaz ekranda asılı kalırsa (görev çubuğunda kalıyor) 4 sn sonra kapatır.</summary>
    private void CloseClientIfStuckAfterExit()
    {
        int pid = _clientWindow.ClientPid;
        Task.Run(async () =>
        {
            await Task.Delay(4000);
            if (_clientWindow.ClientPid == pid && _clientWindow.IsClientRunning())
            {
                AppendLog(L.T("log.clientStuck"));
                _clientWindow.Kill(AppendLog);
            }
        });
    }

    private bool TryStartPortProxy(LoginSettings login, string listenIp)
    {
        if (listenIp.Equals(login.GatewayHost, StringComparison.OrdinalIgnoreCase))
            AppendLog(L.T("log.listenIpLoop"));

        try
        {
            _portProxy = new PortProxyRedirector(listenIp, login.GatewayPort, login.LocalGatewayPort, AppendLog);
            _portProxy.Start();
            return true;
        }
        catch (Exception ex)
        {
            AppendLog(L.F("log.portProxyError", ex.Message));
            _portProxy?.Dispose();
            _portProxy = null;
            SetConnectionStatus(L.T("conn.error"), Theme.Error);
            return false;
        }
    }

    private bool TryStartHostsRedirect(LoginSettings login, string listenIp)
    {
        if (login.GatewayHost.Equals(login.GatewayDomain, StringComparison.OrdinalIgnoreCase))
            AppendLog(L.T("log.gatewayIpHint"));

        try
        {
            _hostsRedirect = new HostsRedirector(login.GatewayDomain, listenIp, AppendLog);
            _hostsRedirect.Start();
            return true;
        }
        catch (Exception ex)
        {
            AppendLog(L.F("log.hostsError", ex.Message));
            _hostsRedirect?.Dispose();
            _hostsRedirect = null;
            _portProxy?.Dispose();
            _portProxy = null;
            SetConnectionStatus(L.T("conn.error"), Theme.Error);
            return false;
        }
    }

    /// <summary>Media.pk2 yükleme, Fake Console, port izleme ve client başlatmayı UI'yi kilitlemeden yapar.</summary>
    private void LaunchClientInBackground(LoginSettings login, string listenIp, int localGatewayPort)
    {
        SetConnectionStatus(L.T("conn.clientOpening"), Theme.Warning);
        _clientLaunching = true;
        RefreshLaunchButtons();
        Task.Run(() =>
        {
            try
            {
                EnsureItemDatabaseLoaded(login.ClientPath);
                ApplyFakeConsoleSetting(login.ClientPath, quietIfUnchanged: true);

                if (login.MonitorClientPorts)
                {
                    _portMonitor = new TcpPortMonitor(listenIp, login.GatewayHost, AppendLog);
                    _portMonitor.StartSynCapture();
                }

                int pid = ClientLauncher.Launch(login.ClientPath, login.ClientArguments, AppendLog);
                OnClientLaunched(pid, login, localGatewayPort);
            }
            catch (Exception ex)
            {
                AppendLog(L.F("log.clientFailed", ex.Message));
                RunOnUi(() => SetConnectionStatus(L.T("conn.error"), Theme.Error));
            }
            finally
            {
                RunOnUi(() =>
                {
                    _clientLaunching = false;
                    RefreshLaunchButtons();
                });
            }
        });
    }

    /// <summary>Client açıkken veya açılırken başlatma butonları pasif (yanlışlıkla basınca oyundan atıyordu).</summary>
    private void RefreshLaunchButtons()
    {
        bool canLaunch = !_clientLaunching && !_clientWindow.IsClientRunning();
        _startButton.Enabled = canLaunch;
        _clientStartButton.Enabled = canLaunch;
    }

    private void OnClientLaunched(int pid, LoginSettings login, int localGatewayPort)
    {
        _clientWindow.SetClientPid(pid);
        _clientStartedAt = DateTime.Now;
        _inGameSince = null;
        _netAuditor?.Dispose();
        _netAuditor = new ExternalConnectionAuditor(pid, new[] { localGatewayPort, login.LocalAgentPort }, AppendLog);
        RunOnUi(() =>
        {
            _trayToggleClient.Checked = false;
            _clientHideButton.Text = L.T("act.hideClient");
            _clientHideButton.Glyph = Glyphs.Hide;
        });
        _portMonitor?.StartPidMonitor(pid);
        AppendLog(L.F("log.clientOpened", pid));
        RunOnUi(() => SetConnectionStatus(L.T("conn.clientOpen"), Theme.Warning));
    }

    private void SetConnectionStatus(string text, Color color)
    {
        _connectionText = text;
        _status.Text = L.F("conn.statusLine", text);
        _status.Accent = color;
        _statusBar.SetConnection(text, color);
        UpdateTitle();
    }

    private void EnsureItemDatabaseLoaded(string clientPath)
    {
        string mediaPath = Path.Combine(Path.GetDirectoryName(clientPath) ?? "", "Media.pk2");
        if (_itemDb != null && string.Equals(_itemDbPath, mediaPath, StringComparison.OrdinalIgnoreCase))
            return;
        if (!File.Exists(mediaPath))
        {
            AppendLog(L.F("log.mediaMissing", mediaPath));
            return;
        }

        try
        {
            _itemDb = ItemDatabase.LoadFromMediaPk2(mediaPath);
            _itemDbPath = mediaPath;
            LoadPickerData(_itemDb);
            var catalogRes = _itemDb.GetCatalogResSkills();
            _game.SetCatalogResSkills(catalogRes);
            AppendLog(L.F("log.mediaLoaded", _itemDb.Count, _itemDb.CharacterCount, _itemDb.SkillCount, _itemDb.ResSkillCount,
                _itemDb.SkillFilesParsed, _itemDb.SkillFilesFound));
            if (_itemDb.TryGetResSkill(8383, out var godly))
                AppendLog(L.F("log.skilldataDecrypted", godly.DisplayName));
        }
        catch (Exception ex)
        {
            AppendLog(L.F("log.mediaFailed", ex.Message));
        }
    }

    /// <summary>Fake Game Console ayarını Media.pk2'ye uygular (client kapalıyken).</summary>
    private bool ApplyFakeConsoleSetting(string clientPath, bool quietIfUnchanged)
    {
        string mediaPath = Path.Combine(Path.GetDirectoryName(clientPath) ?? "", "Media.pk2");
        if (!File.Exists(mediaPath))
        {
            AppendLog(L.F("log.fcMediaMissing", mediaPath));
            return false;
        }
        try
        {
            bool want = _settings.Extra.FakeConsoleEnabled;
            var state = FakeConsolePatcher.GetState(mediaPath);
            bool isOn = state is FakeConsolePatcher.State.Enabled or FakeConsolePatcher.State.EnabledManual;
            if (isOn == want)
            {
                if (!quietIfUnchanged)
                    AppendLog(want ? L.T("log.fcAlreadyOn") : L.T("log.fcAlreadyOff"));
                return true;
            }
            if (_clientWindow.IsClientRunning())
            {
                AppendLog(L.T("log.fcClientOpen"));
                return false;
            }
            string backupDir = Path.Combine(AppContext.BaseDirectory, "backup");
            return FakeConsolePatcher.SetEnabled(mediaPath, want, backupDir, AppendLog);
        }
        catch (Exception ex)
        {
            AppendLog(L.F("log.fcError", ex.Message));
            return false;
        }
    }
}
