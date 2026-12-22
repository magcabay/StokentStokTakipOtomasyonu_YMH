using System.Data;
using DepoStokTakip.Business.Kalite;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Raporlar;

/// <summary>Mal ne kadar süredir rafta: lotun ilk giriş tarihine göre yaş dilimleri.</summary>
public class StokYaslandirmaRaporu : Rapor
{
    public override string Ad => "Stok yaşlandırma";
    public override string Aciklama => "İplik bazında stoğun depoda bekleme süresi (kg).";

    public static int Dilim(double gun) => gun <= 30 ? 0 : gun <= 90 ? 1 : gun <= 180 ? 2 : 3;

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var kayitlar = await db.StokKayitlari.AsNoTracking().Include(s => s.Urun).Where(s => s.Miktar > 0).ToListAsync(ct);
        var ilkler = await LotIzlemeServisi.IlkGirislerAsync(db, ct);
        var t = Tablo(("Kod", typeof(string)), ("İplik", typeof(string)), ("0-30 gün", typeof(decimal)), ("31-90 gün", typeof(decimal)),
            ("91-180 gün", typeof(decimal)), ("180+ gün", typeof(decimal)), ("Toplam (kg)", typeof(decimal)), ("En eski (gün)", typeof(decimal)));
        foreach (var g in kayitlar.GroupBy(s => s.UrunId).OrderBy(g => g.First().Urun!.Ad))
        {
            var dilim = new decimal[4];
            double enEski = 0;
            foreach (var s in g)
            {
                var gun = (DateTime.UtcNow - (ilkler.TryGetValue((s.UrunId, s.LotNo), out var ilk) ? ilk : s.OlusturmaTarihi)).TotalDays;
                dilim[Dilim(gun)] += s.Miktar;
                enEski = Math.Max(enEski, gun);
            }
            t.Rows.Add(g.First().Urun!.Sku, g.First().Urun!.Ad, dilim[0], dilim[1], dilim[2], dilim[3], dilim.Sum(), (decimal)Math.Floor(enEski));
        }
        return t;
    }
}

/// <summary>Yıllık çıkış / ortalama stok. Ortalama stok, dönem başı ve bugünkü stoğun ortalamasıdır.</summary>
public class StokDevirRaporu : Rapor
{
    public override string Ad => "Stok devir hızı";
    public override string Aciklama => "Son 12 ayda stok kaç kez döndü; uzun süredir çıkmayan iplikler \"hareketsiz\" görünür.";

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var son = DateTime.UtcNow;
        var satirlar = await DonemRaporu.HesaplaAsync(db, son.AddYears(-1), son, ct);
        var sonCikis = await db.StokHareketleri.AsNoTracking().OfType<CikisHareketi>().GroupBy(h => h.UrunId)
            .Select(g => new { g.Key, Tarih = g.Max(h => h.Tarih) }).ToDictionaryAsync(x => x.Key, x => x.Tarih, ct);
        var t = Tablo(("Kod", typeof(string)), ("İplik", typeof(string)), ("Yıllık çıkış (kg)", typeof(decimal)), ("Ortalama stok (kg)", typeof(decimal)),
            ("Devir (kez/yıl)", typeof(decimal)), ("Rafta kalma (gün)", typeof(decimal)), ("Son çıkış (gün önce)", typeof(decimal)), ("Durum", typeof(string)));
        foreach (var s in satirlar.OrderBy(s => s.SatisCikisi))
        {
            var ortalama = Math.Max(0, (s.Acilis + s.Kapanis) / 2);
            var devir = ortalama <= 0 ? 0 : Math.Round(s.SatisCikisi / ortalama, 1);
            object gun = sonCikis.TryGetValue(s.UrunId, out var tarih) ? (decimal)Math.Floor((son - tarih).TotalDays) : DBNull.Value;
            var durum = gun is not decimal g || g > 60 ? "Hareketsiz" : devir < 4 ? "Yavaş" : devir < 12 ? "Normal" : "Hızlı";
            t.Rows.Add(s.Sku, s.UrunAdi, s.SatisCikisi, ortalama, devir, devir <= 0 ? DBNull.Value : Math.Round(365 / devir, 0), gun, durum);
        }
        return t;
    }
}

