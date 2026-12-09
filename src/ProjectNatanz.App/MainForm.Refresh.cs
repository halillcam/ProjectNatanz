using ProjectNatanz.App.Ui;

namespace ProjectNatanz.App;

/// <summary>Periyodik UI yenileme (karakter, istatistik, listeler).</summary>
public sealed partial class MainForm
{
    private void OnUiTimer()
    {
        RefreshLaunchButtons();
        // Gizliyken arayüz listeleri yenilenmez (pencere asla kendiliğinden açılmaz); gösterilince kirli bayraklar işlenir.
        if (_isBotHidden || !Visible) return;

        RefreshStatsDynamic();
        if (_entitiesDirty)
        {
            _entitiesDirty = false;
            RefreshNearbyPlayers();
            RefreshNearbyMobs();
#if !NO_TARGET_SUPPORT
            RefreshSmartTargetLive();
#endif
        }
        if (_inventoryDirty)
        {
            _inventoryDirty = false;
            RefreshProtectionInventory();
            RefreshPotCombos();
        }
        if (_skillsDirty)
        {
            _skillsDirty = false;
            RefreshResSkillsCombo();
            RefreshSkillLists();
        }
    }

    private void RefreshCharacter()
    {
        var me = _game.Me;
        if (!string.IsNullOrWhiteSpace(me.Name) &&
            !string.Equals(_loadedProfileChar, me.Name, StringComparison.OrdinalIgnoreCase))
        {
            LoadCharacterProfile(me.Name);
        }

        if (_game.InGame && _connectionText != L.T("conn.inGame"))
            SetConnectionStatus(L.T("conn.inGame"), Theme.Success);
        if (_game.InGame && _inGameSince == null)
            _inGameSince = DateTime.Now;

        string name = string.IsNullOrEmpty(me.Name) ? "-" : me.Name;
        _tileChar.Value = name;
        _tileLevel.Value = me.Level == 0 ? "-" : me.Level.ToString();
        _tileSp.Value = me.SkillPoints.ToString("N0");
        _tileGold.Value = me.Gold.ToString("N0");
        _tileKills.Value = _game.KilledMobCount.ToString("N0");
        _hpText.Text = $"{me.Hp:N0} / {me.MaxHp:N0} (%{me.HpPercent})";
        _hpBar.Value = Math.Clamp(me.HpPercent, 0, 100);
        _mpText.Text = $"{me.Mp:N0} / {me.MaxMp:N0} (%{me.MpPercent})";
        _mpBar.Value = Math.Clamp(me.MpPercent, 0, 100);
        _zerkText.Text = L.F("dash.zerkValue", me.Berserk);
        _zerkBar.Value = Math.Clamp((int)me.Berserk, 0, 5);
        _badStatusPill.Text = me.HasBadStatus ? L.T("dash.debuff") : L.T("dash.clean");
        _badStatusPill.Accent = me.HasBadStatus ? Theme.Warning : Theme.Success;

        _statusBar.CharName = name;
        _statusBar.LevelText = me.Level == 0 ? "" : L.F("status.level", me.Level);
        _statusBar.Hp = Math.Clamp(me.HpPercent, 0, 100);
        _statusBar.Mp = Math.Clamp(me.MpPercent, 0, 100);
        _statusBar.Berserk = Math.Clamp((int)me.Berserk, 0, 5);
        UpdateTitle();
    }

    private static string FormatSpan(DateTime? since)
    {
        if (since is not { } s) return "00:00:00";
        var span = DateTime.Now - s;
        return $"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}";
    }

    private void RefreshStatsDynamic()
    {
        RefreshSystemTiles();
        var pos = _game.Me.LivePosition;
        if (pos.IsValid)
        {
            var w = pos.ToWorld();
            _tilePos.Value = $"{w.X:0}, {w.Y:0}";
            _tilePos.Sub = _itemDb != null && _itemDb.TryGetRegionName(pos.RegionId, out string regionName)
                ? L.F("dash.regionNamed", regionName, pos.XSector, pos.YSector)
                : L.F("dash.region", pos.XSector, pos.YSector);
        }
        else
        {
            _tilePos.Value = "-";
            _tilePos.Sub = L.T("dash.posUnknown");
        }

        _tileKills.Value = _game.KilledMobCount.ToString("N0");
        string uptime = FormatSpan(_botStartedAt);
        _tileUptime.Value = uptime;
        _statusBar.Uptime = uptime;
        bool clientAlive = _clientWindow.IsClientRunning();
        if (!clientAlive) _clientStartedAt = null;
        _tileClient.Value = clientAlive ? FormatSpan(_clientStartedAt) : L.T("dash.closed");
        _tileClient.Sub = clientAlive ? L.T("dash.clientRunning") : L.T("dash.clientNotRunning");
        _tileInGame.Value = _game.InGame ? FormatSpan(_inGameSince) : "-";
        _tileInGame.Sub = _connectionText;
        string botState = _engine.IsRunning ? (_townLoop.IsBusy ? L.T("bot.townLoop") : L.T("bot.running")) : L.T("bot.stopped");
        _tileUptime.Sub = botState;
        _botStatePill.Text = L.F("dash.botState", botState);
        _botStatePill.Accent = _engine.IsRunning ? (_townLoop.IsBusy ? Theme.Warning : Theme.Success) : Theme.Error;
        if (_engine.IsRunning)
            _statusBar.SetBot(_townLoop.IsBusy ? L.T("bot.townLoop") : L.T("bot.running"), _townLoop.IsBusy ? Theme.Warning : Theme.Success);
    }
}
