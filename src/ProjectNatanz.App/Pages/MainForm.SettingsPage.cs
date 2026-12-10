using System.Diagnostics;
using ProjectNatanz.App.Ui;

namespace ProjectNatanz.App;

/// <summary>10. Ayarlar &amp; Hakkında sayfası.</summary>
public sealed partial class MainForm
{
    private readonly NLabel _settingsPathLabel = new("", Theme.Mono, Theme.OnSurface) { Wrap = true };
    private readonly NLabel _profilePathLabel = new("", Theme.Mono, Theme.OnSurface) { Wrap = true };

    private Control BuildSettingsPage()
    {
        var page = NewPage(L.T("set.title"), L.T("set.subtitle"));

        var langCard = new NCard(L.T("set.langCard"));
        var lang = new NSegmented(new[] { "Türkçe", "English", "العربية" }, new[] { Theme.PrimaryContainer, Theme.PrimaryContainer, Theme.PrimaryContainer });
        BindLanguageSelector(lang);
        langCard.Add(lang.NoStretch());
        langCard.Add(Hint(L.T("set.langHint")));

        var uiCard = new NCard(L.T("set.uiCard"));
        var collapse = new NToggle(L.T("set.collapseSidebar"), _sidebar.Collapsed);
        collapse.CheckedChanged += (_, _) => _sidebar.Collapsed = collapse.Checked;
        _sidebarCollapsedToggle = () => collapse.Checked = _sidebar.Collapsed;
        uiCard.Add(collapse.NoStretch());
        uiCard.Add(Hint(L.T("set.uiHint")));

        var filesCard = new NCard(L.T("set.filesCard"), L.T("set.filesCardSub"));
        filesCard.Add(Field(L.T("set.settingsFile"), _settingsPathLabel));
        filesCard.Add(Field(L.T("set.profileFile"), _profilePathLabel));
        var save = new NButton(L.T("act.save"), Glyphs.Save, ButtonKind.Primary);
        save.Click += (_, _) => SaveSettings(manual: true);
        var open = new NButton(L.T("set.openFolder"), Glyphs.Folder);
        open.Click += (_, _) =>
        {
            try
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(SettingsFile)) ?? AppContext.BaseDirectory;
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                AppendLog(L.F("log.openFolderFailed", ex.Message));
            }
        };
        filesCard.Add(FlowRow(save, open));
        RefreshSettingsPageInfo();

        var aboutCard = new NCard(L.T("set.aboutCard"));
        var brand = new NBrandBlock(L.T("app.title"), L.T("app.version"), L.T("set.aboutTagline"));
        aboutCard.Add(brand);
        aboutCard.Add(Hint(L.T("set.aboutText")));
        aboutCard.Add(FlowRow(
            new NPill($".NET {Environment.Version.Major}.{Environment.Version.Minor}", Theme.Info),
            new NPill(Environment.Is64BitProcess ? "x64" : "x86", Theme.OnSurfaceVariant),
            new NPill("vSRO 1.188", Theme.Primary)));

        aboutCard.Add(Lbl(L.T("set.links")));
        var gh = new NSocialLink("github", "GitHub", "github.com/halillcam") { Url = "https://github.com/halillcam" };
        var yt = new NSocialLink("youtube", "YouTube", "youtube.com/@natanzvideos") { Url = "https://www.youtube.com/@natanzvideos" };
        var dc = new NSocialLink("discord", "Discord", "natanzdev.") { CopyText = "natanzdev.", CopiedText = L.T("set.linkCopied") };
        foreach (var link in new[] { gh, yt, dc })
            link.Failed += msg => AppendLog(L.F("set.linkOpenFailed", msg));
        aboutCard.Add(FlowRow(gh, yt, dc));

        WithInfo(langCard, "language");
        WithInfo(uiCard, "sidebar");
        WithInfo(filesCard, "files");
        page.Controls.Add(CardRow(langCard.Weight(1, 300), uiCard.Weight(1, 300)));
        page.Controls.Add(filesCard);
        page.Controls.Add(aboutCard);
        return page;
    }

    private void RefreshSettingsPageInfo()
    {
        _settingsPathLabel.Text = Path.GetFullPath(SettingsFile);
        string name = _game.Me.Name;
        _profilePathLabel.Text = string.IsNullOrWhiteSpace(name)
            ? L.T("set.profileNone")
            : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(SettingsFile)) ?? "", "profiles", $"{name}.json"));
    }
}
