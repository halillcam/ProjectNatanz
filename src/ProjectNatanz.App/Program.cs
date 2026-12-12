using ProjectNatanz.App.Ui;

namespace ProjectNatanz.App;

static class Program
{
    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static void Main()
    {
        // To customize application configuration such as set high DPI settings or default font,
        // see https://aka.ms/applicationconfiguration.
        ApplicationConfiguration.Initialize();

        // Dil, arayüz kurulmadan önce seçilir (metinler oluşturulurken okunur; Arapça RTL düzeni açar).
        try
        {
            var saved = ProjectNatanz.Core.Config.BotSettings.Load("settings.json");
            L.Apply(saved.Language);
            Theme.Apply(ProjectNatanz.App.Ui.Theme.OverrideId() ?? saved.Theme);
        }
        catch { L.Apply("tr"); }

        // Arayüz thread'inde beklenmeyen hata bota zarar vermesin: kaydet, devam et.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ProjectNatanz.Core.Platform.DiagnosticsLog.Error("Arayüz hatası", e.Exception);

        // Özel kontroller piksel ölçülerini DPI'a göre ölçekler; form oluşturulmadan önce ayarlanmalı.
        using (var g = Graphics.FromHwnd(IntPtr.Zero))
            Theme.InitScale((int)Math.Round(g.DpiX));
        // Fare tekerleği imlecin altındaki listeyi/sayfayı kaydırır (odaktaki kontrolü değil).
        Application.AddMessageFilter(new WheelMessageFilter());

        Application.Run(new MainForm());
    }
}
