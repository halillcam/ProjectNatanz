using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.Config;
using ProjectNatanz.Core.Data;

namespace ProjectNatanz.App;

/// <summary>4. Toplama Filtresi &amp; Şehir Döngüsü sayfası.</summary>
public sealed partial class MainForm
{
    private const int MaxDegree = 13;

    /// <summary>Sağdaki ekipman listesinin satırı: grup başlığı (Type = null) veya tür.</summary>
    private sealed record GearRow(GearGroupDef Group, GearType? Type);

    private readonly NListView _gearList = new() { VisibleRows = 14, RowHeight = Theme.Px(28) };
    private readonly NLabel _gearGroupTitle = new("", Theme.LabelStrong);
    private readonly List<NChip> _gearDegreeChips = new();
    private string _gearGroupId = GearCatalog.Groups[0].Id;
    private bool _loadingGearOptions;

    private GearGroupSettings CurrentGearGroup => _settings.Pickup.Group(_gearGroupId);

    private Control BuildPickupPage()
    {
        var page = NewPage(L.T("pick.title"), L.T("pick.subtitle"));
        var pk = _settings.Pickup;

        var filterCard = new NCard(L.T("pick.filterCard"));
        filterCard.Header.Controls.Add(Check(L.T("pick.enabled"), () => pk.Enabled, v => pk.Enabled = v));
        WithInfo(filterCard, "pickup");
        filterCard.Add(FlowRow(Lbl(L.T("pick.range")), Number(() => pk.RangeMeters, 5, 200, v => pk.RangeMeters = v, "m")));
        filterCard.Add(SectionLabel(L.T("pick.categories")));
        filterCard.Add(FlowRow(
            Check(L.T("pick.gold"), () => pk.PickGold, v => pk.PickGold = v),
            Check(L.T("pick.potions"), () => pk.PickPotions, v => pk.PickPotions = v),
            Check(L.T("pick.elixirs"), () => pk.PickElixirs, v => pk.PickElixirs = v),
            Check(L.T("pick.ammo"), () => pk.PickAmmo, v => pk.PickAmmo = v),
            Check(L.T("pick.quest"), () => pk.PickQuestItems, v => pk.PickQuestItems = v)));

        var methodCard = new NCard(L.T("pick.methodCard"));
        WithInfo(methodCard, "pickMethod");
        methodCard.Add(FlowRow(
            Check(L.T("pick.itemsPet"), () => pk.ItemsWithPet, v => pk.ItemsWithPet = v),
            Check(L.T("pick.goldPet"), () => pk.GoldWithPet, v => pk.GoldWithPet = v),
            Check(L.T("pick.character"), () => pk.PickWithCharacter, v => pk.PickWithCharacter = v)));

        var townCard = new NCard(L.T("pick.townCard"), L.T("pick.townCardSub"));
        WithInfo(townCard, "town");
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
        page.Controls.Add(BuildGearCard());
        page.Controls.Add(BuildAlchemyCard());
        page.Controls.Add(BuildItemAlarmCard());
        page.Controls.Add(methodCard);
        page.Controls.Add(townCard);
        return page;
    }

    // ---- Ekipman: solda seçili grubun ayarları, sağda gruplu tür listesi ----

