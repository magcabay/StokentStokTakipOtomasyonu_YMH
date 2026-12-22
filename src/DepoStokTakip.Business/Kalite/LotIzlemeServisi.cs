using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Kalite;

public record LotOzeti(int UrunId, string LotNo, string Urun, decimal Kg, decimal KarantinaKg, int GozSayisi, DateTime? IlkGiris)
{
    public int? YasGun => IlkGiris is { } t ? Math.Max(0, (int)(DateTime.UtcNow - t).TotalDays) : null;
}

public record LotAdimi(DateTime Tarih, HareketTuru Tur, string Yer, decimal Kg, string Taraf, string Belge, string Kim);

/// <summary>Lotun tüm hayatı: kimden geldi, nerelerden geçti, şimdi nerede, kime gitti.</summary>
public record LotKunyesi(LotAnalizi Analiz, string Tedarikci, DateTime? IlkGiris, List<LotAdimi> Adimlar);

/// <summary>
/// Uçtan uca lot izlenebilirliği. Geriye doğru: tedarikçi ve giriş belgesi; ileriye doğru: lotun gittiği müşteriler.
/// Geri çağırma kararı (karantinaya alma) KaliteServisi'ndedir.
/// </summary>
public class LotIzlemeServisi(DepoDbContext db)
{
    public async Task<List<LotOzeti>> LotlarAsync(CancellationToken ct = default)
    {
        var kayitlar = await db.StokKayitlari.AsNoTracking().Where(s => s.LotNo != "" && s.Miktar > 0)
            .Select(s => new { s.UrunId, s.LotNo, Urun = s.Urun!.Ad, s.Miktar, Karantina = s.Goz!.Raf!.Bolge!.Tip == BolgeTipi.Iade }).ToListAsync(ct);
        var ilkler = await IlkGirislerAsync(db, ct);
        return kayitlar.GroupBy(s => (s.UrunId, s.LotNo)).Select(g => new LotOzeti(g.Key.UrunId, g.Key.LotNo, g.First().Urun, g.Sum(s => s.Miktar),
                g.Where(s => s.Karantina).Sum(s => s.Miktar), g.Count(), ilkler.TryGetValue(g.Key, out var t) ? t : null))
            .OrderBy(l => l.Urun).ThenBy(l => l.LotNo).ToList();
    }

    /// <summary>Her ürün ve lotun depoya ilk giriş tarihi (yaşlandırma raporu da bunu kullanır).</summary>
    public static async Task<Dictionary<(int UrunId, string LotNo), DateTime>> IlkGirislerAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var girisler = await db.StokHareketleri.AsNoTracking().OfType<GirisHareketi>()
            .GroupBy(h => new { h.UrunId, h.LotNo }).Select(g => new { g.Key.UrunId, g.Key.LotNo, Ilk = g.Min(h => h.Tarih) }).ToListAsync(ct);
        var kabuller = await db.StokHareketleri.AsNoTracking().OfType<DepoKabulHareketi>()
            .GroupBy(h => new { h.UrunId, h.LotNo }).Select(g => new { g.Key.UrunId, g.Key.LotNo, Ilk = g.Min(h => h.Tarih) }).ToListAsync(ct);
        return girisler.Concat(kabuller).GroupBy(x => (x.UrunId, x.LotNo)).ToDictionary(g => g.Key, g => g.Min(x => x.Ilk));
    }

    public async Task<LotKunyesi?> KunyeAsync(int urunId, string lotNo, int enCokAdim = 300, CancellationToken ct = default)
    {
        var analiz = await new KaliteServisi(db, new StokHareketServisi(db)).LotAnaliziAsync(urunId, lotNo, ct);
        if (analiz is null) return null;
        var sorgu = db.StokHareketleri.AsNoTracking().Where(h => h.UrunId == urunId && h.LotNo == lotNo);
        var ilk = await sorgu.OfType<GirisHareketi>().OrderBy(h => h.Tarih).FirstOrDefaultAsync(ct);
        var tedarikciId = await sorgu.OfType<GirisHareketi>().Where(h => h.TedarikciId != null).OrderBy(h => h.Tarih).Select(h => h.TedarikciId).FirstOrDefaultAsync(ct);
        var hareketler = await sorgu.OrderByDescending(h => h.Tarih).Take(enCokAdim).ToListAsync(ct);

        var gozIdler = hareketler.SelectMany(h => h.StokEtkileri()).Select(e => e.GozId).Distinct().ToList();
        var gozler = await db.Gozler.IgnoreQueryFilters().AsNoTracking().Where(g => gozIdler.Contains(g.Id)).ToDictionaryAsync(g => g.Id, g => g.Kod, ct);
        var cariler = await db.Cariler.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Unvan, ct);
        var kisiler = await db.Kullanicilar.AsNoTracking().ToDictionaryAsync(k => k.Id, k => k.AdSoyad, ct);
        string Ad(Dictionary<int, string> d, int? id) => id is { } i && d.TryGetValue(i, out var ad) ? ad : "";

        return new LotKunyesi(analiz, Ad(cariler, tedarikciId), ilk?.Tarih, hareketler.Select(h => new LotAdimi(h.Tarih, h.Tur,
            string.Join(" → ", h.StokEtkileri().Select(e => gozler.GetValueOrDefault(e.GozId, "?"))), h.Miktar,
            h switch { GirisHareketi g => Ad(cariler, g.TedarikciId), CikisHareketi c => Ad(cariler, c.MusteriId), IadeHareketi i => Ad(cariler, i.MusteriId),
                TedarikciIadeHareketi t => Ad(cariler, t.TedarikciId), _ => "" },
            h.BelgeNo ?? h.HareketNo, Ad(kisiler, h.KullaniciId))).ToList());
    }
}
