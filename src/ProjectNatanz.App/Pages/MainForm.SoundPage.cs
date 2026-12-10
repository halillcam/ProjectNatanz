using ProjectNatanz.App.Ui;

namespace ProjectNatanz.App;

/// <summary>8. Ses &amp; Uyarılar sayfası (GM radarı dahil).</summary>
public sealed partial class MainForm
{
    private const string SoundFilter = "Ses Dosyaları (*.wav;*.mp3)|*.wav;*.mp3|WAV|*.wav|MP3|*.mp3|*.*|*.*";
    private readonly NTextBox _gmWhitelistBox = new();
    private readonly NListView _gmWatchList = new() { VisibleRows = 5, RowHeight = Theme.Px(28), EmptyText = L.T("snd.watchEmpty") };
    private readonly NTextBox _gmWatchInput = new("", L.T("snd.watchInput"));

    private Control BuildSoundPage()
    {
        var page = NewPage(L.T("snd.title"), L.T("snd.subtitle"));
        var p = _settings.Protection;
        var g = _settings.GmRadar;
        var al = _settings.Alerts;

        var masterCard = new NCard(L.T("snd.masterCard"));
        masterCard.Add(FlowRow(new NLabel(L.T("snd.master"), Theme.LabelStrong), VolumeSlider(() => al.MasterVolumePercent, v => al.MasterVolumePercent = v, 360)));

        var attackCard = new NCard(L.T("snd.attackCard"), L.T("snd.attackCardSub"));
        attackCard.Header.Controls.Add(Check(L.T("snd.on"), () => p.AlertOnPlayerAttack, v => p.AlertOnPlayerAttack = v));
        attackCard.Add(SoundRow(() => p.PlayerAttackSoundPath, v => p.PlayerAttackSoundPath = v,
            () => p.AlertVolumePercent, v => p.AlertVolumePercent = v, L.T("snd.nameAttack")));

        var gmCard = new NCard(L.T("snd.gmCard"), L.T("snd.gmCardSub"));
        gmCard.Header.Controls.Add(Check(L.T("snd.on"), () => g.Enabled, v => g.Enabled = v));
#if !NO_TARGET_SUPPORT
        gmCard.Add(Check(L.T("snd.gmStopTs"), () => g.StopTargetSupportOnGm, v => g.StopTargetSupportOnGm = v).NoStretch());
#endif
        gmCard.Add(SoundRow(() => g.AlarmSoundPath, v => g.AlarmSoundPath = v,
            () => g.AlarmVolumePercent, v => g.AlarmVolumePercent = v, L.T("snd.nameGm")));

        BindText(_gmWhitelistBox, () => g.WhitelistCsv, v => g.WhitelistCsv = v);

        var addGmWatchBtn = new NButton(L.T("snd.add"), Glyphs.Add) { Compact = true };
        addGmWatchBtn.Click += (_, _) =>
        {
            string nick = _gmWatchInput.Text.Trim();
            if (nick.Length == 0) return;
            if (g.AddWatchName(nick))
            {
                RefreshGmWatchList();
                AutoSaveSettings();
                AppendLog(L.F("log.gmWatchAdded", nick));
            }
            _gmWatchInput.Text = "";
        };
        var removeGmWatchBtn = new NButton(L.T("snd.remove"), Glyphs.Delete, ButtonKind.DangerOutline) { Compact = true };
        removeGmWatchBtn.Click += (_, _) =>
        {
            if (_gmWatchList.SelectedItem is string sel && g.RemoveWatchName(sel))
            {
                RefreshGmWatchList();
                AutoSaveSettings();
                AppendLog(L.F("log.gmWatchRemoved", sel));
            }
        };
        _gmWatchList.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) removeGmWatchBtn.PerformClick(); };
        _gmWatchInput.Height = addGmWatchBtn.Height;

        var watchCol = ListColumn(SectionLabel(L.T("snd.watchlist")), _gmWatchList);
        watchCol.Controls.Add(FlowRow(_gmWatchInput.Fill(140), addGmWatchBtn, removeGmWatchBtn));
        var whiteCol = new NStack { Spacing = Theme.Px(8) };
        whiteCol.Controls.Add(SectionLabel(L.T("snd.whitelist")));
        whiteCol.Controls.Add(_gmWhitelistBox);
        whiteCol.Controls.Add(Hint(L.T("snd.whitelistHint")));
        var gmRow = new NRow { EqualHeight = false };
        gmRow.Controls.Add(watchCol.Weight(1, 260));
        gmRow.Controls.Add(whiteCol.Weight(1, 260));
        gmCard.Add(gmRow);

        var otherCard = new NCard(L.T("snd.otherCard"));
        var uniqueBox = new NBox();
        uniqueBox.Add(Check(L.T("snd.unique"), () => al.UniqueSpawnAlert, v => al.UniqueSpawnAlert = v).NoStretch());
        uniqueBox.Add(SoundRow(() => al.UniqueSoundPath, v => al.UniqueSoundPath = v,
            () => al.UniqueVolumePercent, v => al.UniqueVolumePercent = v, L.T("snd.nameUnique")));
        var deathBox = new NBox();
        deathBox.Add(Check(L.T("snd.death"), () => al.DeathAlert, v => al.DeathAlert = v).NoStretch());
        deathBox.Add(SoundRow(() => al.DeathSoundPath, v => al.DeathSoundPath = v,
            () => al.DeathVolumePercent, v => al.DeathVolumePercent = v, L.T("snd.nameDeath")));
        otherCard.Add(uniqueBox);
        otherCard.Add(deathBox);

        var uniqueCard = new NCard(L.T("snd.uniqueAlarmCard"), L.T("snd.uniqueAlarmSub"));
        uniqueCard.Add(UniquePicker(() => _settings.Alerts.UniqueAlarms, L.T("menu.setAlarm"), L.T("menu.removeAlarm")));
        uniqueCard.Add(Hint(L.T("snd.uniqueAlarmHint")));

        WithInfo(attackCard, "attackAlert");
        WithInfo(gmCard, "gmRadar");
        WithInfo(otherCard, "otherAlerts");
        WithInfo(uniqueCard, "uniqueAlarm");

        WithInfo(masterCard, "volume");
        page.Controls.Add(masterCard);
        page.Controls.Add(attackCard);
        page.Controls.Add(gmCard);
        page.Controls.Add(otherCard);
        page.Controls.Add(uniqueCard);
        return page;
    }

    private Control SoundRow(Func<string> getPath, Action<string> setPath, Func<int> getVol, Action<int> setVol, string name)
    {
        var path = new NTextBox("", L.T("snd.pathPlaceholder"), Glyphs.Volume);
        BindText(path, getPath, setPath);

        var browse = new NButton(L.T("snd.browse"), Glyphs.Folder);
        browse.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = SoundFilter };
            if (dlg.ShowDialog(this) == DialogResult.OK)
                path.Text = dlg.FileName;
        };
        var test = new NButton(L.T("snd.test"), Glyphs.PlaySound);
        test.Click += (_, _) =>
        {
            _soundPlayer.Play(getPath(), getVol());
            AppendLog(L.F("log.soundTested", name, getVol(), _settings.Alerts.MasterVolumePercent));
        };
        return FlowRow(path.Fill(200), browse, test, VolumeSlider(getVol, setVol, 200));
    }

    private void RefreshGmWatchList() =>
        _gmWatchList.SetItems(_settings.GmRadar.WatchList.Cast<object>());
}
