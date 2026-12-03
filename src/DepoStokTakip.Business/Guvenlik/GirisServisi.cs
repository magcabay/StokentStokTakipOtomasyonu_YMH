using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.Entities.Ortak;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Guvenlik;

public class GirisServisi(DepoDbContext db)
{
    public async Task<Sonuc<Kullanici>> GirisYapAsync(string kullaniciAdi, string sifre, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(kullaniciAdi) || string.IsNullOrEmpty(sifre))
            return Sonuc<Kullanici>.Hata("Kullanıcı adı ve şifre girin.");

        var kullanici = await db.Kullanicilar
            .FirstOrDefaultAsync(k => k.KullaniciAdi == kullaniciAdi.Trim().ToLower() && k.AktifMi, ct);

        // Kullanıcı yoksa da aynı mesaj: hangi kullanıcı adlarının var olduğu sızdırılmaz
        if (kullanici is null || !SifreServisi.Dogrula(sifre, kullanici.SifreOzeti, kullanici.SifreTuzu))
            return Sonuc<Kullanici>.Hata("Kullanıcı adı veya şifre hatalı.");

        kullanici.SonGirisTarihi = DateTime.UtcNow;
        db.IslemLoglari.Add(new IslemLogu { KullaniciId = kullanici.Id, Islem = "Giriş" });
        await db.SaveChangesAsync(ct);
        return Sonuc<Kullanici>.Tamam(kullanici);
    }

    public async Task<Sonuc<Kullanici>> KullaniciOlusturAsync(string kullaniciAdi, string adSoyad, string sifre,
        KullaniciRolu rol, CancellationToken ct = default)
    {
        kullaniciAdi = kullaniciAdi.Trim().ToLower();
        if (kullaniciAdi.Length < 3) return Sonuc<Kullanici>.Hata("Kullanıcı adı en az 3 karakter olmalı.");
        if (sifre.Length < 6) return Sonuc<Kullanici>.Hata("Şifre en az 6 karakter olmalı.");
        if (await db.Kullanicilar.AnyAsync(k => k.KullaniciAdi == kullaniciAdi, ct))
            return Sonuc<Kullanici>.Hata("Bu kullanıcı adı zaten kullanılıyor.");

        var (ozet, tuz) = SifreServisi.Ozetle(sifre);
        var k = new Kullanici { KullaniciAdi = kullaniciAdi, AdSoyad = adSoyad, Rol = rol, SifreOzeti = ozet, SifreTuzu = tuz };
        db.Kullanicilar.Add(k);
        await db.SaveChangesAsync(ct);
        return Sonuc<Kullanici>.Tamam(k);
    }

    public async Task TemaKaydetAsync(int kullaniciId, TemaTercihi tema, CancellationToken ct = default)
    {
        var k = await db.Kullanicilar.FindAsync([kullaniciId], ct);
        if (k is null) return;
        k.Tema = tema;
        await db.SaveChangesAsync(ct);
    }
}