    private Control BuildGearCard()
    {
        var card = new NCard(L.T("pick.gearCard"), L.T("pick.gearCardSub"));
        WithInfo(card, "gear");

        var options = new NStack { Spacing = Theme.Px(10) };
        options.Controls.Add(_gearGroupTitle);
        options.Controls.Add(SectionLabel(L.T("pick.degrees")));
        var degrees = new NFlow { SpacingX = Theme.Px(6) };
        for (int d = 1; d <= MaxDegree; d++)
        {
            int degree = d;
            var chip = new NChip(L.F("pick.degree", degree), null, false) { ShowDot = false };
            chip.CheckedChanged += (_, _) =>
            {
                if (_loadingGearOptions || _suppressAutoSave) return;
                var list = CurrentGearGroup.Degrees;
                list.Remove(degree);
                if (chip.Checked) list.Add(degree);
                list.Sort();
                _gearList.Invalidate();
                AutoSaveSettings();
            };
            _gearDegreeChips.Add(chip);
            degrees.Controls.Add(chip);
        }
        options.Controls.Add(degrees);
        options.Controls.Add(SectionLabel(L.T("pick.sox")));
        options.Controls.Add(FlowRow(
            GearToggle(L.T("pick.sos"), g => g.SealOfStar, (g, v) => g.SealOfStar = v),
            GearToggle(L.T("pick.som"), g => g.SealOfMoon, (g, v) => g.SealOfMoon = v),
            GearToggle(L.T("pick.sun"), g => g.SealOfSun, (g, v) => g.SealOfSun = v)));
        options.Controls.Add(GearToggle(L.T("pick.soxByDegree"), g => g.SoxByDegree, (g, v) => g.SoxByDegree = v).NoStretch());
        options.Controls.Add(GearToggle(L.T("pick.clean"), g => g.Clean, (g, v) => g.Clean = v).NoStretch());
        options.Controls.Add(Hint(L.T("pick.gearHint")));

        _gearList.DrawRow = DrawGearRow;
        _gearList.SelectedIndexChanged += (_, _) =>
        {
            if (_gearList.SelectedItem is GearRow row && row.Group.Id != _gearGroupId)
            {
                _gearGroupId = row.Group.Id;
                LoadGearOptions();
            }
        };
        _gearList.ItemActivated += (_, _) => ToggleGearRow();
        _gearList.SetItems(GearCatalog.Groups.SelectMany(g =>
            new[] { new GearRow(g, null) }.Concat(g.Types.Select(t => new GearRow(g, t)))));

        var toggle = new NButton(L.T("pick.gearToggle"), Glyphs.CheckCircle) { Compact = true };
        toggle.Click += (_, _) => ToggleGearRow();

        var row = new NRow { EqualHeight = false };
        row.Controls.Add(options.Weight(1f, 300));
        row.Controls.Add(ListColumn(SectionLabel(L.T("pick.gearList")), _gearList, toggle).Weight(1f, 280));
        card.Add(row);

        _syncUiFromSettings.Add(LoadGearOptions);
        LoadGearOptions();
        return card;
    }

    private NToggle GearToggle(string text, Func<GearGroupSettings, bool> get, Action<GearGroupSettings, bool> set)
    {
        var toggle = new NToggle(text, get(CurrentGearGroup));
        toggle.CheckedChanged += (_, _) =>
        {
            if (_loadingGearOptions || _suppressAutoSave) return;
            set(CurrentGearGroup, toggle.Checked);
            _gearList.Invalidate();
            AutoSaveSettings();
        };
        _gearOptionLoaders.Add(() => toggle.Checked = get(CurrentGearGroup));
        return toggle;
    }

    private readonly List<Action> _gearOptionLoaders = new();

    private void LoadGearOptions()
    {
        _loadingGearOptions = true;
        try
        {
            var group = CurrentGearGroup;
            _gearGroupTitle.Text = L.F("pick.gearSelected", L.T("gear." + group.Id));
            for (int i = 0; i < _gearDegreeChips.Count; i++)
                _gearDegreeChips[i].Checked = group.Degrees.Contains(i + 1);
            foreach (var load in _gearOptionLoaders) load();
            _gearList.Invalidate();
        }
        finally
        {
            _loadingGearOptions = false;
        }
    }

    /// <summary>Tür satırı: o türü aç/kapat. Grup başlığı: tümünü aç, hepsi açıksa tümünü kapat.</summary>
    private void ToggleGearRow()
    {
        if (_gearList.SelectedItem is not GearRow row) return;
        var types = _settings.Pickup.Group(row.Group.Id).Types;
        if (row.Type is { } type)
        {
            if (!types.Remove(type.Key)) types.Add(type.Key);
        }
        else
        {
            bool all = row.Group.Types.All(t => types.Contains(t.Key));
            types.Clear();
            if (!all) types.AddRange(row.Group.Types.Select(t => t.Key));
        }
        _gearList.Invalidate();
        AutoSaveSettings();
    }

