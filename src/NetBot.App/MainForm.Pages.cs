using NetBot.Core.Config;
using NetBot.Core.Game;
using NetBot.Core.Launch;

namespace NetBot.App;

public sealed partial class MainForm
{
    private const int CardWidth = 832;
    private const string SoundFilter = "Ses Dosyaları (*.wav;*.mp3)|*.wav;*.mp3|WAV|*.wav|MP3|*.mp3|Tüm Dosyalar|*.*";

    // ---- İstatistikler ----
    private readonly Label _statNick = StatValue();
    private readonly Label _statLevel = StatValue();
    private readonly Label _statSp = StatValue();
    private readonly Label _statGold = StatValue();
    private readonly Label _statPos = StatValue();
    private readonly Label _statKills = StatValue();
    private readonly Label _statUptime = StatValue();
    private readonly Label _statClientUptime = StatValue();
    private readonly Label _statInGame = StatValue();
    private readonly Label _statBotState = StatValue();
    private readonly Label _statConnection = StatValue();
    private readonly Label _badStatusLabel = StatValue();
    private readonly SroBar _hpBar = new() { Width = 520, Height = 24, FillColor = DarkTheme.HpFill, OverlayText = "HP: -", Margin = new Padding(4, 4, 4, 4) };
    private readonly SroBar _mpBar = new() { Width = 520, Height = 24, FillColor = DarkTheme.MpFill, OverlayText = "MP: -", Margin = new Padding(4, 4, 4, 4) };
    private readonly SroBar _zerkBar = new() { Width = 520, Height = 24, FillColor = Color.FromArgb(0xD9, 0x8A, 0x1E), OverlayText = "Berserk: 0 / 5", Margin = new Padding(4, 4, 4, 4) };

    // ---- Bağlantı ----
    private readonly TextBox _clientPath = new() { Width = 420 };
    private readonly TextBox _clientArgs = new() { Width = 110 };
    private readonly TextBox _gatewayHost = new() { Width = 150 };
    private readonly TextBox _gatewayDomain = new() { Width = 240 };
    private readonly TextBox _portProxyListen = new() { Width = 125 };
    private readonly SroButton _startButton = new() { Text = "Giriş Yap (Client Başlat)", AutoSize = true, AccentIndicator = DarkTheme.TabActiveTop };
    private readonly Label _status = new() { AutoSize = true, Text = "Durum: Bekliyor", Font = DarkTheme.BoldFont, Margin = new Padding(8, 7, 0, 0) };

    // ---- Koruma ----
    private readonly Label _protectionInventory = new() { AutoSize = true, ForeColor = DarkTheme.Muted, Text = "Envanter: Henüz yüklenmedi" };
    private readonly ComboBox _hpPotCombo = PotCombo();
    private readonly ComboBox _mpPotCombo = PotCombo();
    private readonly ComboBox _vigorPotCombo = PotCombo();

    // ---- Kasılma & Saldırı ----
    private readonly ListBox _nearbyMobList = new() { Width = 250, Height = 160 };
    private readonly ListBox _targetMobList = new() { Width = 250, Height = 160 };
    private readonly TextBox _mobNameInput = new() { Width = 170 };
    private readonly Label _nearbyMobHeader = Header("Çevredeki Moblar (0)");
    private readonly Label _areaInfo = new() { AutoSize = true, ForeColor = DarkTheme.Muted, Text = "Merkez: ayarlanmadı (karakterin bulunduğu yer kullanılır)" };
    private readonly ListBox _learnedSkillList = new() { Width = 420, Height = 220 };
    private readonly ListBox _buffSkillList = new() { Width = 300, Height = 130 };
    private readonly ListBox _attackSkillList = new() { Width = 300, Height = 130 };
    private readonly List<Action> _attackAreaSync = new();
    private readonly ComboBox _imbueCombo = new() { Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };

    private sealed record ImbueChoice(uint Id, string Label)
    {
        public override string ToString() => Label;
    }

    // ---- Ses & Uyarılar / GM ----
    private readonly TextBox _gmWhitelistBox = new() { Width = 330 };
    private readonly ListBox _gmWatchList = new() { Width = 230, Height = 110 };
    private readonly TextBox _gmWatchInput = new() { Width = 160 };

    // ---- Parti & CMD ----
    private readonly Label _partyNearbyHeader = Header("Çevredeki Oyuncular (0)");
    private readonly ListBox _nearbyPlayersList = new() { Width = 250, Height = 180 };
    private readonly ListBox _partyCmdList = new() { Width = 250, Height = 180 };
    private readonly ListBox _commandersList = new() { Width = 250, Height = 180 };
    private readonly TextBox _commanderInput = new() { Width = 200 };
    private readonly ComboBox _resSkillCombo = new() { Width = 420, DropDownStyle = ComboBoxStyle.DropDownList };

    // ---- Target Support ----
    private readonly Label _targetNearbyHeader = Header("Çevredeki Oyuncular (0)");
    private readonly ListBox _partyList = new() { Width = 245, Height = 175 };
    private readonly ListBox _targetNearbyList = new() { Width = 245, Height = 175 };
    private readonly TextBox _targetMasterInput = new() { Width = 200 };
    private readonly Label _primaryLabel = new() { AutoSize = true };
    private readonly Label _backupLabel = new() { AutoSize = true };
    private readonly Label _activeMasterLabel = new() { AutoSize = true, Font = DarkTheme.BoldFont, ForeColor = DarkTheme.Muted, Text = "Aktif Master: - (Bekliyor)" };
    private readonly Label _lastTargetLabel = new() { AutoSize = true, Text = "Son Hedef: -" };
    private readonly Label _hotkeyStatusLabel = new() { AutoSize = true, ForeColor = DarkTheme.TabActiveTop, Font = DarkTheme.BoldFont, Text = "Kısayol: Yok (Sürekli Otomatik)" };
    private readonly TextBox _hotkeyBox = new() { Width = 155, ReadOnly = true, TextAlign = HorizontalAlignment.Center, Cursor = Cursors.Hand };
    private readonly ComboBox _hotkeyModeCombo = new() { Width = 175, DropDownStyle = ComboBoxStyle.DropDownList };
    private SroCheckBox? _targetSupportEnabledCheck;

    private static Label StatValue() => new() { AutoSize = true, Text = "-", Font = DarkTheme.BoldFont, ForeColor = DarkTheme.Text, Margin = new Padding(4, 6, 12, 0) };
    private static Label Header(string text) => new() { Text = text, AutoSize = true, ForeColor = DarkTheme.GoldTitle, Font = DarkTheme.BoldFont };
    private static ComboBox PotCombo() => new() { Width = 300, DropDownStyle = ComboBoxStyle.DropDownList };

