using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Cariler;
using DepoStokTakip.Entities.Urunler;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Kartlar;

/// <summary>İplik ve cari kartlarının ekleme / düzenleme / pasife alma kuralları.</summary>
public class KartServisi(DepoDbContext db)
{
    /// <summary>12 haneden EAN-13 barkodu üretir (son hane kontrol hanesi).</summary>
    public static string Ean13(string onIki)
    {
        if (onIki.Length != 12 || !onIki.All(char.IsAsciiDigit)) throw new ArgumentException("12 rakam gerekli.", nameof(onIki));
        var toplam = onIki.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum();
        return onIki + (10 - toplam % 10) % 10;
    }

    public async Task<Sonuc<IplikUrunu>> IplikKaydetAsync(IplikUrunu u, CancellationToken ct = default)
    {
        u.Sku = u.Sku.Trim().ToUpperInvariant();
        u.Barkod = u.Barkod.Trim();
        u.Numara = u.Numara.Trim();
        u.Harman = u.Harman.Trim();
        if (u.Sku.Length == 0 || u.Numara.Length == 0 || u.Harman.Length == 0)
            return Sonuc<IplikUrunu>.Hata("Kod, numara ve harman zorunlu.");
        if (u.BobinKg <= 0 || u.KolidekiBobin <= 0) return Sonuc<IplikUrunu>.Hata("Bobin ağırlığı ve kolideki bobin sıfırdan büyük olmalı.");
        if (u.MinStok < 0 || (u.MaxStok > 0 && u.MaxStok < u.MinStok)) return Sonuc<IplikUrunu>.Hata("Azami stok, asgari stoktan küçük olamaz.");
        if (!await db.Kategoriler.AnyAsync(k => k.Id == u.KategoriId, ct)) return Sonuc<IplikUrunu>.Hata("Elyaf grubu seçin.");
        if (u.Barkod.Length == 0) u.Barkod = Ean13("869" + Random.Shared.NextInt64(100_000_000, 999_999_999));
        if (await db.Urunler.AnyAsync(x => x.Id != u.Id && (x.Sku == u.Sku || x.Barkod == u.Barkod), ct))
            return Sonuc<IplikUrunu>.Hata("Bu kod veya barkod başka bir üründe kullanılıyor.");

        u.Ad = $"{u.NumaraMetni} {u.Harman} {u.EgirmeAdi}" + (u.Renk is "Ham" or "" ? "" : $" {u.Renk}");
        u.GuncellemeTarihi = DateTime.UtcNow;
        if (u.Id == 0) db.Urunler.Add(u); else db.Urunler.Update(u);
        await db.SaveChangesAsync(ct);
        return Sonuc<IplikUrunu>.Tamam(u, $"{u.Sku} kaydedildi.");
    }

    /// <summary>Silme yok: geçmiş hareketler bozulmasın diye kart pasife alınır. Stoğu olan iplik kapatılamaz.</summary>
    public async Task<Sonuc> IplikPasifeAlAsync(int urunId, CancellationToken ct = default)
    {
        var u = await db.Urunler.FirstOrDefaultAsync(x => x.Id == urunId, ct);
        if (u is null) return Sonuc.Hata("Ürün bulunamadı.");
        if (await db.StokKayitlari.AnyAsync(s => s.UrunId == urunId && s.Miktar > 0, ct)) return Sonuc.Hata("Stoğu olan iplik pasife alınamaz.");
        u.PasifeAl();
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{u.Sku} pasife alındı.");
    }

    public async Task<Sonuc> CariKaydetAsync(Cari c, CancellationToken ct = default)
    {
        c.Kod = c.Kod.Trim().ToUpperInvariant();
        c.Unvan = c.Unvan.Trim();
        if (c.Kod.Length == 0 || c.Unvan.Length == 0) return Sonuc.Hata("Kod ve ünvan zorunlu.");
        if (await db.Cariler.AnyAsync(x => x.Id != c.Id && x.Kod == c.Kod, ct)) return Sonuc.Hata("Bu cari kodu kullanılıyor.");
        c.GuncellemeTarihi = DateTime.UtcNow;
        if (c.Id == 0) db.Cariler.Add(c); else db.Cariler.Update(c);
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{c.Unvan} kaydedildi.");
    }

    public async Task<Sonuc> CariPasifeAlAsync(int cariId, CancellationToken ct = default)
    {
        var c = await db.Cariler.FirstOrDefaultAsync(x => x.Id == cariId, ct);
        if (c is null) return Sonuc.Hata("Cari bulunamadı.");
        c.PasifeAl();
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{c.Unvan} pasife alındı.");
    }
}
