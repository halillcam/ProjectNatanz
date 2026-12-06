using ProjectNatanz.App.Ui;

namespace ProjectNatanz.App;

/// <summary>Arayüz dili seçimi: iki seçici (sol menü + Ayarlar) senkron; değişiklik yeniden başlatınca uygulanır.</summary>
public sealed partial class MainForm
{
    private readonly List<NSegmented> _languageSelectors = new();
    private bool _syncingLanguage;

    private void BindLanguageSelector(NSegmented selector)
    {
        selector.SelectedIndex = Math.Max(0, Array.IndexOf(L.Codes, L.Language));
        selector.SelectedIndexChanged += (_, _) => OnLanguageSelected(selector.SelectedIndex);
        _languageSelectors.Add(selector);
    }

    private void OnLanguageSelected(int index)
    {
        if (_syncingLanguage || index < 0 || index >= L.Codes.Length) return;
        string code = L.Codes[index];
        _syncingLanguage = true;
        foreach (var selector in _languageSelectors)
            selector.SelectedIndex = index;
        _syncingLanguage = false;
        if (code == _settings.Language) return;

        _settings.Language = code;
        SaveSettings(manual: false);
        L.Apply(code); // bildirim yeni dilde görünsün
        if (NDialog.Confirm(this, AppTitle, L.T("dlg.langRestart"), L.T("dlg.yes"), L.T("dlg.no")))
        {
            _exitRequested = false;
            Application.Restart();
            Environment.Exit(0);
        }
    }
}
