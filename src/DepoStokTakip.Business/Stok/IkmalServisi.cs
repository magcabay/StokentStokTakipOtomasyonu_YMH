using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Stok;

public record IkmalGorevi(int UrunId, string Iplik, string Lot, int KaynakGozId, string Kaynak, int HedefGozId, string Hedef,
    decimal Kg, decimal ToplamaGozundeKg);

/// <summary>Toplama gözlerinde (alt katlar) mal azalınca yedek gözden indirme görevi üretir.</summary>
public class IkmalServisi(DepoDbContext db, StokHareketServisi stok)
{
    public async Task<List<IkmalGorevi>> OnerilerAsync(CancellationToken ct = default)
    {
        var kayitlar = await db.StokKayitlari.AsNoTracking().Include(s => s.Urun).Include(s => s.Goz)
            .Where(s => s.Miktar > 0 && s.Goz!.Raf!.Bolge!.Tip == BolgeTipi.Normal).ToListAsync(ct);
        var bos = await db.Gozler.AsNoTracking()
            .Where(g => g.AktifMi && !g.Kilitli && g.Tip == GozTipi.Toplama && g.Raf!.Bolge!.Tip == BolgeTipi.Normal
                        && !db.StokKayitlari.Any(s => s.GozId == g.Id && s.Miktar > 0))
            .OrderBy(g => g.Kod).ToListAsync(ct);
        var bosSira = new Queue<Goz>(bos);

        var gorevler = new List<IkmalGorevi>();
        foreach (var grup in kayitlar.GroupBy(s => s.UrunId))
        {
            var toplama = grup.Where(s => s.Goz!.Tip == GozTipi.Toplama).ToList();
            var toplamaKg = toplama.Sum(s => s.Miktar);
            if (toplamaKg >= grup.First().Urun!.MinStok * 0.5m) continue;
            var yedek = grup.Where(s => s.Goz!.Tip == GozTipi.Yedek && s.KullanilabilirMiktar > 0).OrderBy(s => s.OlusturmaTarihi).FirstOrDefault();
            if (yedek is null) continue;

            var ayniLot = toplama.FirstOrDefault(s => s.LotNo == yedek.LotNo);
            var hedef = ayniLot?.Goz ?? (bosSira.Count > 0 ? bosSira.Dequeue() : null);
            if (hedef is null) continue;
            gorevler.Add(new IkmalGorevi(grup.Key, yedek.Urun!.Ad, yedek.LotNo, yedek.GozId, yedek.Goz!.Kod, hedef.Id, hedef.Kod, yedek.KullanilabilirMiktar, toplamaKg));
        }
        return gorevler.OrderBy(g => g.ToplamaGozundeKg).ToList();
    }

    public async Task<Sonuc> UygulaAsync(IkmalGorevi g, int? kullaniciId, CancellationToken ct = default)
    {
        var sonuc = await stok.UygulaAsync(new TransferHareketi
        {
            UrunId = g.UrunId, LotNo = g.Lot, Miktar = g.Kg, KaynakGozId = g.KaynakGozId, HedefGozId = g.HedefGozId,
            KullaniciId = kullaniciId, Aciklama = "İkmal"
        }, ct);
        return sonuc.Basarili ? Sonuc.Tamam($"{g.Kg:#,##0.##} kg {g.Kaynak} → {g.Hedef} indirildi.") : Sonuc.Hata(sonuc.Mesaj);
    }
}
