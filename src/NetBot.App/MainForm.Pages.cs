using NetBot.App.Ui;
using NetBot.Core.Config;
using NetBot.Core.Game;
using NetBot.Core.Launch;

namespace NetBot.App;

public sealed partial class MainForm
{
    private const int SkillListRows = 15;

    // ---- Dashboard ----
    private readonly NStatTile _tileChar = new(Glyphs.Person, Theme.Primary);
    private readonly NStatTile _tileLevel = new(Glyphs.Star, Theme.Primary);
    private readonly NStatTile _tileSp = new(Glyphs.Bolt, Theme.Primary);
    private readonly NStatTile _tileGold = new(Glyphs.Coins, Theme.Warning);
    private readonly NStatTile _tileKills = new(Glyphs.Attack, Theme.Primary);
    private readonly NStatTile _tileUptime = new(Glyphs.Timer, Theme.Success);
    private readonly NStatTile _tileClient = new(Glyphs.Desktop, Theme.Info);
    private readonly NStatTile _tileInGame = new(Glyphs.Clock, Theme.Info);
    private readonly NStatTile _tilePos = new(Glyphs.Location, Theme.Primary);
    private readonly NLabel _hpText = new("-", Theme.Mono);
    private readonly NLabel _mpText = new("-", Theme.Mono);
    private readonly NLabel _zerkText = new("-", Theme.Mono, Theme.Warning);
    private readonly NBar _hpBar = new(Theme.Hp);
    private readonly NBar _mpBar = new(Theme.Mp);
    private readonly NSegmentBar _zerkBar = new();
    private readonly NPill _badStatusPill = new("-", Theme.Success);
    private readonly NPill _botStatePill = new("-", Theme.Error, Glyphs.Bolt);

    // ---- Bağlantı ----
    private readonly NTextBox _clientPath = new("", "C:\\...\\sro_client.exe", Glyphs.Folder);
    private readonly NTextBox _clientArgs = new();
    private readonly NTextBox _gatewayHost = new("", "0.0.0.0", mono: true);
    private readonly NTextBox _gatewayDomain = new("", "gateway.example.com");
    private readonly NTextBox _portProxyListen = new("", "127.0.0.1", mono: true);
    private readonly NButton _startButton = new(L.T("conn.login"), Glyphs.Launch, ButtonKind.Primary);
    private readonly NPill _status = new("-", Theme.OnSurfaceVariant, Glyphs.Wifi);

    // ---- Koruma ----
    private readonly NFlow _inventoryPills = new() { SpacingX = Theme.Px(6) };
    private readonly NComboBox _hpPotCombo = new(300);
    private readonly NComboBox _mpPotCombo = new(300);
    private readonly NComboBox _vigorPotCombo = new(300);

    // ---- Kasılma & Saldırı ----
    private readonly NListView _nearbyMobList = new() { VisibleRows = 7, EmptyText = L.T("atk.noMobs") };
    private readonly NLabel _nearbyMobHeader = SectionLabel(L.F("atk.nearbyMobs", 0));
    private readonly NLabel _areaInfo = Hint("");
    private readonly NListView _learnedAttackList = SkillList();
    private readonly NListView _learnedBuffList = SkillList();
    private readonly NListView _attackSkillList = SkillList();
    private readonly NListView _buffSkillList = SkillList();
    private readonly List<Action> _attackAreaSync = new();
    private readonly NComboBox _imbueCombo = new(240);
    private NTabs? _skillTabs;

    private sealed record ImbueChoice(uint Id, string Label)
    {
        public override string ToString() => Label;
    }

    private static NListView SkillList() => new()
    {
        VisibleRows = SkillListRows,
        RowHeight = Theme.Px(28),
        EmptyText = L.T("atk.skillsEmpty"),
    };

    // =====================================================================
    // Ortak sayfa yardımcıları
    // =====================================================================
    private static NStack NewPage(string title, string subtitle, params Control[] headerRight)
    {
        var page = new NStack
        {
            Padding = new Padding(Theme.Px(Theme.PageMargin)),
            Spacing = Theme.Px(Theme.Gap),
            BackColor = Theme.Background,
        };
        var head = new NFlow { SpacingX = Theme.Px(10), SpacingY = Theme.Px(10) };
        var titles = new NStack { Spacing = Theme.Px(2) };
        titles.Controls.Add(new NLabel(title, Theme.PageTitle));
        titles.Controls.Add(new NLabel(subtitle, Theme.Body, Theme.OnSurfaceVariant) { Wrap = true });
        head.Controls.Add(titles.Fill(280));
        foreach (var c in headerRight) head.Controls.Add(c);
        page.Controls.Add(head);
        return page;
    }

    private static NLabel Lbl(string text) => new(text, Theme.Label, Theme.OnSurfaceVariant);

    private static NLabel SectionLabel(string text) => new(text, Theme.LabelStrong, Theme.OnSurfaceVariant);

    private static NLabel Hint(string text) => new(text, Theme.Small, Theme.OnSurfaceVariant) { Wrap = true };

    private static NFlow FlowRow(params Control[] controls)
    {
        var f = new NFlow();
        f.Controls.AddRange(controls);
        return f;
    }

    /// <summary>Üstte küçük etiket, altta kontrol.</summary>
    private static NStack Field(string label, Control control, bool stretch = true)
    {
        var s = new NStack { Spacing = Theme.Px(5) };
        s.Controls.Add(new NLabel(label, Theme.Small, Theme.OnSurfaceVariant));
        s.Controls.Add(stretch ? control : control.NoStretch());
        return s;
    }

    /// <summary>Başlık + liste + isteğe bağlı alt düğmeler.</summary>
    private static NStack ListColumn(Control header, NListView list, params Control[] below)
    {
        var s = new NStack { Spacing = Theme.Px(8) };
        s.Controls.Add(header);
        s.Controls.Add(list);
        if (below.Length > 0) s.Controls.Add(FlowRow(below));
        return s;
    }

