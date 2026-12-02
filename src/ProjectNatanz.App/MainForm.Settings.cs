namespace ProjectNatanz.App;

/// <summary>Ayar / karakter profili yükleme, UI senkronu ve otomatik kayıt.</summary>
public sealed partial class MainForm
{
    private void LoadCharacterProfile(string charName)
    {
        _loadedProfileChar = charName;
        try
        {
            bool existed = _settings.LoadOrCreateCharacterProfile(SettingsFile, charName, out string profilePath);
            if (existed)
            {
                SyncUiFromSettings();
                _settings.Save(SettingsFile);
                AppendLog(L.F("log.profileLoaded", profilePath));
            }
            else
            {
                AppendLog(L.F("log.profileCreated", profilePath));
            }
            RefreshSettingsPageInfo();
        }
        catch (Exception ex)
        {
            AppendLog(L.F("log.profileFailed", ex.Message));
        }
    }

    private void SyncUiFromSettings()
    {
        _suppressAutoSave = true;
        try
        {
            foreach (var sync in _syncUiFromSettings)
                sync();

#if !NO_TARGET_SUPPORT
            RefreshHotkeyUi();
#endif
            RefreshGmWatchList();
            RefreshCommandersList();
            RefreshResTargetList();
            RefreshResSkillsCombo();
#if !NO_TARGET_SUPPORT
            RefreshTargetMasters();
#endif
            RefreshSkillLists();
            RefreshPotCombos();
            SyncAreaUi();
#if !NO_TARGET_SUPPORT
            _targetSupport.NotifyHotkeyConfigChanged();
#endif
        }
        finally
        {
            _suppressAutoSave = false;
        }
    }

    private void AutoSaveSettings()
    {
        if (_suppressAutoSave) return;
        SaveSettings(manual: false);
    }

    private void SaveSettings(bool manual)
    {
        try
        {
            string? profilePath = _settings.SaveAll(SettingsFile, _game.Me.Name);
            if (manual)
            {
                string info = profilePath != null
                    ? $"{SettingsFile} + {Path.GetFileName(profilePath)}"
                    : SettingsFile;
                AppendLog(L.F("log.settingsSaved", info));
            }
        }
        catch (Exception ex)
        {
            AppendLog(L.F("log.settingsSaveFailed", ex.Message));
        }
    }
}
