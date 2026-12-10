using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Protocol;

namespace ProjectNatanz.App;

/// <summary>3. Kasılma &amp; Saldırı sayfası (alan, mob listesi, skill / buff seçimi).</summary>
public sealed partial class MainForm
{
    private const int SkillListRows = 15;
    private readonly NListView _nearbyMobList = new() { VisibleRows = 7, EmptyText = L.T("atk.noMobs") };
    private readonly NLabel _nearbyMobHeader = SectionLabel(L.F("atk.nearbyMobs", 0));
    private readonly NLabel _areaInfo = Hint("");
    private readonly NListView _learnedAttackList = SkillList();
    private readonly NListView _learnedBuffList = SkillList();
    private readonly NListView _attackSkillList = SkillList();
    private readonly NListView _buffSkillList = SkillList();
    private readonly NListView _uniqueSkillList = new() { VisibleRows = 9, RowHeight = Theme.Px(28), EmptyText = L.T("atk.skillsEmpty") };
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
            var pos = _game.Me.LivePosition;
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
        page.Controls.Add(BuildUniqueAttackCard());
        page.Controls.Add(zerkCard);
        WithInfo(areaCard, "area");
        WithInfo(mobCard, "mobFilter");
        WithInfo(skillCard, "skills");
        WithInfo(zerkCard, "zerk");
        SyncAreaUi();
        return page;
    }

    // --- Unique saldırısı ---
    private Control BuildUniqueAttackCard()
    {
        var a = _settings.Attack;
        var card = new NCard(L.T("atk.uniqueCard"), L.T("atk.uniqueCardSub"));
        card.Header.Controls.Add(Check(L.T("atk.uniqueEnabled"), () => a.UniqueAttackEnabled, v => a.UniqueAttackEnabled = v));
        WithInfo(card, "uniqueAttack");

        var uniques = new NStack { Spacing = Theme.Px(8) };
        uniques.Controls.Add(SectionLabel(L.T("atk.uniqueList")));
        uniques.Controls.Add(UniquePicker(() => _settings.Attack.UniqueAttackNames, L.T("menu.addUniqueAttack"), L.T("menu.removeUniqueAttack")));

        _uniqueSkillList.DrawRow = DrawUniqueSkillRow;
        _uniqueSkillList.ItemActivated += (_, _) => ToggleUniqueSkill();
        var toggle = new NButton(L.T("atk.uniqueToggleSkill"), Glyphs.CheckCircle) { Compact = true };
        toggle.Click += (_, _) => ToggleUniqueSkill();

        var row = new NRow { EqualHeight = false };
        row.Controls.Add(uniques.Weight(1f, 280));
        row.Controls.Add(ListColumn(SectionLabel(L.T("atk.uniqueSkills")), _uniqueSkillList, toggle).Weight(1f, 260));
        card.Add(row);
        card.Add(Hint(L.T("atk.uniqueHint")));
        return card;
    }

    private void ToggleUniqueSkill()
    {
        if (_uniqueSkillList.SelectedItem is not SkillChoice sc) return;
        var list = _settings.Attack.UniqueAttackSkillIds;
        if (!list.Remove(sc.Skill.Id)) list.Add(sc.Skill.Id);
        _uniqueSkillList.Invalidate();
        AutoSaveSettings();
    }

    private void DrawUniqueSkillRow(Graphics g, object item, Rectangle row, RowState state)
    {
        var sc = (SkillChoice)item;
        int order = _settings.Attack.UniqueAttackSkillIds.IndexOf(sc.Skill.Id);
        bool used = order >= 0;
        int w = _uniqueSkillList.Width;
        int x = row.X + Theme.Px(10);
        Theme.Glyph(g, used ? Glyphs.CheckCircle : Glyphs.Bolt, Theme.Mirror(new Rectangle(x, row.Y, Theme.Px(18), row.Height), w),
            used ? Theme.Success : Theme.Outline, Theme.IconSmall);
        x += Theme.Px(26);
        string text = used ? $"{order + 1}. {sc.Skill.UiName}" : sc.Skill.UiName;
        Theme.TextLeft(g, text, used ? Theme.LabelStrong : Theme.Body, Theme.Mirror(new Rectangle(x, row.Y, row.Right - x - Theme.Px(6), row.Height), w),
            used ? Theme.OnSuccessContainer : Theme.OnSurface);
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
            .Where(s => !s.IsResSkill && !s.IsImbue && !s.IsUnknown)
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
        _uniqueSkillList.SetItems(attack);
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
}
