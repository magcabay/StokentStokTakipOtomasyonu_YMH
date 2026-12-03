using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Kullanicilar;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Guvenlik;

public class KullaniciServisi(DepoDbContext db)
{
    public async Task<Sonuc> SifreDegistirAsync(int kullaniciId, string eski, string yeni, CancellationToken ct = default)
    {
        var k = await db.Kullanicilar.FirstOrDefaultAsync(x => x.Id == kullaniciId, ct);
        if (k is null || !SifreServisi.Dogrula(eski, k.SifreOzeti, k.SifreTuzu)) return Sonuc.Hata("Mevcut şifre hatalı.");
        if (yeni.Length < 6) return Sonuc.Hata("Yeni şifre en az 6 karakter olmalı.");
        (k.SifreOzeti, k.SifreTuzu) = SifreServisi.Ozetle(yeni);
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam("Şifre değiştirildi.");
    }

    /// <summary>Yönetici kendini kapatamaz; sistemde en az bir aktif yönetici kalır.</summary>
    public async Task<Sonuc> AktiflikDegistirAsync(int hedefId, int islemYapanId, CancellationToken ct = default)
    {
        var yapan = await db.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(x => x.Id == islemYapanId, ct);
        if (yapan?.Rol != KullaniciRolu.Yonetici) return Sonuc.Hata("Bu işlem için yönetici yetkisi gerekli.");
        if (hedefId == islemYapanId) return Sonuc.Hata("Kendi hesabınızı kapatamazsınız.");
        var k = await db.Kullanicilar.FirstOrDefaultAsync(x => x.Id == hedefId, ct);
        if (k is null) return Sonuc.Hata("Kullanıcı bulunamadı.");
        if (k.AktifMi) k.PasifeAl(); else k.AktifEt();
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{k.KullaniciAdi} {(k.AktifMi ? "etkinleştirildi" : "kapatıldı")}.");
    }
}
