using ProjectNatanz.App.Ui;

namespace ProjectNatanz.App;

/// <summary>Güncellemeden sonraki ilk açılışta "Yenilikler" penceresini bir kez gösterir.</summary>
public sealed partial class MainForm
{
    private static string LastVersionFile => Path.Combine(AppContext.BaseDirectory, "last_version.txt");

    private void ShowWhatsNewOnce()
    {
        string current = L.T("app.version");
        try
        {
            string seen = File.Exists(LastVersionFile) ? File.ReadAllText(LastVersionFile).Trim() : "";
            if (seen == current) return;
            File.WriteAllText(LastVersionFile, current);
        }
        catch (IOException)
        {
            return;
        }
        catch (UnauthorizedAccessException)
        {
            return;
        }
        NDialog.WhatsNew(this, L.T("app.title"), current, L.T("whatsnew.title"), L.T("whatsnew.body"), L.T("whatsnew.ok"));
    }
}