    private static NRow Columns(params Control[] cols)
    {
        var r = new NRow { EqualHeight = false };
        r.Controls.AddRange(cols);
        return r;
    }

    private static NRow CardRow(params Control[] cards)
    {
        var r = new NRow();
        r.Controls.AddRange(cards);
        return r;
    }

    private NToggle Check(string text, Func<bool> getter, Action<bool> setter)
    {
        var t = new NToggle(text, getter());
        t.CheckedChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setter(t.Checked);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => t.Checked = getter());
        return t;
    }

    private NChip Chip(string text, Func<bool> getter, Action<bool> setter, Color? accent = null)
    {
        var c = new NChip(text, accent, getter()) { ShowDot = false };
        c.CheckedChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setter(c.Checked);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => c.Checked = getter());
        return c;
    }

    private NStepper Number(Func<int> getter, int min, int max, Action<int> setter, string suffix = "")
    {
        var n = new NStepper(min, max, getter(), suffix);
        n.ValueChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setter(n.Value);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => n.Value = Math.Clamp(getter(), min, max));
        return n;
    }

    private NSlider VolumeSlider(Func<int> getter, Action<int> setter, int width)
    {
        var s = new NSlider(0, 100, getter()) { Width = Theme.Px(width) };
        s.ValueChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setter(s.Value);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => s.Value = Math.Clamp(getter(), 0, 100));
        return s;
    }

    /// <summary>Metin kutusunu ayara bağlar (otomatik kayıt + profil senkronu).</summary>
    private void BindText(NTextBox box, Func<string> getter, Action<string> setter)
    {
        box.Text = getter();
        box.TextChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setter(box.Text.Trim());
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => { if (box.Text.Trim() != getter()) box.Text = getter(); });
    }

    // =====================================================================
    // 0. Panel (İstatistikler & Durum)
    // =====================================================================
    private Control BuildStatsPage()
    {
        var reset = new NButton(L.T("dash.resetCounters"), Glyphs.Reset);
        reset.Click += (_, _) => { _game.KilledMobCount = 0; RefreshCharacter(); };
        var page = NewPage(L.T("dash.title"), L.T("dash.subtitle"), _botStatePill, reset);

        _hpBar.Height = _mpBar.Height = _zerkBar.Height = Theme.Px(12);
        NStack Vital(string label, Control valueLabel, Control bar)
        {
            var s = new NStack { Spacing = Theme.Px(8) };
            s.Controls.Add(FlowRow(Lbl(label), new NLabel("").Fill(10), valueLabel));
            s.Controls.Add(bar);
            return s;
        }
        var vitals = new NCard(L.T("dash.vitals"));
        vitals.Header.Controls.Add(_badStatusPill);
        var vrow = new NRow();
        vrow.Controls.Add(Vital(L.T("dash.hp"), _hpText, _hpBar));
        vrow.Controls.Add(Vital(L.T("dash.mp"), _mpText, _mpBar));
        vrow.Controls.Add(Vital(L.T("dash.zerk"), _zerkText, _zerkBar));
        vitals.Add(vrow);

        _tileChar.Label = L.T("dash.character");
        _tileLevel.Label = L.T("dash.level");
        _tileSp.Label = L.T("dash.sp");
        _tileGold.Label = L.T("dash.gold");
        _tileKills.Label = L.T("dash.kills");
        _tileUptime.Label = L.T("dash.botUptime");
        _tileClient.Label = L.T("dash.clientUptime");
        _tileInGame.Label = L.T("dash.inGameTime");
        _tilePos.Label = L.T("dash.position");
        _tileChar.Sub = L.T("dash.charSub");
        _tileLevel.Sub = L.T("dash.levelSub");
        _tileSp.Sub = L.T("dash.spSub");
        _tileGold.Sub = L.T("dash.goldSub");
        _tileKills.Sub = L.T("dash.killsSub");

        page.Controls.Add(vitals);
        page.Controls.Add(CardRow(_tileChar, _tileLevel, _tileSp));
        page.Controls.Add(CardRow(_tileGold, _tileKills, _tileUptime));
        page.Controls.Add(CardRow(_tileClient, _tileInGame, _tilePos));
        return page;
    }

    // =====================================================================
    // 1. Silkroad Bağlantısı
    // =====================================================================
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

    // =====================================================================
    // 2. Koruma
    // =====================================================================
    private Control BuildProtectionPage()
    {
        var page = NewPage(L.T("prot.title"), L.T("prot.subtitle"));
        var p = _settings.Protection;

        WirePotCombo(_hpPotCombo, v => p.HpPotionItemId = v);
        WirePotCombo(_mpPotCombo, v => p.MpPotionItemId = v);
        WirePotCombo(_vigorPotCombo, v => p.VigorPotionItemId = v);

        var potCard = new NCard(L.T("prot.potCard"), L.T("prot.potCardSub"));
        var refreshInv = new NButton(L.T("prot.refreshInv"), Glyphs.Refresh) { Compact = true };
        refreshInv.Click += (_, _) => { RefreshPotCombos(); RefreshProtectionInventory(); };
        potCard.Header.Controls.Add(refreshInv);

        NBox PotRow(NToggle toggle, string percentLabel, NStepper percent, NComboBox combo)
        {
            var box = new NBox();
            box.Add(FlowRow(toggle, new NLabel("").Fill(10), Lbl(percentLabel), percent));
            box.Add(Field(L.T("prot.potion"), combo));
            return box;
        }
        var hpRow = PotRow(Check(L.T("prot.useHp"), () => p.UseHpPotion, v => p.UseHpPotion = v), L.T("prot.hpBelow"),
            Number(() => p.HpPotionPercent, 1, 99, v => p.HpPotionPercent = v, "%"), _hpPotCombo);
        var mpRow = PotRow(Check(L.T("prot.useMp"), () => p.UseMpPotion, v => p.UseMpPotion = v), L.T("prot.mpBelow"),
            Number(() => p.MpPotionPercent, 1, 99, v => p.MpPotionPercent = v, "%"), _mpPotCombo);
        potCard.Add(CardRow(hpRow, mpRow));

        var vigor = new NBox();
        vigor.Add(FlowRow(Check(L.T("prot.useVigor"), () => p.UseVigorPotion, v => p.UseVigorPotion = v)));
        vigor.Add(Field(L.T("prot.vigor"), _vigorPotCombo));
        vigor.Add(FlowRow(
            Check(L.T("prot.vigorHp"), () => p.VigorForHp, v => p.VigorForHp = v),
            Number(() => p.VigorHpPercent, 1, 99, v => p.VigorHpPercent = v, "%"),
            new NLabel("").Fill(10),
            Check(L.T("prot.vigorMp"), () => p.VigorForMp, v => p.VigorForMp = v),
            Number(() => p.VigorMpPercent, 1, 99, v => p.VigorMpPercent = v, "%")));
        potCard.Add(vigor);
        potCard.Add(SectionLabel(L.T("prot.inventory")));
        potCard.Add(_inventoryPills);

        var pillCard = new NCard(L.T("prot.pillCard"));
        pillCard.Add(FlowRow(
            Check(L.T("prot.universal"), () => p.UseUniversalPill, v => p.UseUniversalPill = v),
            Check(L.T("prot.purification"), () => p.UsePurificationPill, v => p.UsePurificationPill = v)));
        var delays = new NRow { EqualHeight = false, Spacing = Theme.Px(12) };
        delays.Controls.Add(Field(L.T("prot.potCooldown"), Number(() => p.PotionCooldownMs, 100, 10000, v => p.PotionCooldownMs = v, "ms"), false).Weight(1, 150));
        delays.Controls.Add(Field(L.T("prot.useDelay"), Number(() => p.UseDelayMs, 0, 5000, v => p.UseDelayMs = v, "ms"), false).Weight(1, 150));
        delays.Controls.Add(Field(L.T("prot.jitter"), Number(() => p.UseDelayJitterMs, 0, 2000, v => p.UseDelayJitterMs = v, "ms"), false).Weight(1, 150));
        pillCard.Add(delays);

        page.Controls.Add(potCard);
        page.Controls.Add(pillCard);
        RefreshProtectionInventory();
        return page;
    }

    private sealed record PotChoice(uint RefItemId, string Label)
    {
        public override string ToString() => Label;
    }

    private void WirePotCombo(NComboBox combo, Action<uint> setter)
    {
        combo.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressAutoSave || combo.SelectedItem is not PotChoice choice) return;
            setter(choice.RefItemId);
            AutoSaveSettings();
        };
    }

    private void RefreshPotCombos()
    {
        var p = _settings.Protection;
        FillPotCombo(_hpPotCombo, ConsumableKind.HpPotion, p.HpPotionItemId);
        FillPotCombo(_mpPotCombo, ConsumableKind.MpPotion, p.MpPotionItemId);
        FillPotCombo(_vigorPotCombo, ConsumableKind.VigorPotion, p.VigorPotionItemId);
    }

    private void FillPotCombo(NComboBox combo, ConsumableKind kind, uint savedId)
    {
        if (combo.DroppedDown) return;
        var groups = _game.GetConsumableGroups(kind);
        var autoItem = _game.FindConsumable(kind);
        string autoLabel = autoItem?.Info != null
            ? L.F("prot.autoPot", autoItem.Info.DisplayName)
            : L.T("prot.autoNoPot");
        var items = new List<PotChoice> { new(0, autoLabel) };
        foreach (var (info, total) in groups)
            items.Add(new PotChoice(info.Id, $"{info.DisplayName}  x{total}"));
        if (savedId != 0 && items.All(i => i.RefItemId != savedId))
            items.Add(new PotChoice(savedId, L.T("prot.savedMissing")));

        bool prev = _suppressAutoSave;
        _suppressAutoSave = true;
        try
        {
            combo.SetItems(items, Math.Max(0, items.FindIndex(i => i.RefItemId == savedId)));
        }
        finally
        {
            _suppressAutoSave = prev;
        }
    }

    private void RefreshProtectionInventory()
    {
        int free = _game.FreeBagSlots();
        var pills = new List<(string Label, int Count, Color Accent)>
        {
            (L.T("inv.hp"), _game.CountConsumableSlots(ConsumableKind.HpPotion), Theme.Hp),
            (L.T("inv.mp"), _game.CountConsumableSlots(ConsumableKind.MpPotion), Theme.Mp),
            (L.T("inv.vigor"), _game.CountConsumableSlots(ConsumableKind.VigorPotion), Theme.ChatPm),
            (L.T("inv.universal"), _game.CountConsumableSlots(ConsumableKind.UniversalPill), Theme.Info),
            (L.T("inv.purification"), _game.CountConsumableSlots(ConsumableKind.PurificationPill), Theme.Info),
            (L.T("inv.return"), _game.CountConsumableSlots(ConsumableKind.ReturnScroll), Theme.Warning),
        };
        string freeText = free == int.MaxValue ? "-" : free.ToString();
        var texts = pills.Select(x => (Text: $"{x.Label}: {x.Count}", x.Accent)).ToList();
        texts.Add((L.F("inv.free", freeText), Theme.Success));

        if (_inventoryPills.Controls.Count != texts.Count)
        {
            _inventoryPills.Controls.Clear();
            foreach (var t in texts) _inventoryPills.Controls.Add(new NPill(t.Text, t.Accent));
        }
        for (int i = 0; i < texts.Count; i++)
            ((NPill)_inventoryPills.Controls[i]).Text = texts[i].Text;
        _inventoryPills.Controls[0].Parent?.PerformLayout();
    }

    // =====================================================================
    // 3. Kasılma & Saldırı
    // =====================================================================
    private Control BuildAttackPage()
    {
        var page = NewPage(L.T("atk.title"), L.T("atk.subtitle"));
        var a = _settings.Attack;

        // --- Kasılma alanı ---
        var areaCard = new NCard(L.T("atk.areaCard"));
        areaCard.Header.Controls.Add(Check(L.T("atk.enabled"), () => a.Enabled, v => a.Enabled = v));
        var xNum = Number(() => (int)CenterWorld().X, -200000, 200000, v => SetCenterWorld(v, CenterWorld().Y));
        var yNum = Number(() => (int)CenterWorld().Y, -200000, 200000, v => SetCenterWorld(CenterWorld().X, v));
        xNum.Width = yNum.Width = Theme.Px(150);
        _attackAreaSync.Add(() => { xNum.Value = Math.Clamp((int)CenterWorld().X, -200000, 200000); yNum.Value = Math.Clamp((int)CenterWorld().Y, -200000, 200000); });
        var xy = new NRow { EqualHeight = false, Spacing = Theme.Px(12) };
        xy.Controls.Add(Field(L.T("atk.centerX"), xNum).Weight(1, 120));
        xy.Controls.Add(Field(L.T("atk.centerY"), yNum).Weight(1, 120));
        areaCard.Add(xy);

        var radius = new NSlider(5, 500, a.RadiusMeters) { Format = v => $"{v} m" };
        radius.ValueChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            a.RadiusMeters = radius.Value;
            UpdateAreaInfo();
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => radius.Value = Math.Clamp(a.RadiusMeters, 5, 500));
        areaCard.Add(Field(L.T("atk.radius"), radius));

        var getPos = new NButton(L.T("atk.usePosition"), Glyphs.Location);
        getPos.Click += (_, _) =>
        {
            var pos = _game.Me.Position;
            if (!pos.IsValid)
            {
                AppendLog(L.T("log.atkPosUnknown"));
                return;
            }
            a.CenterXSector = pos.XSector;
            a.CenterYSector = pos.YSector;
            a.CenterX = pos.X;
            a.CenterY = pos.Y;
            a.CenterZ = pos.Z;
            SyncAreaUi();
            AutoSaveSettings();
            var w = pos.ToWorld();
            AppendLog(L.F("log.atkCenterSet", $"{w.X:0}", $"{w.Y:0}"));
        };
        var clearArea = new NButton(L.T("atk.clearCenter"), Glyphs.Clear);
        clearArea.Click += (_, _) =>
        {
            a.CenterXSector = a.CenterYSector = 0;
            a.CenterX = a.CenterY = a.CenterZ = 0;
            SyncAreaUi();
            AutoSaveSettings();
        };
        areaCard.Add(FlowRow(getPos, clearArea));
        areaCard.Add(Check(L.T("atk.returnIdle"), () => a.ReturnToCenterWhenIdle, v => a.ReturnToCenterWhenIdle = v).NoStretch());
        areaCard.Add(_areaInfo);

        // --- Hedef filtreleri ---
        var mobCard = new NCard(L.T("atk.filterCard"), L.T("atk.filterCardSub"));
        mobCard.Header.Controls.Add(Check(L.T("atk.ignoreParty"), () => a.IgnorePartyMobs, v => a.IgnorePartyMobs = v));
        mobCard.Header.Controls.Add(Check(L.T("atk.ignoreUnique"), () => a.IgnoreUniques, v => a.IgnoreUniques = v));
        _nearbyMobList.DrawRow = DrawMobRow;
        mobCard.Add(_nearbyMobHeader);
        mobCard.Add(_nearbyMobList);

        // --- Skiller ---
        var skillCard = new NCard(L.T("atk.skillsCard"), L.T("atk.skillsCardSub"));
        skillCard.Header.Controls.Add(Lbl(L.T("atk.imbue")));
        skillCard.Header.Controls.Add(_imbueCombo);
        _imbueCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressAutoSave || _imbueCombo.SelectedItem is not ImbueChoice ic) return;
            a.ImbueSkillId = ic.Id;
            AutoSaveSettings();
            AppendLog(ic.Id == 0 ? L.T("log.imbueOff") : L.F("log.imbueSet", ic.Label));
        };
        skillCard.Add(FlowRow(
            Lbl(L.T("atk.afterDelay")),
            Number(() => a.AfterSkillDelayMs, 0, 2000, v => a.AfterSkillDelayMs = v, "ms"),
            new NLabel("").Fill(10),
            Check(L.T("atk.normalAttack"), () => a.UseNormalAttackWhenNoSkill, v => a.UseNormalAttackWhenNoSkill = v)));

        foreach (var lv in new[] { _learnedAttackList, _learnedBuffList, _attackSkillList, _buffSkillList })
            lv.DrawRow = (g, o, r, s) => DrawSkillRow(lv, g, o, r, s);

        // Saldırı sekmesi
        var useAtk = new NButton(L.T("atk.useSkill"), Glyphs.CheckCircle) { Compact = true };
        useAtk.Click += (_, _) => AddSkillFrom(_learnedAttackList, a.AttackSkillIds);
        var useAsBuff = new NButton(L.T("atk.useAsBuff"), null) { Compact = true };
        useAsBuff.Click += (_, _) => AddSkillFrom(_learnedAttackList, a.BuffSkillIds);
        var stopAtk = new NButton(L.T("atk.stopUsing"), null, ButtonKind.DangerOutline) { Compact = true };
        stopAtk.Click += (_, _) => StopUsingSkill(_learnedAttackList);
        _learnedAttackList.ItemActivated += (_, _) =>
        {
            if (_learnedAttackList.SelectedItem is not SkillChoice sc) return;
            if (IsSkillUsed(sc.Skill.Id)) StopUsingSkill(_learnedAttackList);
            else AddSkillFrom(_learnedAttackList, sc.Skill.IsBuff ? a.BuffSkillIds : a.AttackSkillIds);
        };
        var removeAttack = new NButton(L.T("atk.remove"), Glyphs.Remove) { Compact = true };
        removeAttack.Click += (_, _) => RemoveSkillFrom(_attackSkillList, a.AttackSkillIds);
        var up = new NButton("", Glyphs.ArrowUp) { IconOnly = true, Compact = true };
        up.Click += (_, _) => MoveAttackSkill(-1);
        var down = new NButton("", Glyphs.ArrowDown) { IconOnly = true, Compact = true };
        down.Click += (_, _) => MoveAttackSkill(+1);
        _attackSkillList.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSkillFrom(_attackSkillList, a.AttackSkillIds); };
        _attackSkillList.ItemActivated += (_, _) => RemoveSkillFrom(_attackSkillList, a.AttackSkillIds);

        var atkTab = new NRow { EqualHeight = false };
        atkTab.Controls.Add(ListColumn(SectionLabel(L.T("atk.learnedAttack")), _learnedAttackList, useAtk, useAsBuff, stopAtk).Weight(1.15f, 280));
        atkTab.Controls.Add(ListColumn(SectionLabel(L.T("atk.rotation")), _attackSkillList, removeAttack, up, down).Weight(1f, 260));

        // Buff sekmesi
        var useBuff = new NButton(L.T("atk.useSkill"), Glyphs.CheckCircle) { Compact = true };
        useBuff.Click += (_, _) => AddSkillFrom(_learnedBuffList, a.BuffSkillIds);
        var useAsAttack = new NButton(L.T("atk.useAsAttack"), null) { Compact = true };
        useAsAttack.Click += (_, _) => AddSkillFrom(_learnedBuffList, a.AttackSkillIds);
        var stopBuff = new NButton(L.T("atk.stopUsing"), null, ButtonKind.DangerOutline) { Compact = true };
        stopBuff.Click += (_, _) => StopUsingSkill(_learnedBuffList);
        _learnedBuffList.ItemActivated += (_, _) =>
        {
            if (_learnedBuffList.SelectedItem is not SkillChoice sc) return;
            if (IsSkillUsed(sc.Skill.Id)) StopUsingSkill(_learnedBuffList);
            else AddSkillFrom(_learnedBuffList, a.BuffSkillIds);
        };
        var removeBuff = new NButton(L.T("atk.remove"), Glyphs.Remove) { Compact = true };
        removeBuff.Click += (_, _) => RemoveSkillFrom(_buffSkillList, a.BuffSkillIds);
        _buffSkillList.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSkillFrom(_buffSkillList, a.BuffSkillIds); };
        _buffSkillList.ItemActivated += (_, _) => RemoveSkillFrom(_buffSkillList, a.BuffSkillIds);

        var buffTab = new NRow { EqualHeight = false };
        buffTab.Controls.Add(ListColumn(SectionLabel(L.T("atk.learnedBuff")), _learnedBuffList, useBuff, useAsAttack, stopBuff).Weight(1.15f, 280));
        buffTab.Controls.Add(ListColumn(SectionLabel(L.T("atk.buffsInUse")), _buffSkillList, removeBuff).Weight(1f, 260));

        _skillTabs = new NTabs();
        _skillTabs.AddTab(L.T("atk.tabAttack"), Glyphs.Attack, atkTab);
        _skillTabs.AddTab(L.T("atk.tabBuff"), Glyphs.Bolt, buffTab);
        skillCard.Add(_skillTabs);
        skillCard.Add(Hint(L.T("atk.skillsHint")));

        // --- Berserk ---
        var zerkCard = new NCard(L.T("atk.zerkCard"), L.T("atk.zerkCardSub"));
        var zerkRow = new NRow { Spacing = Theme.Px(12) };
        zerkRow.Controls.Add(ZerkBox(L.T("atk.zerkGeneral"), () => a.ZerkOnGeneral, v => a.ZerkOnGeneral = v).Weight(1, 170));
        zerkRow.Controls.Add(ZerkBox(L.T("atk.zerkGiant"), () => a.ZerkOnGiant, v => a.ZerkOnGiant = v).Weight(1, 170));
        zerkRow.Controls.Add(ZerkBox(L.T("atk.zerkParty"), () => a.ZerkOnPartyMob, v => a.ZerkOnPartyMob = v).Weight(1, 170));
        zerkRow.Controls.Add(ZerkBox(L.T("atk.zerkUnique"), () => a.ZerkOnUnique, v => a.ZerkOnUnique = v).Weight(1, 170));
        zerkCard.Add(zerkRow);

        page.Controls.Add(CardRow(areaCard.Weight(5, 300), mobCard.Weight(7, 320)));
        page.Controls.Add(skillCard);
        page.Controls.Add(zerkCard);
        SyncAreaUi();
        return page;
    }

    private Control ZerkBox(string label, Func<bool> getter, Action<bool> setter)
    {
        var seg = new NSegmented(new[] { L.T("common.yes"), L.T("common.no") }, new[] { Theme.Success, Theme.Error }, getter() ? 0 : 1);
        seg.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setter(seg.SelectedIndex == 0);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => seg.SelectedIndex = getter() ? 0 : 1);
        var box = new NBox();
        box.Add(FlowRow(new NLabel(label, Theme.LabelStrong).Fill(60), seg));
        return box;
    }

    private (float X, float Y) CenterWorld()
    {
        var c = _attack.Center;
        return c.IsValid ? c.ToWorld() : (0f, 0f);
    }

    private void SetCenterWorld(float x, float y)
    {
        var a = _settings.Attack;
        var pos = GamePackets.FromWorld(x, y, a.CenterZ);
        a.CenterXSector = pos.XSector;
        a.CenterYSector = pos.YSector;
        a.CenterX = pos.X;
        a.CenterY = pos.Y;
        UpdateAreaInfo();
    }

    private void SyncAreaUi()
    {
        bool prev = _suppressAutoSave;
        _suppressAutoSave = true;
        try
        {
            foreach (var s in _attackAreaSync) s();
        }
        finally
        {
            _suppressAutoSave = prev;
        }
        UpdateAreaInfo();
    }

    private void UpdateAreaInfo()
    {
        var c = _attack.Center;
        _areaInfo.Text = c.IsValid
            ? L.F("atk.centerInfo", c.XSector, c.YSector, $"{c.ToWorld().X:0}", $"{c.ToWorld().Y:0}", _settings.Attack.RadiusMeters)
            : L.T("atk.centerNotSet");
    }

    private enum MobKind { Normal, Party, Giant, Unique }

    private sealed record MobChoice(string Name, int Count, MobKind Kind)
    {
        public override string ToString() => $"{Name}  x{Count}";
    }

    private void DrawMobRow(Graphics g, object item, Rectangle row, RowState state)
    {
        var m = (MobChoice)item;
        int w = _nearbyMobList.Width;
        Theme.TextLeft(g, $"{m.Name}  x{m.Count}", Theme.Body, Theme.Mirror(new Rectangle(row.X + Theme.Px(12), row.Y, row.Width - Theme.Px(110), row.Height), w), Theme.OnSurface);
        if (m.Kind == MobKind.Normal) return;
        var (text, color) = m.Kind switch
        {
            MobKind.Unique => (L.T("mob.unique"), Theme.Error),
            MobKind.Giant => (L.T("mob.giant"), Theme.Warning),
            _ => (L.T("mob.party"), Theme.Info),
        };
        var sz = NPill.Measure(text, Theme.SmallStrong);
        var pr = Theme.Mirror(new Rectangle(row.Right - sz.Width - Theme.Px(10), row.Y + (row.Height - sz.Height) / 2, sz.Width, sz.Height), w);
        NPill.Draw(g, pr, text, color, Theme.SmallStrong);
    }

    private void RefreshNearbyMobs()
    {
        var mobs = _game.GetEntitiesSnapshot(e => e.IsMob && !e.IsDead);
        var groups = mobs.GroupBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new MobChoice(g.Key, g.Count(),
                g.Any(m => m.IsUnique) ? MobKind.Unique : g.Any(m => m.IsGiant) ? MobKind.Giant : g.Any(m => m.IsPartyMob) ? MobKind.Party : MobKind.Normal))
            .OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        _nearbyMobHeader.Text = L.F("atk.nearbyMobs", mobs.Count);
        var prevName = (_nearbyMobList.SelectedItem as MobChoice)?.Name;
        _nearbyMobList.SetItems(groups);
        if (prevName != null)
            _nearbyMobList.SelectedIndex = groups.FindIndex(g => g.Name.Equals(prevName, StringComparison.OrdinalIgnoreCase));
    }

    private sealed record SkillChoice(SkillInfo Skill, int Order = 0)
    {
        public override string ToString() => Order > 0 ? $"{Order}. {Skill.UiName}" : Skill.UiName;
    }

    private void DrawSkillRow(NListView list, Graphics g, object item, Rectangle row, RowState state)
    {
        var sc = (SkillChoice)item;
        bool learnedList = list == _learnedAttackList || list == _learnedBuffList;
        bool used = learnedList && IsSkillUsed(sc.Skill.Id);
        int w = list.Width;
        int x = row.X + Theme.Px(10);
        if (learnedList)
        {
            Theme.Glyph(g, used ? Glyphs.CheckCircle : Glyphs.Bolt, Theme.Mirror(new Rectangle(x, row.Y, Theme.Px(18), row.Height), w),
                used ? Theme.Success : Theme.Outline, Theme.IconSmall);
            x += Theme.Px(26);
        }
        Color fg = used ? Theme.OnSuccessContainer : Theme.OnSurface;
        var font = used ? Theme.LabelStrong : Theme.Body;
        string tag = "";
        Color tagColor = Theme.OnSurfaceVariant;
        if (learnedList)
        {
            if (_settings.Attack.AttackSkillIds.Contains(sc.Skill.Id)) { tag = L.T("skill.tagAttack"); tagColor = Theme.Primary; }
            else if (_settings.Attack.BuffSkillIds.Contains(sc.Skill.Id)) { tag = L.T("skill.tagBuff"); tagColor = Theme.Success; }
            else if (!sc.Skill.IsAttack && !sc.Skill.IsBuff) { tag = L.T("skill.tagOther"); tagColor = Theme.Outline; }
        }
        int tagW = tag.Length > 0 ? Theme.Measure(tag, Theme.SmallStrong).Width + Theme.Px(12) : 0;
        Theme.TextLeft(g, sc.ToString(), font, Theme.Mirror(new Rectangle(x, row.Y, row.Right - x - tagW - Theme.Px(6), row.Height), w), fg);
        if (tagW > 0)
            Theme.Text(g, tag, Theme.SmallStrong, Theme.Mirror(new Rectangle(row.Right - tagW - Theme.Px(6), row.Y, tagW, row.Height), w), tagColor,
                (Theme.Rtl ? TextFormatFlags.Left : TextFormatFlags.Right) | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }

    private SkillInfo DescribeSkill(uint id)
    {
        lock (_game.SkillsLock)
        {
            if (_game.LearnedSkills.TryGetValue(id, out var s)) return s;
        }
        if (_itemDb != null && _itemDb.TryGetSkill(id, out var db)) return db;
        return new SkillInfo(id, "SKILL_UNKNOWN", 1000, false, false, LocalizedName: L.T("skill.notLearned"));
    }

    private void RefreshSkillLists()
    {
        // Res ve el yakma (imbue) skilleri saldırı/buff listelerinde gösterilmez (Res yalnızca Parti & CMD > Otomatik Res).
        var learned = _game.GetLearnedSkillsSnapshot()
            .Where(s => !s.IsResSkill && !s.IsImbue)
            .ToList();
        var attack = learned.Where(s => !s.IsBuff)
            .OrderByDescending(s => s.IsAttack)
            .ThenBy(s => s.UiName, StringComparer.OrdinalIgnoreCase)
            .Select(s => new SkillChoice(s));
        var buffs = learned.Where(s => s.IsBuff)
            .OrderBy(s => s.UiName, StringComparer.OrdinalIgnoreCase)
            .Select(s => new SkillChoice(s));

        _learnedAttackList.SetItems(attack);
        _learnedBuffList.SetItems(buffs);
        RefreshImbueCombo();
        _buffSkillList.SetItems(_settings.Attack.BuffSkillIds.Select((id, i) => new SkillChoice(DescribeSkill(id), i + 1)));
        _attackSkillList.SetItems(_settings.Attack.AttackSkillIds.Select((id, i) => new SkillChoice(DescribeSkill(id), i + 1)));
        _skillTabs?.SetTitle(0, L.F("atk.tabAttackCount", L.T("atk.tabAttack"), _settings.Attack.AttackSkillIds.Count));
        _skillTabs?.SetTitle(1, L.F("atk.tabAttackCount", L.T("atk.tabBuff"), _settings.Attack.BuffSkillIds.Count));
    }

    private void RefreshImbueCombo()
    {
        if (_imbueCombo.DroppedDown) return;
        uint saved = _settings.Attack.ImbueSkillId;
        var items = new List<ImbueChoice> { new(0, L.T("atk.noImbue")) };
        items.AddRange(_game.GetLearnedSkillsSnapshot().Where(s => s.IsImbue).Select(s => new ImbueChoice(s.Id, s.UiName)));
        if (saved != 0 && items.All(i => i.Id != saved))
            items.Add(new ImbueChoice(saved, L.T("atk.imbueSavedMissing")));
        bool prev = _suppressAutoSave;
        _suppressAutoSave = true;
        try
        {
            _imbueCombo.SetItems(items, Math.Max(0, items.FindIndex(i => i.Id == saved)));
        }
        finally
        {
            _suppressAutoSave = prev;
        }
    }

    private bool IsSkillUsed(uint id) =>
        _settings.Attack.AttackSkillIds.Contains(id) || _settings.Attack.BuffSkillIds.Contains(id);

    private void AddSkillFrom(NListView source, List<uint> target)
    {
        if (source.SelectedItem is not SkillChoice sc) return;
        if (target.Contains(sc.Skill.Id)) return;
        _settings.Attack.BuffSkillIds.Remove(sc.Skill.Id);
        _settings.Attack.AttackSkillIds.Remove(sc.Skill.Id);
        target.Add(sc.Skill.Id);
        bool isBuff = ReferenceEquals(target, _settings.Attack.BuffSkillIds);
        AppendLog(L.F("log.skillAdded", sc.Skill.DisplayName, isBuff ? L.T("skill.tagBuff") : L.T("skill.tagAttack")));
        RefreshSkillLists();
        AutoSaveSettings();
    }

    private void StopUsingSkill(NListView source)
    {
        if (source.SelectedItem is not SkillChoice sc) return;
        _settings.Attack.BuffSkillIds.Remove(sc.Skill.Id);
        _settings.Attack.AttackSkillIds.Remove(sc.Skill.Id);
        RefreshSkillLists();
        AutoSaveSettings();
    }

    private void RemoveSkillFrom(NListView lb, List<uint> target)
    {
        if (lb.SelectedItem is not SkillChoice sc) return;
        target.Remove(sc.Skill.Id);
        RefreshSkillLists();
        AutoSaveSettings();
    }

    private void MoveAttackSkill(int delta)
    {
        var list = _settings.Attack.AttackSkillIds;
        int i = _attackSkillList.SelectedIndex;
        int j = i + delta;
        if (i < 0 || j < 0 || j >= list.Count) return;
        (list[i], list[j]) = (list[j], list[i]);
        RefreshSkillLists();
        _attackSkillList.SelectedIndex = j;
        _attackSkillList.EnsureVisible(j);
        AutoSaveSettings();
    }

    // =====================================================================
    // 4. Toplama Filtresi & Şehir Döngüsü
    // =====================================================================
    private Control BuildPickupPage()
    {
        var page = NewPage(L.T("pick.title"), L.T("pick.subtitle"));
        var pk = _settings.Pickup;

        var filterCard = new NCard(L.T("pick.filterCard"));
        filterCard.Header.Controls.Add(Check(L.T("pick.enabled"), () => pk.Enabled, v => pk.Enabled = v));
        filterCard.Add(FlowRow(Lbl(L.T("pick.range")), Number(() => pk.RangeMeters, 5, 200, v => pk.RangeMeters = v, "m")));

        filterCard.Add(SectionLabel(L.T("pick.sox")));
        filterCard.Add(FlowRow(
            Check(L.T("pick.sos"), () => pk.PickSealOfStar, v => pk.PickSealOfStar = v),
            Check(L.T("pick.som"), () => pk.PickSealOfMoon, v => pk.PickSealOfMoon = v),
            Check(L.T("pick.sun"), () => pk.PickSealOfSun, v => pk.PickSealOfSun = v)));

        filterCard.Add(SectionLabel(L.T("pick.degrees")));
        var degrees = new NFlow { SpacingX = Theme.Px(6) };
        for (int d = 1; d <= 13; d++)
        {
            int degree = d;
            degrees.Controls.Add(Chip(L.F("pick.degree", degree), () => pk.Degrees.Contains(degree), v =>
            {
                pk.Degrees.Remove(degree);
                if (v) pk.Degrees.Add(degree);
                pk.Degrees.Sort();
            }));
        }
        filterCard.Add(degrees);

        filterCard.Add(SectionLabel(L.T("pick.categories")));
        filterCard.Add(FlowRow(
            Check(L.T("pick.tablets"), () => pk.PickTablets, v => pk.PickTablets = v),
            Check(L.T("pick.elixirs"), () => pk.PickElixirs, v => pk.PickElixirs = v),
            Check(L.T("pick.gold"), () => pk.PickGold, v => pk.PickGold = v),
            Check(L.T("pick.ammo"), () => pk.PickAmmo, v => pk.PickAmmo = v),
            Check(L.T("pick.quest"), () => pk.PickQuestItems, v => pk.PickQuestItems = v),
            Check(L.T("pick.potions"), () => pk.PickPotions, v => pk.PickPotions = v)));

        var methodCard = new NCard(L.T("pick.methodCard"));
        methodCard.Add(FlowRow(
            Check(L.T("pick.itemsPet"), () => pk.ItemsWithPet, v => pk.ItemsWithPet = v),
            Check(L.T("pick.goldPet"), () => pk.GoldWithPet, v => pk.GoldWithPet = v),
            Check(L.T("pick.character"), () => pk.PickWithCharacter, v => pk.PickWithCharacter = v)));

        var townCard = new NCard(L.T("pick.townCard"), L.T("pick.townCardSub"));
        var full = new NBox();
        full.Add(FlowRow(Check(L.T("pick.townFull"), () => pk.TownWhenInventoryFull, v => pk.TownWhenInventoryFull = v).Fill(240),
            Lbl(L.T("pick.freeSlots")), Number(() => pk.FreeSlotThreshold, 0, 50, v => pk.FreeSlotThreshold = v)));
        var broken = new NBox();
        broken.Add(FlowRow(Check(L.T("pick.townBroken"), () => pk.TownWhenWeaponBroken, v => pk.TownWhenWeaponBroken = v).Fill(240),
            Lbl(L.T("pick.durability")), Number(() => pk.DurabilityThreshold, 0, 500, v => pk.DurabilityThreshold = v)));
        townCard.Add(full);
        townCard.Add(broken);
        townCard.Add(FlowRow(
            Check(L.T("pick.storeBank"), () => pk.StoreToBank, v => pk.StoreToBank = v),
            Check(L.T("pick.repair"), () => pk.RepairInTown, v => pk.RepairInTown = v)));
        townCard.Add(Hint(L.T("pick.townHint")));

        page.Controls.Add(filterCard);
        page.Controls.Add(methodCard);
        page.Controls.Add(townCard);
        return page;
    }
}

