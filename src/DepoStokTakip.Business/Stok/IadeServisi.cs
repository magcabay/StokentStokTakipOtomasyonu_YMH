using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Stok;

/// <summary>Müşteri iadesi: sağlam mal stoğa döner, şüpheli mal karantina (iade) bölgesine alınır.</summary>
public class IadeServisi(DepoDbContext db, StokHareketServisi stok)
{
    public async Task<Sonuc> KabulEtAsync(string barkodVeyaKod, string lotNo, decimal kg, int? musteriId, bool saglam,
        string neden, int? kullaniciId, CancellationToken ct = default)
    {
        var urun = await new StokSorguServisi(db).BarkodlaBulAsync(barkodVeyaKod, ct);
        if (urun is null) return Sonuc.Hata("Barkod bulunamadı.");
        var lot = lotNo.Trim().ToUpperInvariant();

        var gozler = db.Gozler.Where(g => g.AktifMi && !g.Kilitli);
        int? hedef;
        if (!saglam)
            hedef = await gozler.Where(g => g.Raf!.Bolge!.Tip == BolgeTipi.Iade).OrderBy(g => g.Kod).Select(g => (int?)g.Id).FirstOrDefaultAsync(ct);
        else
        {
            // Aynı lotun durduğu göz, yoksa ilk boş stok gözü: lotlar bir arada kalsın
            hedef = await db.StokKayitlari.Where(s => s.UrunId == urun.Id && s.LotNo == lot && s.Goz!.Raf!.Bolge!.Tip == BolgeTipi.Normal)
                        .Select(s => (int?)s.GozId).FirstOrDefaultAsync(ct)
                    ?? await gozler.Where(g => g.Raf!.Bolge!.Tip == BolgeTipi.Normal && !db.StokKayitlari.Any(s => s.GozId == g.Id && s.Miktar > 0))
                        .OrderBy(g => g.Kod).Select(g => (int?)g.Id).FirstOrDefaultAsync(ct);
        }
        if (hedef is null) return Sonuc.Hata("Uygun göz bulunamadı.");

        var sonuc = await stok.UygulaAsync(new IadeHareketi
        {
            UrunId = urun.Id, LotNo = lot, Miktar = kg, HedefGozId = hedef.Value, MusteriId = musteriId,
            IadeNedeni = neden, Aciklama = neden, KullaniciId = kullaniciId
        }, ct);
        if (!sonuc.Basarili) return Sonuc.Hata(sonuc.Mesaj);
        var kod = await db.Gozler.Where(g => g.Id == hedef).Select(g => g.Kod).FirstAsync(ct);
        return Sonuc.Tamam($"İade {kod} gözüne alındı ({(saglam ? "stoğa döndü" : "karantinada")}).");
    }
}