    // =====================================================================
    // 1. İstatistikler & Durum
    // =====================================================================
    private Control BuildStatsPage()
    {
        var page = NewPage();

        var box = Card("Karakter Durumu (Canlı)", CardWidth, 330);
        var flow = NewCardFlow();
        var grid = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 4,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 2, 0, 6),
        };
        void AddStat(string label, Label value, int col, int row)
        {
            grid.Controls.Add(Lbl(label), col * 2, row);
            grid.Controls.Add(value, col * 2 + 1, row);
        }
        AddStat("Karakter:", _statNick, 0, 0);
        AddStat("Seviye:", _statLevel, 1, 0);
        AddStat("SP:", _statSp, 0, 1);
        AddStat("Altın:", _statGold, 1, 1);
        AddStat("Öldürülen Mob:", _statKills, 0, 2);
        AddStat("Bottaki Süre:", _statUptime, 1, 2);
        AddStat("Bot Durumu:", _statBotState, 0, 3);
        AddStat("Bağlantı:", _statConnection, 1, 3);
        AddStat("Client Açık Süre:", _statClientUptime, 0, 4);
        AddStat("Oyunda Geçen Süre:", _statInGame, 1, 4);
        AddStat("Durum Efekti:", _badStatusLabel, 0, 5);
        flow.Controls.Add(grid);
        flow.Controls.Add(StripRow(Lbl("Pozisyon:"), _statPos));
        flow.Controls.Add(_hpBar);
        flow.Controls.Add(_mpBar);
        flow.Controls.Add(_zerkBar);
        box.ContentPanel.Controls.Add(flow);

        var resetKills = new SroButton { Text = "Sayaçları Sıfırla", AutoSize = true };
        resetKills.Click += (_, _) => { _game.KilledMobCount = 0; RefreshCharacter(); };

        page.Controls.Add(box);
        page.Controls.Add(Row(resetKills));
        return page;
    }

    // =====================================================================
    // 2. Silkroad Bağlantısı
    // =====================================================================
    private Control BuildConnectionPage()
    {
        var page = NewPage();
        var l = _settings.Login;

        _clientPath.Text = l.ClientPath;
        _clientPath.TextChanged += (_, _) => { l.ClientPath = _clientPath.Text.Trim(); AutoSaveSettings(); };
        var browse = new SroButton { Text = "Seç...", AutoSize = true };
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

        var box = Card("Silkroad Bağlantısı (Client & Proxy)", CardWidth, 300);
        var cf = NewCardFlow();
        cf.Controls.Add(StripRow(Lbl("Client Yolu:"), _clientPath, browse));
        cf.Controls.Add(StripRow(
            Lbl("Gateway IP:"), _gatewayHost,
            Lbl("Port:"), Number(() => l.GatewayPort, 1, 65535, v => l.GatewayPort = v),
            Lbl("Argüman:"), _clientArgs));
        cf.Controls.Add(StripRow(
            Lbl("Domain:"), _gatewayDomain,
            Check("hosts yönlendir", () => l.UseHostsRedirect, v => l.UseHostsRedirect = v)));
        cf.Controls.Add(StripRow(
            Check("netsh portproxy", () => l.UsePortProxy, v => l.UsePortProxy = v),
            Lbl("Listen IP:"), _portProxyListen));
        cf.Controls.Add(StripRow(
            Check("İsteğe bağlı port izleme (SYN/TCP)", () => l.MonitorClientPorts, v => l.MonitorClientPorts = v),
            Check("Oyundan çıkınca takılı kalan client'ı otomatik kapat", () => l.AutoCloseClientOnExit, v => l.AutoCloseClientOnExit = v)));
        cf.Controls.Add(Row(_startButton, _status));
        box.ContentPanel.Controls.Add(cf);

        page.Controls.Add(box);
        return page;
    }

    // =====================================================================
    // 3. Koruma
    // =====================================================================
    private Control BuildProtectionPage()
    {
        var page = NewPage();
        var p = _settings.Protection;

        WirePotCombo(_hpPotCombo, v => p.HpPotionItemId = v);
        WirePotCombo(_mpPotCombo, v => p.MpPotionItemId = v);
        WirePotCombo(_vigorPotCombo, v => p.VigorPotionItemId = v);

        var potBox = Card("Otomatik Pot (Envanterdeki Gerçek Potlardan Seçim)", CardWidth, 250);
        var pf = NewCardFlow();
        pf.Controls.Add(StripRow(
            Check("HP pot kullan, HP % altında:", () => p.UseHpPotion, v => p.UseHpPotion = v),
            Number(() => p.HpPotionPercent, 1, 99, v => p.HpPotionPercent = v),
            Lbl("Pot:"), _hpPotCombo));
        pf.Controls.Add(StripRow(
            Check("MP pot kullan, MP % altında:", () => p.UseMpPotion, v => p.UseMpPotion = v),
            Number(() => p.MpPotionPercent, 1, 99, v => p.MpPotionPercent = v),
            Lbl("Pot:"), _mpPotCombo));
        pf.Controls.Add(StripRow(
            Check("Vigor kullan", () => p.UseVigorPotion, v => p.UseVigorPotion = v),
            Lbl("Vigor:"), _vigorPotCombo));
        pf.Controls.Add(StripRow(
            Lbl("      "),
            Check("HP için kullan, HP % altında:", () => p.VigorForHp, v => p.VigorForHp = v),
            Number(() => p.VigorHpPercent, 1, 99, v => p.VigorHpPercent = v),
            Check("MP için kullan, MP % altında:", () => p.VigorForMp, v => p.VigorForMp = v),
            Number(() => p.VigorMpPercent, 1, 99, v => p.VigorMpPercent = v)));
        var refreshInv = new SroButton { Text = "Envanteri Yenile", AutoSize = true };
        refreshInv.Click += (_, _) => { RefreshPotCombos(); RefreshProtectionInventory(); };
        pf.Controls.Add(Row(_protectionInventory, refreshInv));
        potBox.ContentPanel.Controls.Add(pf);

        var pillBox = Card("Pill & Gecikme (mBot)", CardWidth, 150);
        var lf = NewCardFlow();
        lf.Controls.Add(StripRow(
            Check("Universal pill kullan", () => p.UseUniversalPill, v => p.UseUniversalPill = v),
            Check("Purification pill kullan", () => p.UsePurificationPill, v => p.UsePurificationPill = v)));
        lf.Controls.Add(StripRow(
            Lbl("Pot bekleme süresi (ms):"), Number(() => p.PotionCooldownMs, 100, 10000, v => p.PotionCooldownMs = v),
            Lbl("Gecikme (ms):"), Number(() => p.UseDelayMs, 0, 5000, v => p.UseDelayMs = v),
            Lbl("+ Rastgele sapma (ms):"), Number(() => p.UseDelayJitterMs, 0, 2000, v => p.UseDelayJitterMs = v)));
        pillBox.ContentPanel.Controls.Add(lf);

        page.Controls.Add(potBox);
        page.Controls.Add(pillBox);
        return page;
    }

    private sealed record PotChoice(uint RefItemId, string Label)
    {
        public override string ToString() => Label;
    }

    private void WirePotCombo(ComboBox combo, Action<uint> setter)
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

    private void FillPotCombo(ComboBox combo, ConsumableKind kind, uint savedId)
    {
        if (combo.DroppedDown) return;
        var groups = _game.GetConsumableGroups(kind);
        var autoItem = _game.FindConsumable(kind);
        string autoLabel = autoItem?.Info != null
            ? $"Otomatik → {autoItem.Info.DisplayName} (slot {autoItem.Slot})"
            : "(Otomatik - çantada uygun pot yok)";
        var items = new List<PotChoice> { new(0, autoLabel) };
        foreach (var (info, total) in groups)
            items.Add(new PotChoice(info.Id, $"{info.DisplayName}  x{total}"));
        if (savedId != 0 && items.All(i => i.RefItemId != savedId))
            items.Add(new PotChoice(savedId, $"(Kayıtlı #{savedId} - çantada yok)"));

        bool prev = _suppressAutoSave;
        _suppressAutoSave = true;
        try
        {
            combo.BeginUpdate();
            combo.Items.Clear();
            foreach (var i in items) combo.Items.Add(i);
            combo.SelectedIndex = Math.Max(0, items.FindIndex(i => i.RefItemId == savedId));
            combo.EndUpdate();
        }
        finally
        {
            _suppressAutoSave = prev;
        }
    }

    private void RefreshProtectionInventory()
    {
        int hp = _game.CountConsumableSlots(ConsumableKind.HpPotion);
        int mp = _game.CountConsumableSlots(ConsumableKind.MpPotion);
        int vigor = _game.CountConsumableSlots(ConsumableKind.VigorPotion);
        int uni = _game.CountConsumableSlots(ConsumableKind.UniversalPill);
        int puri = _game.CountConsumableSlots(ConsumableKind.PurificationPill);
        int ret = _game.CountConsumableSlots(ConsumableKind.ReturnScroll);
        int free = _game.FreeBagSlots();
        string freeText = free == int.MaxValue ? "-" : free.ToString();
        _protectionInventory.Text = $"Envanter (slot): HP:{hp} | MP:{mp} | Vigor:{vigor} | Uni:{uni} | Puri:{puri} | Return:{ret} | Boş: {freeText}";
    }

    // =====================================================================
    // 4. Kasılma & Saldırı
    // =====================================================================
    private Control BuildAttackPage()
    {
        var page = NewPage();
        var a = _settings.Attack;

        // --- Kasılma alanı ---
        var areaBox = Card("Kasılma Alanı", CardWidth, 135);
        var af = NewCardFlow();
        var xNum = Number(() => (int)CenterWorld().X, -200000, 200000, v => SetCenterWorld(v, CenterWorld().Y));
        var yNum = Number(() => (int)CenterWorld().Y, -200000, 200000, v => SetCenterWorld(CenterWorld().X, v));
        xNum.Width = yNum.Width = 90;
        _attackAreaSync.Add(() => { xNum.Value = Math.Clamp((int)CenterWorld().X, -200000, 200000); yNum.Value = Math.Clamp((int)CenterWorld().Y, -200000, 200000); });
        var getPos = new SroButton { Text = "Mevcut Konumu Al", AutoSize = true, AccentIndicator = DarkTheme.TabActiveTop };
        getPos.Click += (_, _) =>
        {
            var pos = _game.Me.Position;
            if (!pos.IsValid)
            {
                AppendLog("[Saldırı] Konum henüz bilinmiyor: oyunda karakteri bir adım yürütüp tekrar deneyin.");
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
            AppendLog($"[Saldırı] Kasılma merkezi ayarlandı: X {w.X:0}, Y {w.Y:0}");
        };
        var clearArea = new SroButton { Text = "Merkezi Temizle", AutoSize = true };
        clearArea.Click += (_, _) =>
        {
            a.CenterXSector = a.CenterYSector = 0;
            a.CenterX = a.CenterY = a.CenterZ = 0;
            SyncAreaUi();
            AutoSaveSettings();
        };
        af.Controls.Add(StripRow(
            Check("Saldırı modülü aktif", () => a.Enabled, v => a.Enabled = v),
            Lbl("Merkez X:"), xNum, Lbl("Y:"), yNum,
            Lbl("Yarıçap (m):"), Number(() => a.RadiusMeters, 5, 500, v => a.RadiusMeters = v)));
        af.Controls.Add(StripRow(getPos, clearArea,
            Check("Hedef yokken merkeze dön", () => a.ReturnToCenterWhenIdle, v => a.ReturnToCenterWhenIdle = v)));
        af.Controls.Add(_areaInfo);
        areaBox.ContentPanel.Controls.Add(af);

        // --- Hedef filtreleri (isim seçimi yok: alandaki tüm moblara vurulur) ---
        var mobBox = Card("Hedef Filtreleri (Alandaki tüm moblara vurulur)", CardWidth, 250);
        var mf = NewCardFlow();
        mf.Controls.Add(StripRow(
            Check("Party Moblarına Vurma", () => a.IgnorePartyMobs, v => a.IgnorePartyMobs = v),
            Check("Unique'lere Vurma", () => a.IgnoreUniques, v => a.IgnoreUniques = v)));
        mf.Controls.Add(Column(_nearbyMobHeader, _nearbyMobList));
        mobBox.ContentPanel.Controls.Add(mf);

        // --- Skiller ---
        var skillBox = Card("Skill Rotasyonu (Buff'lar süresi bitince yenilenir)", CardWidth, 300);
        var sf = NewCardFlow();
        var useSkill = new SroButton { Text = "Bu Skili Kullan", AutoSize = true, AccentIndicator = DarkTheme.Success };
        useSkill.Click += (_, _) =>
        {
            if (_learnedSkillList.SelectedItem is SkillChoice sc)
                AddSkillTo(sc.Skill.IsBuff ? a.BuffSkillIds : a.AttackSkillIds);
        };
        var useAsBuff = new SroButton { Text = "Buff Olarak Kullan", AutoSize = true };
        useAsBuff.Click += (_, _) => AddSkillTo(a.BuffSkillIds);
        var stopUsing = new SroButton { Text = "Kullanmayı Bırak", AutoSize = true, AccentIndicator = DarkTheme.Danger };
        stopUsing.Click += (_, _) =>
        {
            if (_learnedSkillList.SelectedItem is not SkillChoice sc) return;
            a.BuffSkillIds.Remove(sc.Skill.Id);
            a.AttackSkillIds.Remove(sc.Skill.Id);
            RefreshSkillLists();
            AutoSaveSettings();
        };
        _learnedSkillList.DoubleClick += (_, _) =>
        {
            if (_learnedSkillList.SelectedItem is not SkillChoice sc) return;
            if (IsSkillUsed(sc.Skill.Id)) stopUsing.PerformClick();
            else useSkill.PerformClick();
        };
        _learnedSkillList.DrawMode = DrawMode.OwnerDrawFixed;
        _learnedSkillList.ItemHeight = 18;
        _learnedSkillList.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= _learnedSkillList.Items.Count) return;
            var item = (SkillChoice)_learnedSkillList.Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            bool used = IsSkillUsed(item.Skill.Id);
            using (var bg = new SolidBrush(selected ? DarkTheme.AccentDark : DarkTheme.Input))
                e.Graphics.FillRectangle(bg, e.Bounds);
            var color = used ? DarkTheme.Success : DarkTheme.Text;
            var font = used ? DarkTheme.BoldFont : DarkTheme.UiFont;
            TextRenderer.DrawText(e.Graphics, (used ? "✔ " : "   ") + item, font, e.Bounds, color,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };

        var removeBuff = new SroButton { Text = "Çıkar", AutoSize = true };
        removeBuff.Click += (_, _) => RemoveSkillFrom(_buffSkillList, a.BuffSkillIds);
        var removeAttack = new SroButton { Text = "Çıkar", AutoSize = true };
        removeAttack.Click += (_, _) => RemoveSkillFrom(_attackSkillList, a.AttackSkillIds);
        var up = new SroButton { Text = "▲", AutoSize = true };
        up.Click += (_, _) => MoveAttackSkill(-1);
        var down = new SroButton { Text = "▼", AutoSize = true };
        down.Click += (_, _) => MoveAttackSkill(+1);
        _buffSkillList.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSkillFrom(_buffSkillList, a.BuffSkillIds); };
        _attackSkillList.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSkillFrom(_attackSkillList, a.AttackSkillIds); };

        var skillButtons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, BackColor = Color.Transparent, Margin = new Padding(0, 30, 8, 0) };
        skillButtons.Controls.Add(useSkill);
        skillButtons.Controls.Add(useAsBuff);
        skillButtons.Controls.Add(stopUsing);

        var buffCol = Column("Buff Skilleri:", _buffSkillList);
        buffCol.Controls.Add(removeBuff);
        var atkCol = Column("Saldırı Skilleri (sırayla):", _attackSkillList);
        atkCol.Controls.Add(Row(removeAttack, up, down));

        sf.Controls.Add(Row(Column("Karakterin Açık Skilleri (yeşil = kullanılıyor):", _learnedSkillList), skillButtons));
        sf.Controls.Add(Row(buffCol, atkCol));
        _imbueCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressAutoSave || _imbueCombo.SelectedItem is not ImbueChoice ic) return;
            a.ImbueSkillId = ic.Id;
            AutoSaveSettings();
            AppendLog(ic.Id == 0 ? "[Saldırı] El yakma kapatıldı." : $"[Saldırı] El yakma skili: {ic.Label}");
        };
        sf.Controls.Add(StripRow(Lbl("El Yakma (Imbue):"), _imbueCombo));
        skillBox.ContentPanel.Controls.Add(sf);

        var skillOpts = Card("Saldırı Ayarları & Berserk (Zerk) Kullanımı", CardWidth, 205);
        var of = NewCardFlow();
        of.Controls.Add(StripRow(
            Lbl("Skill sonrası ek bekleme (ms, 0 = yok):"), Number(() => a.AfterSkillDelayMs, 0, 2000, v => a.AfterSkillDelayMs = v),
            Check("Skill hazır değilse normal vuruş", () => a.UseNormalAttackWhenNoSkill, v => a.UseNormalAttackWhenNoSkill = v)));
        of.Controls.Add(ZerkRow("Genel Mob", () => a.ZerkOnGeneral, v => a.ZerkOnGeneral = v));
        of.Controls.Add(ZerkRow("Giant", () => a.ZerkOnGiant, v => a.ZerkOnGiant = v));
        of.Controls.Add(ZerkRow("Party Mob", () => a.ZerkOnPartyMob, v => a.ZerkOnPartyMob = v));
        of.Controls.Add(ZerkRow("Unique", () => a.ZerkOnUnique, v => a.ZerkOnUnique = v));
        skillOpts.ContentPanel.Controls.Add(of);

        page.Controls.Add(areaBox);
        page.Controls.Add(mobBox);
        page.Controls.Add(skillBox);
        page.Controls.Add(skillOpts);
        SyncAreaUi();
        return page;
    }

    private Control ZerkRow(string label, Func<bool> getter, Action<bool> setter)
    {
        var yes = new SroRadio { Text = "Evet", Checked = getter(), ForeColor = DarkTheme.Success };
        var no = new SroRadio { Text = "Hayır", Checked = !getter(), ForeColor = DarkTheme.Danger };
        void Emphasize()
        {
            yes.Font = yes.Checked ? DarkTheme.BoldFont : DarkTheme.UiFont;
            no.Font = no.Checked ? DarkTheme.BoldFont : DarkTheme.UiFont;
        }
        Emphasize();
        yes.CheckedChanged += (_, _) => Emphasize();
        no.CheckedChanged += (_, _) => Emphasize();
        yes.CheckedChanged += (_, _) =>
        {
            if (_suppressAutoSave || !yes.Checked) return;
            setter(true);
            AutoSaveSettings();
        };
        no.CheckedChanged += (_, _) =>
        {
            if (_suppressAutoSave || !no.Checked) return;
            setter(false);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => { yes.Checked = getter(); no.Checked = !getter(); });
        var name = Lbl($"Berserk → {label}:");
        name.Width = 150;
        name.AutoSize = false;
        name.Font = DarkTheme.BoldFont;
        name.ForeColor = Color.FromArgb(0xFF, 0x9A, 0x2E);
        return StripRow(name, yes, no);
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
            ? $"Merkez: Bölge {c.XSector},{c.YSector}  (X {c.ToWorld().X:0}, Y {c.ToWorld().Y:0}) — yarıçap {_settings.Attack.RadiusMeters} m"
            : "Merkez: ayarlanmadı (alan sınırı yok, karakterin çevresi)";
    }

    private sealed record MobChoice(string Name, int Count, bool HasSpecial)
    {
        public override string ToString() => $"{Name}  (x{Count}){(HasSpecial ? " ★" : "")}";
    }

    private void RefreshNearbyMobs()
    {
        var mobs = _game.GetEntitiesSnapshot(e => e.IsMob && !e.IsDead);
        var groups = mobs.GroupBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new MobChoice(g.Key, g.Count(), g.Any(m => m.IsUnique || m.IsGiant || m.IsPartyMob)))
            .OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        _nearbyMobHeader.Text = $"Çevredeki Moblar ({mobs.Count})";

        string? selected = (_nearbyMobList.SelectedItem as MobChoice)?.Name;
        _nearbyMobList.BeginUpdate();
        try
        {
            _nearbyMobList.Items.Clear();
            foreach (var g in groups) _nearbyMobList.Items.Add(g);
            if (selected != null)
            {
                int idx = groups.FindIndex(g => g.Name.Equals(selected, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) _nearbyMobList.SelectedIndex = idx;
            }
        }
        finally
        {
            _nearbyMobList.EndUpdate();
        }
    }

    private void AddTargetMob(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        string trimmed = name.Trim();
        var list = _settings.Attack.TargetMobNames;
        if (list.Any(n => n.Equals(trimmed, StringComparison.OrdinalIgnoreCase))) return;
        list.Add(trimmed);
        RefreshTargetMobList();
        AutoSaveSettings();
        AppendLog($"[Saldırı] Hedef mob listesine eklendi: {trimmed} (tüm varyantlar)");
        _mobNameInput.Text = "";
    }

    private void RemoveSelectedTargetMob()
    {
        if (_targetMobList.SelectedItem is not string sel) return;
        _settings.Attack.TargetMobNames.RemoveAll(n => n.Equals(sel, StringComparison.OrdinalIgnoreCase));
        RefreshTargetMobList();
        AutoSaveSettings();
        AppendLog($"[Saldırı] Hedef mob listesinden çıkarıldı: {sel}");
    }

    private void RefreshTargetMobList()
    {
        _targetMobList.BeginUpdate();
        try
        {
            _targetMobList.Items.Clear();
            foreach (var n in _settings.Attack.TargetMobNames) _targetMobList.Items.Add(n);
        }
        finally
        {
            _targetMobList.EndUpdate();
        }
    }

    private sealed record SkillChoice(SkillInfo Skill)
    {
        public override string ToString()
        {
            string tag = Skill.IsBuff ? "[Buff] " : Skill.IsAttack ? "[Saldırı] " : Skill.IsResSkill ? "[Res] " : "";
            return tag + Skill.DisplayName;
        }
    }

    private SkillInfo DescribeSkill(uint id)
    {
        lock (_game.SkillsLock)
        {
            if (_game.LearnedSkills.TryGetValue(id, out var s)) return s;
        }
        if (_itemDb != null && _itemDb.TryGetSkill(id, out var db)) return db;
        return new SkillInfo(id, $"SKILL_{id}", 1000, false, false, LocalizedName: $"Skill #{id} (açık değil)");
    }

    private void RefreshSkillLists()
    {
        var learned = _game.GetLearnedSkillsSnapshot()
            .Where(s => !s.IsResSkill && !s.IsImbue)
            .OrderByDescending(s => s.IsAttack)
            .ThenByDescending(s => s.IsBuff)
            .ThenBy(s => s.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        void Fill(ListBox lb, IEnumerable<SkillChoice> items)
        {
            int sel = lb.SelectedIndex;
            lb.BeginUpdate();
            try
            {
                lb.Items.Clear();
                foreach (var i in items) lb.Items.Add(i);
                if (sel >= 0 && sel < lb.Items.Count) lb.SelectedIndex = sel;
            }
            finally
            {
                lb.EndUpdate();
            }
        }

        Fill(_learnedSkillList, learned.Select(s => new SkillChoice(s)));
        RefreshImbueCombo();
        Fill(_buffSkillList, _settings.Attack.BuffSkillIds.Select(id => new SkillChoice(DescribeSkill(id))));
        Fill(_attackSkillList, _settings.Attack.AttackSkillIds.Select(id => new SkillChoice(DescribeSkill(id))));
    }

    private void RefreshImbueCombo()
    {
        if (_imbueCombo.DroppedDown) return;
        uint saved = _settings.Attack.ImbueSkillId;
        var items = new List<ImbueChoice> { new(0, "(El yakma kullanma)") };
        items.AddRange(_game.GetLearnedSkillsSnapshot().Where(s => s.IsImbue).Select(s => new ImbueChoice(s.Id, s.DisplayName)));
        if (saved != 0 && items.All(i => i.Id != saved))
            items.Add(new ImbueChoice(saved, $"(Kayıtlı #{saved} - açık değil)"));
        bool prev = _suppressAutoSave;
        _suppressAutoSave = true;
        try
        {
            _imbueCombo.BeginUpdate();
            _imbueCombo.Items.Clear();
            foreach (var i in items) _imbueCombo.Items.Add(i);
            _imbueCombo.SelectedIndex = Math.Max(0, items.FindIndex(i => i.Id == saved));
            _imbueCombo.EndUpdate();
        }
        finally
        {
            _suppressAutoSave = prev;
        }
    }

    private bool IsSkillUsed(uint id) =>
        _settings.Attack.AttackSkillIds.Contains(id) || _settings.Attack.BuffSkillIds.Contains(id);

    private void AddSkillTo(List<uint> target)
    {
        if (_learnedSkillList.SelectedItem is not SkillChoice sc) return;
        if (target.Contains(sc.Skill.Id)) return;
        _settings.Attack.BuffSkillIds.Remove(sc.Skill.Id);
        _settings.Attack.AttackSkillIds.Remove(sc.Skill.Id);
        target.Add(sc.Skill.Id);
        AppendLog($"[Saldırı] Skill kullanılacak: {sc.Skill.DisplayName} ({(ReferenceEquals(target, _settings.Attack.BuffSkillIds) ? "Buff" : "Saldırı")})");
        RefreshSkillLists();
        AutoSaveSettings();
    }

    private void RemoveSkillFrom(ListBox lb, List<uint> target)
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
        AutoSaveSettings();
    }

    // =====================================================================
    // 5. Toplama Filtresi & Şehir Döngüsü
    // =====================================================================
    private Control BuildPickupPage()
    {
        var page = NewPage();
        var pk = _settings.Pickup;

        var filterBox = Card("Eşya Toplama Filtresi (0x3015 Item Spawn)", CardWidth, 250);
        var ff = NewCardFlow();
        ff.Controls.Add(StripRow(
            Check("Toplama modülü aktif", () => pk.Enabled, v => pk.Enabled = v),
            Lbl("Toplama menzili (m):"), Number(() => pk.RangeMeters, 5, 200, v => pk.RangeMeters = v)));
        ff.Controls.Add(StripRow(
            Lbl("SOX:"),
            Check("Seal of Star (SOS)", () => pk.PickSealOfStar, v => pk.PickSealOfStar = v),
            Check("Seal of Moon (SOM)", () => pk.PickSealOfMoon, v => pk.PickSealOfMoon = v),
            Check("Seal of Sun (SUN)", () => pk.PickSealOfSun, v => pk.PickSealOfSun = v)));

        var degreeRow = StripRow(Lbl("Derece (ekipman / taş):"));
        var degreeRow2 = StripRow(Lbl("                                     "));
        for (int d = 1; d <= 13; d++)
        {
            int degree = d;
            (d <= 7 ? degreeRow : degreeRow2).Controls.Add(Check($"{degree}D", () => pk.Degrees.Contains(degree), v =>
            {
                pk.Degrees.Remove(degree);
                if (v) pk.Degrees.Add(degree);
                pk.Degrees.Sort();
            }));
        }
        ff.Controls.Add(degreeRow);
        ff.Controls.Add(degreeRow2);
        ff.Controls.Add(StripRow(
            Check("Tabletler / Taşlar (Alchemy)", () => pk.PickTablets, v => pk.PickTablets = v),
            Check("Elixirler", () => pk.PickElixirs, v => pk.PickElixirs = v),
            Check("Altın (Gold)", () => pk.PickGold, v => pk.PickGold = v),
            Check("Ok / Bolt", () => pk.PickAmmo, v => pk.PickAmmo = v),
            Check("Quest Eşyaları", () => pk.PickQuestItems, v => pk.PickQuestItems = v),
            Check("Pot / Pill / Scroll", () => pk.PickPotions, v => pk.PickPotions = v)));
        filterBox.ContentPanel.Controls.Add(ff);

        var methodBox = Card("Toplama Yöntemi", CardWidth, 80);
        var mf = NewCardFlow();
        mf.Controls.Add(StripRow(
            Check("Eşyaları Pet ile Topla (0x70C5)", () => pk.ItemsWithPet, v => pk.ItemsWithPet = v),
            Check("Altınları Pet ile Topla", () => pk.GoldWithPet, v => pk.GoldWithPet = v),
            Check("Karakter ile Topla (0x7074)", () => pk.PickWithCharacter, v => pk.PickWithCharacter = v)));
        methodBox.ContentPanel.Controls.Add(mf);

        var townBox = Card("Şehir / Banka / Tamir Döngüsü (Deneysel)", CardWidth, 175);
        var tf = NewCardFlow();
        tf.Controls.Add(StripRow(
            Check("Pet ve Karakter Envanteri Dolunca Şehre Dön & Bankaya Boşalt", () => pk.TownWhenInventoryFull, v => pk.TownWhenInventoryFull = v),
            Lbl("Boş slot ≤"), Number(() => pk.FreeSlotThreshold, 0, 50, v => pk.FreeSlotThreshold = v)));
        tf.Controls.Add(StripRow(
            Check("Silah Kırılınca (Durability Düşünce) Şehre Dön & Tamir Ettir", () => pk.TownWhenWeaponBroken, v => pk.TownWhenWeaponBroken = v),
            Lbl("Dayanıklılık ≤"), Number(() => pk.DurabilityThreshold, 0, 500, v => pk.DurabilityThreshold = v)));
        tf.Controls.Add(StripRow(
            Check("Depocu NPC'de eşyaları bankaya aktar", () => pk.StoreToBank, v => pk.StoreToBank = v),
            Check("Demirci NPC'de tüm ekipmanı tamir ettir", () => pk.RepairInTown, v => pk.RepairInTown = v)));
        tf.Controls.Add(new Label
        {
            AutoSize = true,
            ForeColor = DarkTheme.Muted,
            Text = "Return Scroll ile şehre dönülür, NPC'lere düz çizgide yürünür. Kasılma alanına geri yürüme rotası olmadığından işlem bitince bot durur.",
        });
        townBox.ContentPanel.Controls.Add(tf);

        page.Controls.Add(filterBox);
        page.Controls.Add(methodBox);
        page.Controls.Add(townBox);
        return page;
    }

    // =====================================================================
    // 6. Parti & CMD + Otomatik Res
    // =====================================================================
    private Control BuildPartyPage()
    {
        var c = _settings.PartyCommand;
        var page = NewPage();

        _nearbyPlayersList.SelectedIndexChanged += (_, _) =>
        {
            if (_nearbyPlayersList.SelectedItem is string name) _commanderInput.Text = name;
        };
        _nearbyPlayersList.DoubleClick += (_, _) => AddCommanderFromName(_nearbyPlayersList.SelectedItem as string);
        _partyCmdList.SelectedIndexChanged += (_, _) =>
        {
            if (_partyCmdList.SelectedItem is string name) _commanderInput.Text = name;
        };
        _partyCmdList.DoubleClick += (_, _) => AddCommanderFromName(_partyCmdList.SelectedItem as string);

        var addBtn = new SroButton { Text = "Komutan Ekle", AutoSize = true };
        addBtn.Click += (_, _) => AddCommanderFromName(_commanderInput.Text);

        var removeBtn = new SroButton { Text = "Komutanı Çıkar / Sil", AutoSize = true, AccentIndicator = DarkTheme.Danger };
        removeBtn.Click += (_, _) => RemoveSelectedCommander();
        _commandersList.DoubleClick += (_, _) => RemoveSelectedCommander();
        _commandersList.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSelectedCommander(); };

        var traceBtn = new SroButton { Text = "Peşine Takıl (Trace)", AutoSize = true, AccentIndicator = DarkTheme.TabActiveTop };
        traceBtn.Click += (_, _) =>
        {
            string? selected = SelectedPartyOrNearbyPlayer();
            if (string.IsNullOrWhiteSpace(selected))
            {
                AppendLog("[Trace] Önce listeden veya Nick kutusundan bir oyuncu seç.");
                return;
            }
            _partyCommand.TracePlayerByName(selected);
        };
        var stopTraceBtn = new SroButton { Text = "Takibi Bırak", AutoSize = true, AccentIndicator = DarkTheme.Danger };
        stopTraceBtn.Click += (_, _) => _partyCommand.StopManualTrace();

        var cmdBox = Card("Parti & Sohbet Komutları (CMD)", CardWidth, 340);
        var cf = NewCardFlow();
        cf.Controls.Add(StripRow(
            Check("CMD sistemini aç (Genel, PM, Parti, Guild)", () => c.Enabled, v => c.Enabled = v),
            Lbl("Menzil (m):"), Number(() => c.MaxRange, 10, 5000, v => c.MaxRange = v)));
        cf.Controls.Add(StripRow(
            Check("trace", () => c.AllowTrace, v => c.AllowTrace = v),
            Check("move", () => c.AllowMove, v => c.AllowMove = v),
            Check("stop", () => c.AllowStop, v => c.AllowStop = v),
            Check("sit", () => c.AllowSit, v => c.AllowSit = v),
            Check("return (Return Scroll)", () => c.AllowReturn, v => c.AllowReturn = v)));
        cf.Controls.Add(Row(
            Column(_partyNearbyHeader, _nearbyPlayersList),
            Column("Parti Listesi:", _partyCmdList),
            Column("CMD Komutanları (çift tık / Delete = sil):", _commandersList)));
        cf.Controls.Add(StripRow(Lbl("Nick:"), _commanderInput, addBtn, removeBtn));
        cf.Controls.Add(StripRow(traceBtn, stopTraceBtn));
        cmdBox.ContentPanel.Controls.Add(cf);

        var resBox = Card("Otomatik Res (Force / Cleric — Bot Aktifken)", CardWidth, 120);
        var rf = NewCardFlow();
        _resSkillCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            if (_resSkillCombo.SelectedItem is ResSkillChoice choice)
            {
                c.SelectedResSkillId = choice.Skill.Id;
                AutoSaveSettings();
                AppendLog($"[Otomatik Res] Seçili Res skili: {choice.Label}");
            }
        };
        rf.Controls.Add(StripRow(
            Check("Otomatik Res (Parti Üyelerini Canlandır)", () => c.AutoResEnabled, v => c.AutoResEnabled = v),
            Lbl("Menzil (m):"), Number(() => c.ResRangeMeters, 5, 80, v => c.ResRangeMeters = v)));
        rf.Controls.Add(StripRow(Lbl("Res Skili:"), _resSkillCombo));
        rf.Controls.Add(new Label
        {
            AutoSize = true,
            ForeColor = DarkTheme.Muted,
            Text = "Tekli Res (Godly/Soul/Ghost Rebirth Art) 15 m menzillidir; bot gerekirse ölen üyeye yaklaşıp kaldırır.",
        });
        resBox.ContentPanel.Controls.Add(rf);

        page.Controls.Add(cmdBox);
        page.Controls.Add(resBox);
        return page;
    }

    private void RemoveSelectedCommander()
    {
        if (_commandersList.SelectedItem is not string selected) return;
        if (_settings.PartyCommand.RemoveCommander(selected))
        {
            RefreshCommandersList();
            AutoSaveSettings();
            AppendLog($"CMD komutanı çıkarıldı: {selected}");
        }
    }

    private string? SelectedPartyOrNearbyPlayer()
    {
        if (!string.IsNullOrWhiteSpace(_commanderInput.Text))
            return _commanderInput.Text.Trim();
        if (_nearbyPlayersList.SelectedItem is string n) return n;
        if (_partyCmdList.SelectedItem is string p) return p;
        return null;
    }

    private sealed record ResSkillChoice(SkillInfo Skill, string Label)
    {
        public override string ToString() => Label;
    }

    private void RefreshResSkillsCombo()
    {
        if (_resSkillCombo.DroppedDown) return;
        var learned = _game.GetLearnedResSkillsSnapshot();
        var catalog = _game.GetCatalogResSkillsSnapshot();
        var choices = new List<ResSkillChoice>();
        var addedIds = new HashSet<uint>();

        foreach (var s in learned)
        {
            if (addedIds.Add(s.Id))
                choices.Add(new ResSkillChoice(s, $"[Açık] {s.DisplayName}"));
        }
        // Yalnızca karakterde açık olan Res skilleri listelenir (sunucu kataloğu gösterilmez).
        uint savedId = _settings.PartyCommand.SelectedResSkillId;
        if (choices.Count > 0)
            choices.Insert(0, new ResSkillChoice(
                new SkillInfo(0, "AUTO", 4000, IsResSkill: true, IsGroupRes: false, LocalizedName: "Otomatik"),
                "(Otomatik - açık en iyi Res skili)"));

        bool prevSuppress = _suppressAutoSave;
        _suppressAutoSave = true;
        try
        {
            _resSkillCombo.Items.Clear();
            if (choices.Count == 0)
            {
                _resSkillCombo.Items.Add(_game.InGame
                    ? "(Karakterde açık Res skili bulunamadı)"
                    : "(Oyuna girince karakterin açık Res skilleri listelenir)");
                _resSkillCombo.SelectedIndex = 0;
                return;
            }
            foreach (var item in choices)
                _resSkillCombo.Items.Add(item);

            int idx = choices.FindIndex(x => x.Skill.Id == savedId);
            _resSkillCombo.SelectedIndex = Math.Max(0, idx);
        }
        finally
        {
            _suppressAutoSave = prevSuppress;
        }
    }

    private void AddCommanderFromName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        string trimmed = name.Trim();
        if (_settings.PartyCommand.AddCommander(trimmed))
        {
            RefreshCommandersList();
            AutoSaveSettings();
            AppendLog($"CMD komutanı eklendi: {trimmed}");
        }
        _commanderInput.Text = "";
    }

    private void RefreshNearbyPlayers()
    {
        var selectedCmd = _nearbyPlayersList.SelectedItem as string;
        var selectedTarget = _targetNearbyList.SelectedItem as string;
        var players = _game.GetPlayersSnapshot();

        string headerText = $"Çevredeki Oyuncular ({players.Count})";
        _partyNearbyHeader.Text = headerText;
        _targetNearbyHeader.Text = headerText;

        void Fill(ListBox lb, string? prev)
        {
            lb.BeginUpdate();
            try
            {
                lb.Items.Clear();
                foreach (var p in players)
                    lb.Items.Add(p.Name);
                if (prev != null && lb.Items.Contains(prev))
                    lb.SelectedItem = prev;
            }
            finally
            {
                lb.EndUpdate();
            }
        }

        Fill(_nearbyPlayersList, selectedCmd);
        Fill(_targetNearbyList, selectedTarget);
    }

    private void RefreshCommandersList()
    {
        _settings.PartyCommand.EnsureMigrated();
        _commandersList.BeginUpdate();
        try
        {
            _commandersList.Items.Clear();
            foreach (var cmd in _settings.PartyCommand.Commanders)
                _commandersList.Items.Add(cmd);
        }
        finally
        {
            _commandersList.EndUpdate();
        }
    }

    private void RefreshParty()
    {
        var members = _game.GetPartySnapshot();

        void Fill(ListBox lb)
        {
            lb.BeginUpdate();
            try
            {
                lb.Items.Clear();
                foreach (var m in members)
                    lb.Items.Add(m.Name);
            }
            finally
            {
                lb.EndUpdate();
            }
        }

        Fill(_partyList);
        Fill(_partyCmdList);
    }

    // =====================================================================
    // 7. Target Support
    // =====================================================================
    private Control BuildTargetSupportPage()
    {
        var t = _settings.TargetSupport;
        var page = NewPage();

        _partyList.SelectedIndexChanged += (_, _) =>
        {
            if (_partyList.SelectedItem is string n) _targetMasterInput.Text = n;
        };
        _targetNearbyList.SelectedIndexChanged += (_, _) =>
        {
            if (_targetNearbyList.SelectedItem is string n) _targetMasterInput.Text = n;
        };

        var setPrimary = new SroButton { Text = "1. Master Yap", AutoSize = true };
        setPrimary.Click += (_, _) =>
        {
            string n = SelectedTargetCandidate();
            if (n == "") return;
            t.PrimaryMaster = n;
            RefreshTargetMasters();
            _targetSupport.RefreshMasterState();
            AutoSaveSettings();
        };
        var setBackup = new SroButton { Text = "2. (Yedek) Master Yap", AutoSize = true };
        setBackup.Click += (_, _) =>
        {
            string n = SelectedTargetCandidate();
            if (n == "") return;
            t.BackupMaster = n;
            RefreshTargetMasters();
            _targetSupport.RefreshMasterState();
            AutoSaveSettings();
        };
        var clear = new SroButton { Text = "Temizle", AutoSize = true };
        clear.Click += (_, _) =>
        {
            t.PrimaryMaster = "";
            t.BackupMaster = "";
            _targetMasterInput.Text = "";
            RefreshTargetMasters();
            _targetSupport.RefreshMasterState();
            AutoSaveSettings();
        };

        _hotkeyBox.Enter += (_, _) => _hotkeyBox.BackColor = Color.FromArgb(0x20, 0x35, 0x4A);
        _hotkeyBox.Leave += (_, _) => _hotkeyBox.BackColor = DarkTheme.Input;
        _hotkeyBox.KeyDown += (_, e) =>
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
            if (e.KeyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LControlKey or Keys.RControlKey or Keys.LShiftKey or Keys.RShiftKey or Keys.LMenu or Keys.RMenu)
                return;
            if (e.KeyCode == Keys.Escape)
            {
                SetTargetHotkey("");
                return;
            }
            string spec = FormatKeyEvent(e);
            if (GlobalHotkeyMonitor.TryParse(spec, out var parsed))
                SetTargetHotkey(parsed.DisplayText);
        };
        _hotkeyBox.MouseDown += (_, e) =>
        {
            _hotkeyBox.Focus();
            string? mouseKey = e.Button switch
            {
                MouseButtons.XButton1 => "XButton1",
                MouseButtons.XButton2 => "XButton2",
                MouseButtons.Middle => "MButton",
                _ => null,
            };
            if (mouseKey == null) return;
            var mods = Control.ModifierKeys;
            var parts = new List<string>(4);
            if ((mods & Keys.Control) != 0) parts.Add("Ctrl");
            if ((mods & Keys.Alt) != 0) parts.Add("Alt");
            if ((mods & Keys.Shift) != 0) parts.Add("Shift");
            parts.Add(mouseKey);
            SetTargetHotkey(string.Join("+", parts));
        };

        _hotkeyModeCombo.Items.Clear();
        _hotkeyModeCombo.Items.Add("Basılı Tut (Hold)");
        _hotkeyModeCombo.Items.Add("Aç / Kapa (Toggle)");
        _hotkeyModeCombo.Items.Add("Tek Basışta Kilitle (Press)");
        _hotkeyModeCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            t.HotkeyMode = _hotkeyModeCombo.SelectedIndex switch
            {
                1 => "Toggle",
                2 => "Press",
                _ => "Hold",
            };
            _targetSupport.NotifyHotkeyConfigChanged();
            AutoSaveSettings();
        };

        var clearHotkeyBtn = new SroButton { Text = "Tuşu Temizle", AutoSize = true };
        clearHotkeyBtn.Click += (_, _) => SetTargetHotkey("");
        RefreshHotkeyUi();

        var delayBox = Card("Hedefleme, Gecikme/Menzil & Hotkey Tuş Ataması", CardWidth, 170);
        var df = NewCardFlow();
        _targetSupportEnabledCheck = Check("Target Support aç", () => t.Enabled, v => { t.Enabled = v; _targetSupport.RefreshMasterState(); });
        df.Controls.Add(StripRow(
            _targetSupportEnabledCheck,
            Check("Sadece Oyuncu Hedeflerini Al (Mob Yoksay)", () => t.PlayersOnly, v => t.PlayersOnly = v),
            Check("1. Master canlanınca geri dön", () => t.ReturnToPrimaryWhenAlive, v => { t.ReturnToPrimaryWhenAlive = v; _targetSupport.RefreshMasterState(); })));
        df.Controls.Add(StripRow(
            Lbl("Gecikme Min (ms):"), Number(() => t.MinDelayMs, 0, 5000, v => t.MinDelayMs = v),
            Lbl("Max (ms):"), Number(() => t.MaxDelayMs, 0, 5000, v => t.MaxDelayMs = v),
            Lbl("Soğuma (ms):"), Number(() => t.SwitchCooldownMs, 0, 10000, v => t.SwitchCooldownMs = v),
            Lbl("Menzil (m):"), Number(() => t.MaxRangeMeters, 5, 150, v => t.MaxRangeMeters = v)));
        df.Controls.Add(StripRow(Lbl("Kısayol Tuşu:"), _hotkeyBox, clearHotkeyBtn, Lbl("Mod:"), _hotkeyModeCombo));
        delayBox.ContentPanel.Controls.Add(df);

        var masterBox = Card("1. ve 2. (Yedek) Target Master Seçimi & Canlı Durum", CardWidth, 280);
        var mf = NewCardFlow();
        var masterControls = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = DarkTheme.Surface,
            Padding = new Padding(6, 12, 0, 0),
        };
        masterControls.Controls.Add(StripRow(_primaryLabel));
        masterControls.Controls.Add(StripRow(_backupLabel));
        masterControls.Controls.Add(StripRow(Lbl("Elle Nick:"), _targetMasterInput));
        masterControls.Controls.Add(Row(setPrimary, setBackup, clear));
        masterControls.Controls.Add(_activeMasterLabel);
        masterControls.Controls.Add(_lastTargetLabel);
        masterControls.Controls.Add(_hotkeyStatusLabel);

        mf.Controls.Add(Row(
            Column("Parti Üyeleri:", _partyList),
            Column(_targetNearbyHeader, _targetNearbyList),
            masterControls));
        masterBox.ContentPanel.Controls.Add(mf);

        page.Controls.Add(delayBox);
        page.Controls.Add(masterBox);
        return page;
    }

    private void SetTargetHotkey(string spec)
    {
        _settings.TargetSupport.Hotkey = spec;
        RefreshHotkeyUi();
        _targetSupport.NotifyHotkeyConfigChanged();
        AutoSaveSettings();
        AppendLog(string.IsNullOrEmpty(spec)
            ? "[TargetSupport] Kısayol tuşu temizlendi (sürekli otomatik mod)."
            : $"[TargetSupport] Kısayol tuşu atandı: {spec} (Mod: {_settings.TargetSupport.HotkeyMode})");
    }

    private void RefreshHotkeyUi()
    {
        var t = _settings.TargetSupport;
        _hotkeyBox.Text = string.IsNullOrWhiteSpace(t.Hotkey) ? "(Tuş Atamak İçin Tıkla)" : t.Hotkey;
        string mode = (t.HotkeyMode ?? "Hold").Trim();
        int idx = mode.Equals("Toggle", StringComparison.OrdinalIgnoreCase) ? 1
                : mode.Equals("Press", StringComparison.OrdinalIgnoreCase) ? 2
                : 0;
        if (_hotkeyModeCombo.Items.Count > idx)
            _hotkeyModeCombo.SelectedIndex = idx;
    }

    private static string FormatKeyEvent(KeyEventArgs e)
    {
        var parts = new List<string>(4);
        if (e.Control) parts.Add("Ctrl");
        if (e.Alt) parts.Add("Alt");
        if (e.Shift) parts.Add("Shift");
        string keyName = e.KeyCode switch
        {
            >= Keys.D0 and <= Keys.D9 => ((char)('0' + (e.KeyCode - Keys.D0))).ToString(),
            _ => e.KeyCode.ToString(),
        };
        parts.Add(keyName);
        return string.Join("+", parts);
    }

    private string SelectedTargetCandidate()
    {
        if (!string.IsNullOrWhiteSpace(_targetMasterInput.Text))
            return _targetMasterInput.Text.Trim();
        if (_partyList.SelectedItem is string p) return p;
        if (_targetNearbyList.SelectedItem is string n) return n;
        return "";
    }

    private void RefreshTargetSupportStatus(TargetSupportStatus status)
    {
        string masterText = string.IsNullOrEmpty(status.ActiveMasterName) ? "-" : status.ActiveMasterName;
        _activeMasterLabel.Text = $"Aktif Master: {masterText} ({status.MasterStatusText})";
        _activeMasterLabel.ForeColor = status.UsingBackup
            ? DarkTheme.Warning
            : status.MasterStatusText.StartsWith("CANLI", StringComparison.Ordinal)
                ? DarkTheme.Success
                : DarkTheme.Danger;
        _lastTargetLabel.Text = status.LastTargetName == "-"
            ? "Son Hedef: -"
            : $"Son Hedef: {status.LastTargetName} ({status.LastTargetKind})";
        if (!string.IsNullOrEmpty(status.HotkeyStateText))
            _hotkeyStatusLabel.Text = status.HotkeyStateText;
    }

    private void RefreshTargetMasters()
    {
        var t = _settings.TargetSupport;
        _primaryLabel.Text = $"1. Master: {(t.PrimaryMaster == "" ? "-" : t.PrimaryMaster)}";
        _backupLabel.Text = $"2. (Yedek) Master: {(t.BackupMaster == "" ? "-" : t.BackupMaster)}";
    }

    // =====================================================================
    // 8. Ses & Uyarılar
    // =====================================================================
    private Control BuildSoundPage()
    {
        var page = NewPage();
        var p = _settings.Protection;
        var g = _settings.GmRadar;
        var al = _settings.Alerts;

        var masterBox = Card("Genel Ses Seviyesi (Master Volume)", CardWidth, 80);
        var mf = NewCardFlow();
        mf.Controls.Add(StripRow(Lbl("Master:"), VolumeSlider(() => al.MasterVolumePercent, v => al.MasterVolumePercent = v, 320)));
        masterBox.ContentPanel.Controls.Add(mf);

        var attackBox = Card("1. Oyuncu Saldırı Uyarısı", CardWidth, 115);
        var af = NewCardFlow();
        af.Controls.Add(StripRow(Check("Başka bir oyuncu saldırdığında ses çal (parti dışı, mob yoksay)", () => p.AlertOnPlayerAttack, v => p.AlertOnPlayerAttack = v)));
        af.Controls.Add(SoundRow(() => p.PlayerAttackSoundPath, v => p.PlayerAttackSoundPath = v,
            () => p.AlertVolumePercent, v => p.AlertVolumePercent = v, "Oyuncu saldırı"));
        attackBox.ContentPanel.Controls.Add(af);

        // GM radarı
        var gmBox = Card("2. GM / Yetkili Radarı Uyarısı", CardWidth, 290);
        var gf = NewCardFlow();
        gf.Controls.Add(StripRow(
            Check("Alana Yetkili/GM girdiğinde alarm çal", () => g.Enabled, v => g.Enabled = v),
            Check("GM algılandığında Target Support'u otomatik durdur", () => g.StopTargetSupportOnGm, v => g.StopTargetSupportOnGm = v)));
        gf.Controls.Add(SoundRow(() => g.AlarmSoundPath, v => g.AlarmSoundPath = v,
            () => g.AlarmVolumePercent, v => g.AlarmVolumePercent = v, "GM alarmı"));

        _gmWhitelistBox.Text = g.WhitelistCsv;
        _gmWhitelistBox.TextChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            g.WhitelistCsv = _gmWhitelistBox.Text.Trim();
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => _gmWhitelistBox.Text = g.WhitelistCsv);

        var addGmWatchBtn = new SroButton { Text = "Ekle", AutoSize = true };
        addGmWatchBtn.Click += (_, _) =>
        {
            string nick = _gmWatchInput.Text.Trim();
            if (nick.Length == 0) return;
            if (g.AddWatchName(nick))
            {
                RefreshGmWatchList();
                AutoSaveSettings();
                AppendLog($"GM/Yetkili izleme listesine eklendi: {nick}");
            }
            _gmWatchInput.Text = "";
        };
        var removeGmWatchBtn = new SroButton { Text = "Kaldır", AutoSize = true };
        removeGmWatchBtn.Click += (_, _) =>
        {
            if (_gmWatchList.SelectedItem is string sel && g.RemoveWatchName(sel))
            {
                RefreshGmWatchList();
                AutoSaveSettings();
                AppendLog($"GM/Yetkili izleme listesinden kaldırıldı: {sel}");
            }
        };
        _gmWatchList.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) removeGmWatchBtn.PerformClick(); };

        var watchCol = Column("Özel İzleme Listesi (Watchlist - tam isim):", _gmWatchList);
        watchCol.Controls.Add(Row(_gmWatchInput, addGmWatchBtn, removeGmWatchBtn));
        var whiteCol = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, BackColor = Color.Transparent };
        whiteCol.Controls.Add(Header("Yoksayılacak İsimler (Whitelist, virgülle):"));
        whiteCol.Controls.Add(_gmWhitelistBox);
        whiteCol.Controls.Add(new Label
        {
            AutoSize = true,
            ForeColor = DarkTheme.Muted,
            Text = "Örn: Apo_EventBot, [Bot]Duyuru\nAlarm yalnızca GM/görünmezlik bayrağı,\nGM sohbeti, nickte [ ] / ( ) veya izleme\nlistesindeki tam isimle çalar.",
        });
        gf.Controls.Add(Row(watchCol, whiteCol));
        gmBox.ContentPanel.Controls.Add(gf);

        var otherBox = Card("3. Unique / Karakter Ölüm Uyarısı (İsteğe Bağlı)", CardWidth, 160);
        var of = NewCardFlow();
        of.Controls.Add(StripRow(Check("Alanda Unique spawn olduğunda ses çal", () => al.UniqueSpawnAlert, v => al.UniqueSpawnAlert = v)));
        of.Controls.Add(SoundRow(() => al.UniqueSoundPath, v => al.UniqueSoundPath = v,
            () => al.UniqueVolumePercent, v => al.UniqueVolumePercent = v, "Unique"));
        of.Controls.Add(StripRow(Check("Karakter öldüğünde ses çal", () => al.DeathAlert, v => al.DeathAlert = v)));
        of.Controls.Add(SoundRow(() => al.DeathSoundPath, v => al.DeathSoundPath = v,
            () => al.DeathVolumePercent, v => al.DeathVolumePercent = v, "Ölüm"));
        otherBox.ContentPanel.Controls.Add(of);

        page.Controls.Add(masterBox);
        page.Controls.Add(attackBox);
        page.Controls.Add(gmBox);
        page.Controls.Add(otherBox);
        return page;
    }

    private Control SoundRow(Func<string> getPath, Action<string> setPath, Func<int> getVol, Action<int> setVol, string name)
    {
        var path = new TextBox { Width = 290, Text = getPath() };
        path.TextChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setPath(path.Text.Trim());
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => path.Text = getPath());

        var browse = new SroButton { Text = "Gözat (.wav/.mp3)", AutoSize = true };
        browse.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = SoundFilter };
            if (dlg.ShowDialog(this) == DialogResult.OK)
                path.Text = dlg.FileName;
        };
        var test = new SroButton { Text = "Test Et", AutoSize = true, AccentIndicator = DarkTheme.Danger };
        test.Click += (_, _) =>
        {
            _soundPlayer.Play(getPath(), getVol());
            AppendLog($"{name} sesi test edildi (seviye %{getVol()} × master %{_settings.Alerts.MasterVolumePercent}).");
        };
        return StripRow(Lbl("Ses:"), path, browse, test, VolumeSlider(getVol, setVol, 150));
    }

    private Control VolumeSlider(Func<int> getter, Action<int> setter, int width)
    {
        var track = new TrackBar
        {
            Minimum = 0,
            Maximum = 100,
            TickFrequency = 10,
            Width = width,
            AutoSize = false,
            Height = 30,
            Value = Math.Clamp(getter(), 0, 100),
        };
        var label = new Label { AutoSize = true, Text = $"%{track.Value}", Margin = new Padding(2, 6, 4, 0) };
        track.ValueChanged += (_, _) =>
        {
            label.Text = $"%{track.Value}";
            if (_suppressAutoSave) return;
            setter(track.Value);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => track.Value = Math.Clamp(getter(), 0, 100));
        var row = Row(track, label);
        row.Margin = new Padding(0);
        return row;
    }

    private void RefreshGmWatchList()
    {
        _gmWatchList.BeginUpdate();
        try
        {
            _gmWatchList.Items.Clear();
            foreach (var name in _settings.GmRadar.WatchList)
                _gmWatchList.Items.Add(name);
        }
        finally
        {
            _gmWatchList.EndUpdate();
        }
    }

    // =====================================================================
    // 9. Ekstra (Kale & Unique)
    // =====================================================================
    private Control BuildExtraPage()
    {
        var page = NewPage();
        var x = _settings.Extra;

        var box = Card("Ekstra: Kale Kalbi & Unique Otomatik Hedefleme (Botu Başlat'tan bağımsız)", CardWidth, 150);
        var f = NewCardFlow();
        f.Controls.Add(StripRow(Check("Kale Kalbini (Fortress Heart) Otomatik Seç", () => x.AutoSelectFortressHeart, v => x.AutoSelectFortressHeart = v)));
        f.Controls.Add(StripRow(Check("Unique Mobları Otomatik Seç", () => x.AutoSelectUnique, v => x.AutoSelectUnique = v)));
        f.Controls.Add(StripRow(Lbl("Menzil (m):"), Number(() => x.RangeMeters, 5, 200, v => x.RangeMeters = v)));
        f.Controls.Add(new Label
        {
            AutoSize = true,
            ForeColor = DarkTheme.Muted,
            Text = "Menzile giren Kale Kalbi (STRUCTURE_FORT_STONE) veya Unique mob anında hedef alınır (0x7045). Kale Kalbi önceliklidir.",
        });
        box.ContentPanel.Controls.Add(f);

        var settingsBox = Card("Ekstra Ayarlar", CardWidth, 120);
        var sf = NewCardFlow();
        sf.Controls.Add(StripRow(Check("Fake Game Console (Game Guide yerine Console — kamera)",
            () => x.FakeConsoleEnabled,
            v =>
            {
                x.FakeConsoleEnabled = v;
                string client = _settings.Login.ClientPath;
                if (File.Exists(client))
                    Task.Run(() => ApplyFakeConsoleSetting(client, quietIfUnchanged: false));
                else
                    AppendLog("[Fake Console] Önce Silkroad Bağlantısı sayfasında client yolunu seçin.");
            })));
        sf.Controls.Add(new Label
        {
            AutoSize = true,
            ForeColor = DarkTheme.Muted,
            Text = "Media.pk2 → resinfo\\ginterface.txt: GDR_GAMEGUIDE:CIFGameGuide ⇄ CIFConsole. Client kapalıyken hemen,\naçıksa bir sonraki Client Başlat'ta uygulanır. Dosya boyutu korunur; kapatınca orijinal birebir geri gelir.",
        });
        settingsBox.ContentPanel.Controls.Add(sf);

        page.Controls.Add(box);
        page.Controls.Add(settingsBox);
        return page;
    }

    // =====================================================================
    // Ortak yardımcılar
    // =====================================================================
    private static Label Lbl(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = DarkTheme.Text,
        Margin = new Padding(4, 6, 3, 0),
    };

    private static SroGroupBox Card(string title, int width, int height) => new(title, width, height);

    /// <summary>Tüm kartları içeriklerinin gerçek yüksekliğine göre boyutlandırır (iç kaydırma çubuğu oluşmaz).</summary>
    private static void FitCards(Control root)
    {
        foreach (Control child in root.Controls)
        {
            if (child is SroGroupBox card && card.ContentPanel.Controls.Count > 0 &&
                card.ContentPanel.Controls[0] is FlowLayoutPanel flow)
            {
                flow.AutoScroll = false;
                int innerWidth = card.Width - card.Padding.Horizontal - card.ContentPanel.Padding.Horizontal;
                int h = flow.GetPreferredSize(new Size(innerWidth, 0)).Height;
                card.Height = h + card.Padding.Vertical + card.ContentPanel.Padding.Vertical + 4;
            }
            FitCards(child);
        }
    }

    private static FlowLayoutPanel NewPage() => new SroFlowPanel
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        Padding = new Padding(2),
        AutoScroll = true,
        BackColor = DarkTheme.Bg,
    };

    private static FlowLayoutPanel NewCardFlow() => new SroFlowPanel
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        Padding = new Padding(4),
        AutoScroll = true,
        BackColor = DarkTheme.Surface,
    };

    private static FlowLayoutPanel Column(string header, Control control) => Column(Header(header), control);

    private static FlowLayoutPanel Column(Label headerLabel, Control control)
    {
        var col = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Margin = new Padding(0, 0, 10, 0),
            BackColor = Color.Transparent,
        };
        col.Controls.Add(headerLabel);
        col.Controls.Add(control);
        return col;
    }

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 2, 0, 4),
        };
        row.Controls.AddRange(controls);
        return row;
    }

    private static SroSettingStrip StripRow(params Control[] controls)
    {
        var strip = new SroSettingStrip();
        strip.Controls.AddRange(controls);
        return strip;
    }

    private SroCheckBox Check(string text, Func<bool> getter, Action<bool> setter)
    {
        var cb = new SroCheckBox { Text = text, Checked = getter() };
        cb.CheckedChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setter(cb.Checked);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => cb.Checked = getter());
        return cb;
    }

    private NumericUpDown Number(Func<int> getter, int min, int max, Action<int> setter)
    {
        var n = new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(getter(), min, max),
            Width = 72,
            Margin = new Padding(2, 3, 6, 3),
        };
        n.ValueChanged += (_, _) =>
        {
            if (_suppressAutoSave) return;
            setter((int)n.Value);
            AutoSaveSettings();
        };
        _syncUiFromSettings.Add(() => n.Value = Math.Clamp(getter(), min, max));
        return n;
    }
}
