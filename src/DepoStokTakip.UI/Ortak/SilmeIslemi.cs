using DepoStokTakip.Business.Silme;
using DepoStokTakip.DataAccess;
using DevExpress.XtraEditors;

namespace DepoStokTakip.UI.Ortak;

/// <summary>
/// Bütün ekranların ortak silme ve geri alma akışı. Neyin silindiğini bilmez; kuralı <see cref="IKayitSilici"/> söyler.
/// </summary>
public static class SilmeIslemi
{
    /// <summary>Ne olacağını (silme / pasife alma) önce sorar. Kayıt kaldırıldıysa true döner.</summary>
    public static async Task<bool> SilAsync(Control sahip, Func<DepoDbContext, IKayitSilici> silici, int id)
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var s = silici(db);
            var soru = await s.SilmeSorusuAsync(id);
            if (!soru.Basarili) { Arayuz.Hata(sahip, soru.Mesaj); return false; }
            if (!Arayuz.Onay(sahip, soru.Mesaj)) return false;
            var sonuc = await s.SilAsync(id);
            if (!sonuc.Basarili) { Arayuz.Hata(sahip, sonuc.Mesaj); return false; }
            XtraMessageBox.Show(sahip.FindForm(), sonuc.Mesaj, "Tamam");
            return true;
        }
        catch (Exception ex) { Arayuz.Hata(sahip, ex.GetBaseException().Message); return false; }
    }

    /// <summary>Pasife alınmış kayıtlardan birini yeniden etkinleştirir.</summary>
    public static async Task<bool> GeriAlAsync(Control sahip, Func<DepoDbContext, IKayitSilici> silici, string baslik)
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var s = silici(db);
            var pasifler = await s.PasiflerAsync();
            if (pasifler.Count == 0) { XtraMessageBox.Show(sahip.FindForm(), "Pasif kayıt yok.", baslik); return false; }
            var liste = Giris.Liste(pasifler.Select(p => new Secenek(p.Id, p.Ad)));
            return Pencere.Goster(sahip, baslik, 460, 170, Giris.Form(DockStyle.Fill, 420, ($"{pasifler.Count} kayıt", liste)), "Geri al",
                () => s.GeriAlAsync(Giris.Deger<int>(liste)));
        }
        catch (Exception ex) { Arayuz.Hata(sahip, ex.GetBaseException().Message); return false; }
    }
}
