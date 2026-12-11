using ProjectNatanz.App.Ui;

namespace ProjectNatanz.App;

/// <summary>Unique sayfası: iki alarm türü (sunucu duyurusu / görüş mesafesi) ve unique saldırısı.</summary>
public sealed partial class MainForm
{
    private readonly NListView _uniqueSkillList = new() { VisibleRows = 9, RowHeight = Theme.Px(28), EmptyText = L.T("atk.skillsEmpty") };
    private readonly NComboBox _uniqueImbueCombo = new(240);

    private Control BuildUniquePage()
    {
        var page = NewPage(L.T("uni.title"), L.T("uni.subtitle"));
        var al = _settings.Alerts;

        var announceCard = new NCard(L.T("uni.announceCard"), L.T("uni.announceSub"));
        announceCard.Add(UniquePicker(() => _settings.Alerts.UniqueAlarms, L.T("menu.setAlarm"), L.T("menu.removeAlarm")));
        announceCard.Add(Hint(L.T("uni.announceHint")));
        announceCard.Add(Hint(L.T("snd.where")));

        var viewCard = new NCard(L.T("uni.viewCard"), L.T("uni.viewSub"));
        viewCard.Header.Controls.Add(Check(L.T("snd.on"), () => al.UniqueSpawnAlert, v => al.UniqueSpawnAlert = v));
        viewCard.Add(Hint(L.T("uni.viewHint")));
        viewCard.Add(Hint(L.T("snd.where")));

        WithInfo(announceCard, "uniqueAlarm");
        WithInfo(viewCard, "uniqueView");

        page.Controls.Add(announceCard);
        page.Controls.Add(viewCard);
        page.Controls.Add(BuildUniqueAttackCard());
        return page;
    }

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

        _uniqueImbueCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressAutoSave || _uniqueImbueCombo.SelectedItem is not ImbueChoice ic) return;
            a.UniqueImbueSkillId = ic.Id;
            AutoSaveSettings();
        };

        var skills = ListColumn(SectionLabel(L.T("atk.uniqueSkills")), _uniqueSkillList, toggle);
        skills.Controls.Add(FlowRow(Lbl(L.T("uni.imbue")), _uniqueImbueCombo));

        var row = new NRow { EqualHeight = false };
        row.Controls.Add(uniques.Weight(1f, 280));
        row.Controls.Add(skills.Weight(1f, 260));
        card.Add(row);
        card.Add(Hint(L.T("atk.uniqueHint")));
        return card;
    }

    private void ToggleUniqueSkill()
    {
        if (_uniqueSkillList.SelectedItem is not SkillChoice sc) return;
        var list = _settings.Attack.UniqueAttackSkillIds;
        if (!list.Remove(sc.Skill.Id)) list.Add(sc.Skill.Id);
        AutoSaveSettings();
        RefreshSkillLists();
        int index = _uniqueSkillList.Items.Cast<SkillChoice>().ToList().FindIndex(c => c.Skill.Id == sc.Skill.Id);
        if (index < 0) return;
        _uniqueSkillList.SelectedIndex = index;
        _uniqueSkillList.EnsureVisible(index);
    }

    /// <summary>Seçili skiller kullanım sırasıyla en üstte, kalanlar saldırı listesindeki sırayla altta.</summary>
    private IEnumerable<SkillChoice> UniqueSkillOrder(IEnumerable<SkillChoice> attack)
    {
        var chosen = _settings.Attack.UniqueAttackSkillIds;
        return attack.OrderBy(c =>
        {
            int i = chosen.IndexOf(c.Skill.Id);
            return i < 0 ? int.MaxValue : i;
        });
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
}
