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

        // Özel kontroller piksel ölçülerini DPI'a göre ölçekler; form oluşturulmadan önce ayarlanmalı.
        using (var g = Graphics.FromHwnd(IntPtr.Zero))
            Theme.InitScale((int)Math.Round(g.DpiX));
        // Fare tekerleği imlecin altındaki listeyi/sayfayı kaydırır (odaktaki kontrolü değil).
        Application.AddMessageFilter(new WheelMessageFilter());

        Application.Run(new MainForm());
    }
}