/// <summary>Tedarikçinin gönderdiği mal: eksik, hasarlı ve geç gelme oranları.</summary>
public class TedarikciPerformansRaporu : Rapor
{
    public override string Ad => "Tedarikçi performansı";
    public override string Aciklama => "Teslim alınan sevkiyatlarda zamanında, eksiksiz ve hasarsız gelme oranı.";

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var sevkler = await db.Sevkiyatlar.AsNoTracking().Include(s => s.Cari).Include(s => s.Kalemler)
            .Where(s => s.Yon == SevkiyatYonu.Gelen && s.GercekVaris != null && s.CariId != null).ToListAsync(ct);
        var t = Tablo(("Tedarikçi", typeof(string)), ("Sevkiyat", typeof(decimal)), ("Zamanında (%)", typeof(decimal)), ("Beklenen (kg)", typeof(decimal)),
            ("Gelen (kg)", typeof(decimal)), ("Karşılama (%)", typeof(decimal)), ("Hasarlı (%)", typeof(decimal)));
        foreach (var g in sevkler.GroupBy(s => s.CariId).OrderBy(g => g.First().Cari!.Unvan))
        {
            var kalemler = g.Where(s => s.Durum == SevkiyatDurumu.Tamamlandi).SelectMany(s => s.Kalemler).ToList();
            decimal beklenen = kalemler.Sum(k => k.BeklenenMiktar), gelen = kalemler.Sum(k => k.GelenMiktar);
            t.Rows.Add(g.First().Cari!.Unvan, (decimal)g.Count(), Math.Round(100m * g.Count(s => s.GercekVaris <= s.PlanlananVaris.AddHours(1)) / g.Count(), 1),
                beklenen, gelen, beklenen <= 0 ? DBNull.Value : Math.Round(100 * gelen / beklenen, 1),
                gelen <= 0 ? DBNull.Value : Math.Round(100 * kalemler.Sum(k => k.HasarliMiktar) / gelen, 1));
        }
        return t;
    }
}

/// <summary>Müşteri siparişleri ne kadar eksiksiz karşılandı (fill rate).</summary>
public class SiparisKarsilamaRaporu : Rapor
{
    public override string Ad => "Sipariş karşılama";
    public override string Aciklama => "Müşteri bazında sipariş edilen ve sevk edilen kg; geciken açık siparişler.";

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var siparisler = await db.Siparisler.OfType<SatisSiparisi>().AsNoTracking().Include(s => s.Cari).Include(s => s.Kalemler)
            .Where(s => s.Durum != SiparisDurumu.Iptal && s.Durum != SiparisDurumu.Taslak).ToListAsync(ct);
        var t = Tablo(("Müşteri", typeof(string)), ("Sipariş", typeof(decimal)), ("Tamamlanan", typeof(decimal)), ("Geciken açık", typeof(decimal)),
            ("İstenen (kg)", typeof(decimal)), ("Karşılanan (kg)", typeof(decimal)), ("Karşılama (%)", typeof(decimal)));
        foreach (var g in siparisler.GroupBy(s => s.CariId).OrderBy(g => g.First().Cari?.Unvan))
        {
            decimal istenen = g.Sum(s => s.Kalemler.Sum(k => k.Miktar)), karsilanan = g.Sum(s => s.Kalemler.Sum(k => k.KarsilananMiktar));
            t.Rows.Add(g.First().Cari?.Unvan ?? "-", (decimal)g.Count(), (decimal)g.Count(s => s.Durum == SiparisDurumu.Tamamlandi),
                (decimal)g.Count(s => s.Durum != SiparisDurumu.Tamamlandi && s.IstenenTarih < DateTime.UtcNow), istenen, karsilanan,
                istenen <= 0 ? 0m : Math.Round(100 * karsilanan / istenen, 1));
        }
        return t;
    }
}
