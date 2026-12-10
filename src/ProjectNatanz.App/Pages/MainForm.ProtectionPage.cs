using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.Data;

namespace ProjectNatanz.App;

/// <summary>2. Koruma sayfası (pot / pill seçimi).</summary>
public sealed partial class MainForm
{
    private readonly NFlow _inventoryPills = new() { SpacingX = Theme.Px(6) };
    private readonly NComboBox _hpPotCombo = new(300);
    private readonly NComboBox _mpPotCombo = new(300);
    private readonly NComboBox _vigorPotCombo = new(300);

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

        WithInfo(potCard, "potions");
        WithInfo(pillCard, "pills");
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
}
