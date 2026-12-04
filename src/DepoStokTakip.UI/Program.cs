using DepoStokTakip.UI.Formlar;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;

namespace DepoStokTakip.UI;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Kaydet(e.ExceptionObject as Exception);
        Kaydet(null, "Başlatılıyor");
        try { Calistir(); }
        catch (Exception ex)
        {
            Kaydet(ex);
            // DevExpress'in kendisi sorunlu olabilir: düz Windows mesaj kutusu kullan
            MessageBox.Show($"Uygulama başlatılamadı:\n\n{ex.GetBaseException().GetType().Name}: {ex.GetBaseException().Message}\n\nAyrıntı: {LogYolu}",
                "depoStokTakip", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string LogYolu => Path.Combine(AppContext.BaseDirectory, "hata.log");

    private static void Kaydet(Exception? ex, string? not = null)
    {
        var satir = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {not}{ex}\n";
        foreach (var yol in new[] { LogYolu, Path.Combine(Path.GetTempPath(), "depoStokTakip-hata.log") })
            try { File.AppendAllText(yol, satir); return; } catch { /* sonraki yolu dene */ }
    }

    private static void Calistir()
    {
        ApplicationConfiguration.Initialize();
        DevExpress.XtraEditors.Controls.Localizer.Active = new TurkceDugmeler();
        WindowsFormsSettings.SetPerMonitorDpiAware();
        WindowsFormsSettings.DefaultFont = new Font("Segoe UI", 9.75f);
        WindowsFormsSettings.AllowRoundedWindowCorners = DevExpress.Utils.DefaultBoolean.True;
        Gorunum.TemaUygula(Entities.Kullanicilar.TemaTercihi.Acik);

        Application.ThreadException += (_, e) => { Kaydet(e.Exception); HataGoster(e.Exception); };

        // Veritabanı sunucusu kapalıysa açılır (bilgisayar yeniden başlayınca elle uğraşılmasın)
        try { DataAccess.VeritabaniSunucusu.BaslatGerekirse(); }
        catch (Exception ex) { Kaydet(ex, "Veritabanı sunucusu başlatılamadı: "); }

        while (true)
        {
            using var giris = new GirisFormu();
            if (giris.ShowDialog() != DialogResult.OK || Oturum.Kullanici is null) return;

            Gorunum.IkonBaglariniTemizle();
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

/// <summary>Mesaj kutusu düğmelerini Türkçe yazar (kalıtımla hazır metinleri ezer).</summary>
internal sealed class TurkceDugmeler : DevExpress.XtraEditors.Controls.Localizer
{
    public override string GetLocalizedString(DevExpress.XtraEditors.Controls.StringId id) => id switch
    {
        DevExpress.XtraEditors.Controls.StringId.XtraMessageBoxYesButtonText => "Evet",
        DevExpress.XtraEditors.Controls.StringId.XtraMessageBoxNoButtonText => "Hayır",
        DevExpress.XtraEditors.Controls.StringId.XtraMessageBoxOkButtonText => "Tamam",
        DevExpress.XtraEditors.Controls.StringId.XtraMessageBoxCancelButtonText => "Vazgeç",
        _ => base.GetLocalizedString(id)
    };
}
