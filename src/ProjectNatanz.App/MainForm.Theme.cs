using ProjectNatanz.App.Ui;

namespace ProjectNatanz.App;

/// <summary>Tema seçimi: üst çubuktaki palet düğmesi kısa bir liste açar; seçim kaydedilir ve hemen uygulanır.</summary>
public sealed partial class MainForm
{
    private static string ThemeName(string id) => id switch
    {
        "natanz" => "Project Natanz",
        "github" => "GitHub Dark",
        "dracula" => "Dracula",
        "nord" => "Nord",
        "onedark" => "One Dark",
        "tokyo" => "Tokyo Night",
        "catppuccin" => "Catppuccin",
        "monokai" => "Monokai",
        "gruvbox" => "Gruvbox",
        "solarized" => "Solarized Dark",
        "silkroad" => L.T("theme.silkroad"),
        "light" => L.T("theme.light"),
        _ => id,
    };

    private void InitThemePicker()
    {
        var combo = _statusBar.ThemeCombo;
        combo.Prefix = L.T("theme.label");
        combo.SetItems(Theme.Themes.Select(t => (object)ThemeName(t.Id)), Array.FindIndex(Theme.Themes, t => t.Id == Theme.CurrentThemeId));
        combo.SelectedIndexChanged += (_, _) =>
        {
            if (combo.SelectedIndex < 0) return;
            OnThemeSelected(Theme.Themes[combo.SelectedIndex].Id);
        };
        _infoTip.SetToolTip(combo, L.T("theme.tooltip"));
    }

    /// <summary>Temayı yeniden başlatmadan uygular: renk eşlemesi açık kontrol ağacına işlenir ve her şey yeniden çizilir.</summary>
    private void ApplyThemeLive(string id)
    {
        var map = ThemeRemap.Switch(id);
        SuspendLayout();
        try
        {
            ThemeRemap.Apply(this, map);
            ThemeRemap.RemapMenu(_trayIcon.ContextMenuStrip!, map);
        }
        finally
        {
            ResumeLayout(true);
        }
        _statusBar.ThemeCombo.SelectedIndex = Array.FindIndex(Theme.Themes, t => t.Id == Theme.CurrentThemeId);
        Theme.ApplyDarkTitleBar(Handle);
        Invalidate(true);
        foreach (var host in _pages) host.Invalidate(true);
    }

    private void OnThemeSelected(string id)
    {
        if (id == Theme.CurrentThemeId) return;
        _settings.Theme = id;
        SaveSettings(manual: false);
        ApplyThemeLive(id);
    }
}
