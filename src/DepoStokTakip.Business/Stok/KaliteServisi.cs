using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Stok;

public record LotYeri(int GozId, string GozKodu, decimal Miktar, bool Karantinada);

public record LotSevki(string Musteri, decimal Miktar, DateTime SonTarih);

public record LotAnalizi(int UrunId, string UrunAdi, string LotNo, List<LotYeri> Yerler,
    List<LotSevki> Sevkler, List<(string LotNo, decimal Miktar)> TemizLotlar)
{
    public decimal Serbest => Yerler.Where(y => !y.Karantinada).Sum(y => y.Miktar);
    public decimal Karantinada => Yerler.Where(y => y.Karantinada).Sum(y => y.Miktar);
    public decimal SevkEdilen => Sevkler.Sum(s => s.Miktar);
}

/// <summary>
/// Bozuk / ton farklı iplik senaryosu: lot nerede, kime gitti, yerine hangi lot verilebilir;
/// şüpheli lot iade-2. kalite alanına (karantina) taşınır ve toplama listelerine girmez.
/// </summary>
public class KaliteServisi(DepoDbContext db, StokHareketServisi stok)
{
    public async Task<LotAnalizi?> LotAnaliziAsync(int urunId, string lotNo, CancellationToken ct = default)
    {
        var urun = await db.Urunler.AsNoTracking().FirstOrDefaultAsync(u => u.Id == urunId, ct);
        if (urun is null) return null;

        var kayitlar = await db.StokKayitlari.AsNoTracking()
            .Include(s => s.Goz).ThenInclude(g => g!.Raf).ThenInclude(r => r!.Bolge)
            .Where(s => s.UrunId == urunId && s.Miktar > 0).ToListAsync(ct);
        bool Karantina(StokKaydi s) => s.Goz!.Raf!.Bolge!.Tip == BolgeTipi.Iade;

        var cikislar = await db.StokHareketleri.AsNoTracking().OfType<CikisHareketi>()
            .Where(h => h.UrunId == urunId && h.LotNo == lotNo).ToListAsync(ct);
        var cariler = await db.Cariler.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Unvan, ct);
        var sevkler = cikislar.GroupBy(h => h.MusteriId)
            .Select(g => new LotSevki(g.Key is { } id && cariler.TryGetValue(id, out var unvan) ? unvan : "Müşteri belirtilmemiş",
                g.Sum(h => h.Miktar), g.Max(h => h.Tarih)))
            .OrderByDescending(s => s.Miktar).ToList();

        return new LotAnalizi(urunId, urun.Ad, lotNo,
            kayitlar.Where(s => s.LotNo == lotNo).Select(s => new LotYeri(s.GozId, s.Goz!.Kod, s.Miktar, Karantina(s)))
                .OrderBy(y => y.GozKodu).ToList(),
            sevkler,
            kayitlar.Where(s => s.LotNo != lotNo && !Karantina(s)).GroupBy(s => s.LotNo)
                .Select(g => (g.Key, g.Sum(s => s.Miktar))).OrderByDescending(l => l.Item2).ToList());
    }

    /// <summary>Lotun serbest stoğunu karantina gözlerine transfer eder.</summary>
    public async Task<Sonuc> KarantinayaAlAsync(int urunId, string lotNo, int? kullaniciId, string neden, CancellationToken ct = default)
    {
        var analiz = await LotAnaliziAsync(urunId, lotNo, ct);
        if (analiz is null) return Sonuc.Hata("Ürün bulunamadı.");
        var serbest = analiz.Yerler.Where(y => !y.Karantinada).ToList();
        if (serbest.Count == 0) return Sonuc.Hata("Bu lotta karantinaya alınacak serbest stok yok.");

        var hedefler = await db.Gozler.Where(g => g.AktifMi && !g.Kilitli && g.Raf!.Bolge!.Tip == BolgeTipi.Iade)
            .OrderBy(g => g.Kod).Select(g => g.Id).ToListAsync(ct);
        if (hedefler.Count == 0) return Sonuc.Hata("İade / karantina bölgesinde göz tanımlı değil.");

        for (var i = 0; i < serbest.Count; i++)
        {
            var sonuc = await stok.UygulaAsync(new TransferHareketi
            {
                UrunId = urunId, LotNo = lotNo, Miktar = serbest[i].Miktar, KaynakGozId = serbest[i].GozId,
                HedefGozId = hedefler[i % hedefler.Count], KullaniciId = kullaniciId, Aciklama = "Karantina: " + neden
            }, ct);
            if (!sonuc.Basarili) return Sonuc.Hata(sonuc.Mesaj);
        }
        return Sonuc.Tamam($"{lotNo} lotundan {serbest.Sum(y => y.Miktar):#,##0.##} kg karantinaya alındı.");
    }
}
