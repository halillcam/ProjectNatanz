using ProjectNatanz.App.Ui;
using ProjectNatanz.Core.Platform;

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

        // Tüm uyarı sesleri tek kartta; diğer sayfalarda yalnızca buraya yönlendiren açıklama var.
        var soundsCard = new NCard(L.T("snd.soundsCard"), L.T("snd.soundsSub"));
        soundsCard.Add(SoundEntry("snd.attackCard", "snd.attackCardSub",
            Check(L.T("snd.on"), () => p.AlertOnPlayerAttack, v => p.AlertOnPlayerAttack = v),
            SoundRow(() => p.PlayerAttackSoundPath, v => p.PlayerAttackSoundPath = v,
                () => p.AlertVolumePercent, v => p.AlertVolumePercent = v, L.T("snd.nameAttack"), AlertSound.PlayerAttack)));
        soundsCard.Add(SoundEntry("snd.gmSound", "snd.gmSoundSub", null,
            SoundRow(() => g.AlarmSoundPath, v => g.AlarmSoundPath = v,
                () => g.AlarmVolumePercent, v => g.AlarmVolumePercent = v, L.T("snd.nameGm"), AlertSound.Gm)));
        soundsCard.Add(SoundEntry("uni.soundCard", "uni.soundSub", null,
            SoundRow(() => al.UniqueSoundPath, v => al.UniqueSoundPath = v,
                () => al.UniqueVolumePercent, v => al.UniqueVolumePercent = v, L.T("snd.nameUnique"), AlertSound.Unique)));
        soundsCard.Add(SoundEntry("snd.itemSound", "snd.itemSoundSub", null,
            SoundRow(() => al.ItemSoundPath, v => al.ItemSoundPath = v,
                () => al.ItemVolumePercent, v => al.ItemVolumePercent = v, L.T("snd.nameItem"), AlertSound.Item)));
        soundsCard.Add(SoundEntry("snd.deathCard", "snd.death",
            Check(L.T("snd.on"), () => al.DeathAlert, v => al.DeathAlert = v),
            SoundRow(() => al.DeathSoundPath, v => al.DeathSoundPath = v,
                () => al.DeathVolumePercent, v => al.DeathVolumePercent = v, L.T("snd.nameDeath"), AlertSound.Death)));
        soundsCard.Add(SoundEntry("snd.routeCard", "snd.routeCardSub", null,
            SoundRow(() => al.RouteSoundPath, v => al.RouteSoundPath = v,
                () => al.RouteVolumePercent, v => al.RouteVolumePercent = v, L.T("snd.nameRoute"), AlertSound.Route)));

        var gmCard = new NCard(L.T("snd.gmCard"), L.T("snd.gmCardSub"));
        gmCard.Header.Controls.Add(Check(L.T("snd.on"), () => g.Enabled, v => g.Enabled = v));
#if !NO_TARGET_SUPPORT
        gmCard.Add(Check(L.T("snd.gmStopTs"), () => g.StopTargetSupportOnGm, v => g.StopTargetSupportOnGm = v).NoStretch());
#endif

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

        WithInfo(soundsCard, "sounds");
        WithInfo(gmCard, "gmRadar");

        WithInfo(masterCard, "volume");
        page.Controls.Add(masterCard);
        page.Controls.Add(soundsCard);
        page.Controls.Add(gmCard);
        return page;
    }

    /// <summary>Bir uyarının kutusu: ad, ne zaman çaldığı, varsa aç / kapat anahtarı ve ses satırı.</summary>
    private static NBox SoundEntry(string titleKey, string descriptionKey, Control? toggle, Control soundRow)
    {
        var box = new NBox();
        var title = new NLabel(L.T(titleKey), Theme.LabelStrong).Fill(160);
        box.Add(toggle == null ? FlowRow(title) : FlowRow(title, toggle));
        box.Add(Hint(L.T(descriptionKey)));
        box.Add(soundRow);
        return box;
    }

    private Control SoundRow(Func<string> getPath, Action<string> setPath, Func<int> getVol, Action<int> setVol, string name, AlertSound sound)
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
            _soundPlayer.Play(getPath(), getVol(), sound);
            AppendLog(L.F("log.soundTested", name, getVol(), _settings.Alerts.MasterVolumePercent));
        };
        return FlowRow(path.Fill(200), browse, test, VolumeSlider(getVol, setVol, 200));
    }

    private void RefreshGmWatchList() =>
        _gmWatchList.SetItems(_settings.GmRadar.WatchList.Cast<object>());
}
