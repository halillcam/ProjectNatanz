using ProjectNatanz.App.Ui;

namespace ProjectNatanz.App;

/// <summary>4. Toplama Filtresi &amp; Şehir Döngüsü sayfası.</summary>
public sealed partial class MainForm
{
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

        filterCard.Add(Check(L.T("pick.normalEquip"), () => pk.PickNormalEquipment, v => pk.PickNormalEquipment = v).NoStretch());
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
