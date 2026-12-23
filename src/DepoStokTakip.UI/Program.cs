using System.Diagnostics;
using System.Runtime.InteropServices;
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
                Business.Ortak.Uygulama.Ad, MessageBoxButtons.OK, MessageBoxIcon.Error);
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
        // Sayılar ve tarihler her bilgisayarda Türkçe biçimde: Windows'taki kişisel ayraç ayarları ekranları karıştırmasın
        var turkce = new System.Globalization.CultureInfo("tr-TR", useUserOverride: false);
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.CurrentCulture = turkce;
        ApplicationConfiguration.Initialize();
        DevExpress.XtraEditors.Controls.Localizer.Active = new TurkceDugmeler();
        WindowsFormsSettings.SetPerMonitorDpiAware();
        WindowsFormsSettings.DefaultFont = new Font("Segoe UI", 9.75f);
        WindowsFormsSettings.AllowRoundedWindowCorners = DevExpress.Utils.DefaultBoolean.True;
        Gorunum.TemaUygula(Entities.Kullanicilar.TemaTercihi.Acik);

        Application.ThreadException += (_, e) => { Kaydet(e.Exception); HataGoster(e.Exception); };

        // Çift tıklama tekrarlanırsa ikinci kopya açılmaz, ilki öne getirilir
        using var tek = new Mutex(true, "DepoStokTakip.TekKopya", out var ilkKopya);
        if (!ilkKopya) { AcikPencereyiOneGetir(); return; }

        // Veritabanı arka planda hazırlanır; giriş ekranı beklemeden açılır
        VeritabaniHazirligi = Task.Run(VeritabaniniHazirla);
        try { PencereDongusu(); }
        finally
        {
            VeritabaniHazirligi.Wait(TimeSpan.FromSeconds(30));
            DataAccess.VeritabaniSunucusu.Durdur();
        }
    }

    /// <summary>Giriş sırasında beklenir: sunucu açılmış ve ilk sorgu hazırlanmış olur.</summary>
    public static Task VeritabaniHazirligi { get; private set; } = Task.CompletedTask;

    private static void VeritabaniniHazirla()
    {
        try
        {
            DataAccess.VeritabaniSunucusu.BaslatGerekirse();
            using var db = DataAccess.DbBaglanti.Olustur();
            _ = db.Kullanicilar.Any();   // EF modelini şimdiden kurar
        }
        catch (Exception ex) { Kaydet(ex, "Veritabanı hazırlanamadı: "); }
    }

    private static void AcikPencereyiOneGetir()
    {
        var ben = Process.GetCurrentProcess();
        foreach (var p in Process.GetProcessesByName(ben.ProcessName))
            if (p.Id != ben.Id && p.MainWindowHandle != IntPtr.Zero)
            {
                ShowWindowAsync(p.MainWindowHandle, 9);   // küçültülmüşse geri getir
                SetForegroundWindow(p.MainWindowHandle);
                return;
            }
    }

    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr pencere);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr pencere, int komut);

    private static void PencereDongusu()
    {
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
            Business.Ortak.Uygulama.Ad, MessageBoxButtons.OK, MessageBoxIcon.Error);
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
