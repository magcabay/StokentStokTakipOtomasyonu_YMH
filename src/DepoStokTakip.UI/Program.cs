using DepoStokTakip.UI.Formlar;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;

namespace DepoStokTakip.UI;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        WindowsFormsSettings.SetPerMonitorDpiAware();
        WindowsFormsSettings.DefaultFont = new Font("Segoe UI", 9.75f);
        WindowsFormsSettings.AllowRoundedWindowCorners = DevExpress.Utils.DefaultBoolean.True;
        Gorunum.TemaUygula(Entities.Kullanicilar.TemaTercihi.Acik);

        Application.ThreadException += (_, e) => HataGoster(e.Exception);

        while (true)
        {
            using var giris = new GirisFormu();
            if (giris.ShowDialog() != DialogResult.OK || Oturum.Kullanici is null) return;

            Gorunum.TemaUygula(Oturum.Kullanici.Tema);
            using var ana = new AnaForm();
            Application.Run(ana);
            if (!ana.CikisYapildi) return;   // "Çıkış yap" denirse tekrar giriş ekranı
            Oturum.Kapat();
        }
    }

    public static void HataGoster(Exception ex) =>
        XtraMessageBox.Show(
            $"Beklenmeyen bir hata oluştu.\n\n{ex.GetBaseException().Message}",
            "depoStokTakip", MessageBoxButtons.OK, MessageBoxIcon.Error);
}
