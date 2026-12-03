using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.Entities.Urunler;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Stok;

public enum StokDurumu { Normal, Azaliyor, Kritik, Tukendi }

public record StokListeSatiri(int UrunId, string Sku, string Barkod, string Ad, string Kategori, Birim Birim,
    decimal Miktar, decimal MinStok, decimal Deger, IplikUrunu? Iplik = null)
{
    public StokDurumu Durum => StokSorguServisi.DurumBelirle(Miktar, MinStok);
}

public record GozStokSatiri(string GozKodu, string LotNo, DateOnly? Skt, decimal Miktar);

public record HareketSatiri(DateTime Tarih, HareketTuru Tur, decimal Miktar, string HareketNo);

/// <summary>Stok ekranının okuma sorguları. Stoğu değiştirmez (değiştirmek için StokHareketServisi).</summary>
public class StokSorguServisi(DepoDbContext db)
{
    /// <summary>Minimumun %25 üstüne kadar "azalıyor" sayılır.</summary>
    public static StokDurumu DurumBelirle(decimal miktar, decimal minStok) =>
        miktar <= 0 ? StokDurumu.Tukendi
        : minStok > 0 && miktar < minStok ? StokDurumu.Kritik
        : minStok > 0 && miktar < minStok * 1.25m ? StokDurumu.Azaliyor
        : StokDurumu.Normal;

    public async Task<List<StokListeSatiri>> ListeAsync(CancellationToken ct = default)
    {
        var satirlar = await db.Urunler.Where(u => u.AktifMi)
            .OrderBy(u => u.Ad)
            .Select(u => new
            {
                u.Id, u.Sku, u.Barkod, u.Ad, Kategori = u.Kategori!.Ad, u.Birim, u.MinStok, u.BirimFiyat,
                Miktar = db.StokKayitlari.Where(s => s.UrunId == u.Id).Sum(s => s.Miktar)
            })
            .ToListAsync(ct);

        var iplikler = await db.Urunler.AsNoTracking().OfType<IplikUrunu>().ToDictionaryAsync(i => i.Id, ct);
        return satirlar.Select(u => new StokListeSatiri(u.Id, u.Sku, u.Barkod, u.Ad, u.Kategori, u.Birim,
            u.Miktar, u.MinStok, u.Miktar * u.BirimFiyat, iplikler.GetValueOrDefault(u.Id))).ToList();
    }

    public async Task<List<GozStokSatiri>> GozDagilimiAsync(int urunId, CancellationToken ct = default)
    {
        var satirlar = await db.StokKayitlari.Where(s => s.UrunId == urunId && s.Miktar > 0)
            .Select(s => new { s.Goz!.Kod, s.LotNo, s.Skt, s.Miktar })
            .ToListAsync(ct);
        return satirlar.OrderBy(s => s.Skt ?? DateOnly.MaxValue).ThenBy(s => s.Kod)
            .Select(s => new GozStokSatiri(s.Kod, s.LotNo, s.Skt, s.Miktar)).ToList();
    }

    public async Task<List<HareketSatiri>> SonHareketlerAsync(int urunId, int adet = 20, CancellationToken ct = default)
    {
        var hareketler = await db.StokHareketleri.AsNoTracking().Where(h => h.UrunId == urunId)
            .OrderByDescending(h => h.Tarih).Take(adet).ToListAsync(ct);
        return hareketler.Select(h => new HareketSatiri(h.Tarih, h.Tur, h.Miktar, h.HareketNo)).ToList();
    }

    public Task<Urun?> BarkodlaBulAsync(string barkodVeyaSku, CancellationToken ct = default)
    {
        var kod = barkodVeyaSku.Trim();
        if (kod.StartsWith("PLT-", StringComparison.OrdinalIgnoreCase))   // palet etiketi: girişteki üründen bulunur
        {
            var aciklama = "Palet " + kod.ToUpperInvariant();
            return db.StokHareketleri.Where(h => h.Aciklama == aciklama).Select(h => h.Urun).FirstOrDefaultAsync(ct);
        }
        return db.Urunler.FirstOrDefaultAsync(u => u.AktifMi && (u.Barkod == kod || u.Sku == kod), ct);
    }
}