    private void DrawGearRow(Graphics g, object item, Rectangle row, RowState state)
    {
        var entry = (GearRow)item;
        var group = _settings.Pickup.Group(entry.Group.Id);
        int w = _gearList.Width;
        int x = row.X + Theme.Px(10);
        if (entry.Type is null)
        {
            int on = entry.Group.Types.Count(t => group.Types.Contains(t.Key));
            string title = $"{L.T("gear." + group.Id)}  ({on}/{entry.Group.Types.Count})";
            Theme.TextLeft(g, title, Theme.LabelStrong, Theme.Mirror(new Rectangle(x, row.Y, row.Width - Theme.Px(16), row.Height), w),
                group.Id == _gearGroupId ? Theme.Primary : Theme.OnSurface);
            return;
        }
        bool picked = group.Types.Contains(entry.Type.Key);
        x += Theme.Px(14);
        Theme.Glyph(g, picked ? Glyphs.CheckCircle : Glyphs.Add, Theme.Mirror(new Rectangle(x, row.Y, Theme.Px(18), row.Height), w),
            picked ? Theme.Success : Theme.Outline, Theme.IconSmall);
        x += Theme.Px(26);
        Theme.TextLeft(g, L.T("gear." + entry.Type.Key), picked ? Theme.LabelStrong : Theme.Body,
            Theme.Mirror(new Rectangle(x, row.Y, row.Right - x - Theme.Px(6), row.Height), w), picked ? Theme.OnSuccessContainer : Theme.OnSurfaceVariant);
    }

    // ---- Simya: tabletler ve taşlar ----

    private Control BuildAlchemyCard()
    {
        var pk = _settings.Pickup;
        var card = new NCard(L.T("pick.alchemyCard"));
        WithInfo(card, "alchemy");
        card.Add(SectionLabel(L.T("pick.tablets")));
        card.Add(FlowRow(
            Check(L.T("pick.magicTablets"), () => pk.PickMagicTablets, v => pk.PickMagicTablets = v),
            Check(L.T("pick.attrTablets"), () => pk.PickAttrTablets, v => pk.PickAttrTablets = v)));
        card.Add(SectionLabel(L.T("pick.stones")));
        card.Add(FlowRow(
            Check(L.T("pick.magicStones"), () => pk.PickMagicStones, v => pk.PickMagicStones = v),
            Check(L.T("pick.attrStones"), () => pk.PickAttrStones, v => pk.PickAttrStones = v),
            Check(L.T("pick.immortalStones"), () => pk.PickImmortalStones, v => pk.PickImmortalStones = v),
            Check(L.T("pick.astralStones"), () => pk.PickAstralStones, v => pk.PickAstralStones = v),
            Check(L.T("pick.luckStones"), () => pk.PickLuckStones, v => pk.PickLuckStones = v),
            Check(L.T("pick.steadyStones"), () => pk.PickSteadyStones, v => pk.PickSteadyStones = v),
            Check(L.T("pick.otherAlchemy"), () => pk.PickOtherAlchemy, v => pk.PickOtherAlchemy = v)));
        card.Add(SectionLabel(L.T("pick.alchemyDegrees")));
        var degrees = new NFlow { SpacingX = Theme.Px(6) };
        for (int d = 1; d <= MaxDegree; d++)
        {
            int degree = d;
            degrees.Controls.Add(Chip(L.F("pick.degree", degree), () => pk.AlchemyDegrees.Contains(degree), v =>
            {
                pk.AlchemyDegrees.Remove(degree);
                if (v) pk.AlchemyDegrees.Add(degree);
                pk.AlchemyDegrees.Sort();
            }));
        }
        card.Add(degrees);
        return card;
    }

    // ---- Eşya alarmı ----

    private Control BuildItemAlarmCard()
    {
        var al = _settings.Alerts;
        var card = new NCard(L.T("pick.alarmCard"), L.T("pick.alarmCardSub"));
        WithInfo(card, "itemAlarm");
        card.Add(ItemPicker(() => _settings.Alerts.ItemAlarms));
        card.Add(SoundRow(() => al.ItemSoundPath, v => al.ItemSoundPath = v,
            () => al.ItemVolumePercent, v => al.ItemVolumePercent = v, L.T("snd.nameItem")));
        card.Add(Hint(L.T("pick.alarmHint")));
        return card;
    }
}