/// <summary>Panel sayfasındaki istatistik kutucuğu: etiket + ikon, büyük değer, alt bilgi.</summary>
internal sealed class NStatTile : NPanel
{
    private readonly string _glyph;
    private readonly Color _accent;
    private string _label = "", _value = "-", _sub = "";

    public NStatTile(string glyph, Color accent)
    {
        _glyph = glyph;
        _accent = accent;
        BackColor = Theme.Surface;
        Lay.Weight(this, 1, 200);
    }

    public string Label { get => _label; set { if (_label != value) { _label = value; Invalidate(); } } }
    public string Value { get => _value; set { if (_value != value) { _value = value; Invalidate(); } } }
    public string Sub { get => _sub; set { if (_sub != value) { _sub = value; Invalidate(); } } }

    public override Size GetPreferredSize(Size proposedSize) =>
        new(proposedSize.Width > 0 ? proposedSize.Width : Width, Theme.Px(108));

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using (var b = new SolidBrush(Parent?.BackColor ?? Theme.Background))
            e.Graphics.FillRectangle(b, ClientRectangle);
        Theme.FillRound(e.Graphics, new Rectangle(0, 0, Width, Height), Theme.Px(Theme.RadiusCard), Theme.Surface, Theme.OutlineVariant);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int pad = Theme.Px(16);
        int y = pad;
        int lh = Theme.Measure(_label, Theme.Label).Height;
        Theme.TextLeft(g, _label, Theme.Label, Theme.Mirror(new Rectangle(pad, y, Width - 2 * pad - Theme.Px(24), lh), Width), Theme.OnSurfaceVariant);
        Theme.Glyph(g, _glyph, Theme.Mirror(new Rectangle(Width - pad - Theme.Px(20), y - Theme.Px(1), Theme.Px(20), lh + Theme.Px(2)), Width), _accent);
        y += lh + Theme.Px(8);
        int vh = Theme.Measure(_value, Theme.TileValue).Height;
        Theme.TextLeft(g, _value, Theme.TileValue, Theme.Mirror(new Rectangle(pad, y, Width - 2 * pad, vh), Width), Theme.OnSurface);
        int sh = Theme.Measure(_sub, Theme.Small).Height;
        Theme.TextLeft(g, _sub, Theme.Small, Theme.Mirror(new Rectangle(pad, Height - pad - sh, Width - 2 * pad, sh), Width), Theme.OnSurfaceVariant);
    }
}
