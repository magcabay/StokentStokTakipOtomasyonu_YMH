using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Tahmin;

/// <summary>Günlük tüketim serisinden "yarın ne kadar çıkar" tahmini (Strategy).</summary>
public interface ITahminModeli
{
    string Ad { get; }
    /// <summary>Modelin kaç günlük geçmişe baktığı.</summary>
    int GecmisGun => 30;
    decimal GunlukTuketim(IReadOnlyList<decimal> seri);
}

public class HareketliOrtalamaModeli : ITahminModeli
{
    public string Ad => "Hareketli ortalama";
    public decimal GunlukTuketim(IReadOnlyList<decimal> seri) => seri.Count == 0 ? 0 : seri.Average();
}

/// <summary>Üçlü üstel düzeltme: seviye + eğilim + haftalık mevsimsellik; bir yıllık geçmiş kullanır.</summary>
public class HoltWintersModeli : ITahminModeli
{
    private const int Hafta = 7;
    public string Ad => "Holt-Winters (1 yıl)";
    public int GecmisGun => 364;

    public decimal GunlukTuketim(IReadOnlyList<decimal> seri)
    {
        if (seri.Count < 2 * Hafta) return seri.Count == 0 ? 0 : seri.Average();
        decimal seviye = seri.Take(Hafta).Average(), egilim = (seri.Skip(Hafta).Take(Hafta).Average() - seviye) / Hafta;
        var mevsim = seri.Take(Hafta).Select(v => v - seviye).ToArray();
        for (var t = Hafta; t < seri.Count; t++)
        {
            var s = mevsim[t % Hafta];
            var yeni = 0.1m * (seri[t] - s) + 0.9m * (seviye + egilim);
            egilim = 0.01m * (yeni - seviye) + 0.99m * egilim;
            mevsim[t % Hafta] = 0.15m * (seri[t] - yeni) + 0.85m * s;
            seviye = yeni;
        }
        return Math.Max(0, Enumerable.Range(1, Hafta).Average(h => Math.Max(0, seviye + h * egilim + mevsim[(seri.Count + h - 1) % Hafta])));
    }
}

/// <summary>Son günlere daha çok ağırlık verir.</summary>
public class UstelDuzeltmeModeli(decimal alfa = 0.15m) : ITahminModeli
{
    public string Ad => "Üstel düzeltme";

    public decimal GunlukTuketim(IReadOnlyList<decimal> seri)
    {
        if (seri.Count == 0) return 0;
        var seviye = seri.Take(7).Average();
        foreach (var deger in seri.Skip(7)) seviye = alfa * deger + (1 - alfa) * seviye;
        return seviye;
    }
}

public record UrunTahmini(int UrunId, string UrunAdi, decimal Stok, decimal MinStok, decimal GunlukTuketim,
    int? KalanGun, DateOnly? TukenmeTarihi, int TedarikSuresiGun, decimal YenidenSiparisNoktasi,
    decimal Yoldaki, DateOnly? YoldakiVaris, decimal OnerilenMiktar, DateOnly? SiparisTarihi)
{
    /// <summary>Son 30 günün günlük çıkışı (eskiden yeniye).</summary>
    public IReadOnlyList<decimal> Gecmis { get; init; } = [];
    /// <summary>Günlük tüketimin standart sapması; tahmin bandının genişliği.</summary>
    public decimal Sapma { get; init; }
    public IReadOnlyList<YoldakiSevk> Varislar { get; init; } = [];
    public string TasimaOnerisi { get; init; } = "";
    public string Uyari { get; init; } = "";
}

public record YoldakiSevk(DateOnly Varis, decimal Miktar, string No, bool Gecikmeli);

public class TahminServisi(DepoDbContext db, ITahminModeli model)
{
    public const int PencereGun = 30;
    public const int EmniyetGun = 3;
    public const int VarsayilanTedarikGun = 7;

    public async Task<List<UrunTahmini>> HesaplaAsync(DateTime? simdi = null, CancellationToken ct = default)
    {
        var an = simdi ?? DateTime.UtcNow;
        var bugun = DateOnly.FromDateTime(an);
        var baslangic = an.AddDays(-model.GecmisGun);

        var urunler = await db.Urunler.AsNoTracking().Where(u => u.AktifMi).ToListAsync(ct);
        var stoklar = (await db.StokKayitlari.AsNoTracking().ToListAsync(ct))
            .GroupBy(s => s.UrunId).ToDictionary(g => g.Key, g => g.Sum(s => s.Miktar));
        // Çıkışlar veritabanında saatlik toplanır: büyük veride satır satır çekilmez, gün kovaları yine doğru dolar
        var cikislar = (await db.StokHareketleri.AsNoTracking().OfType<CikisHareketi>()
                .Where(h => h.Tarih > baslangic && h.Tarih <= an)
                .GroupBy(h => new { h.UrunId, h.Tarih.Date, h.Tarih.Hour })
                .Select(g => new { g.Key.UrunId, g.Key.Date, g.Key.Hour, Miktar = g.Sum(h => h.Miktar) }).ToListAsync(ct))
            .Select(x => (x.UrunId, Tarih: DateTime.SpecifyKind(x.Date.AddHours(x.Hour), DateTimeKind.Utc), x.Miktar))
            .ToLookup(h => h.UrunId);
        var yoldakiler = await db.SevkiyatKalemleri.AsNoTracking()
            .Include(k => k.Sevkiyat).ThenInclude(s => s!.Cari)
            .Where(k => k.Sevkiyat!.Yon == SevkiyatYonu.Gelen && k.Sevkiyat.Durum != SevkiyatDurumu.Tamamlandi
                        && k.Sevkiyat.Durum != SevkiyatDurumu.Iptal)
            .ToListAsync(ct);

        return urunler.Select(u =>
        {
            var seri = new decimal[model.GecmisGun];
            foreach (var h in cikislar[u.Id])
                seri[Math.Clamp((int)(h.Tarih - baslangic).TotalDays, 0, model.GecmisGun - 1)] += h.Miktar;
            var gunluk = Math.Round(model.GunlukTuketim(seri), 2);
            var stok = stoklar.GetValueOrDefault(u.Id);
            int? kalan = gunluk > 0 ? (int)Math.Floor(stok / gunluk) : null;

            var gelen = yoldakiler.Where(k => k.UrunId == u.Id).OrderBy(k => k.Sevkiyat!.TahminiVaris).ToList();
            var yoldaki = gelen.Sum(k => k.BeklenenMiktar);
            var tedarik = gelen.Select(k => (k.Sevkiyat!.Cari as Entities.Cariler.Tedarikci)?.OrtalamaTedarikSuresiGun)
                .FirstOrDefault(g => g is > 0) ?? VarsayilanTedarikGun;
            var nokta = Math.Ceiling(gunluk * (tedarik + EmniyetGun));
            var gerekli = gunluk > 0 && stok + yoldaki <= Math.Max(nokta, u.MinStok);
            var miktar = gerekli ? Math.Max(0, Math.Ceiling(Math.Max(u.MaxStok, nokta) - stok - yoldaki)) : 0;
            DateOnly? siparisTarihi = kalan is { } k2 ? bugun.AddDays(Math.Max(0, Math.Min(k2, 3650) - tedarik - EmniyetGun)) : null;

            var varislar = gelen.Select(k => new YoldakiSevk(DateOnly.FromDateTime(k.Sevkiyat!.TahminiVaris), k.BeklenenMiktar, k.Sevkiyat.SevkiyatNo, k.Sevkiyat.GecikmeliMi)).ToList();
            var gecmis = new decimal[PencereGun];
            foreach (var h in cikislar[u.Id])
            {
                var once = (int)(an - h.Tarih).TotalDays;
                if (once is >= 0 and < PencereGun) gecmis[PencereGun - 1 - once] += h.Miktar;
            }
            var ort = gecmis.Average();
            var sapma = (decimal)Math.Sqrt((double)gecmis.Average(v => (v - ort) * (v - ort)));

            return new UrunTahmini(u.Id, u.Ad, stok, u.MinStok, gunluk, kalan,
                kalan is { } g ? bugun.AddDays(Math.Min(g, 3650)) : null, tedarik, nokta, yoldaki,
                gelen.Count > 0 ? DateOnly.FromDateTime(gelen[0].Sevkiyat!.TahminiVaris) : null, miktar, siparisTarihi)
            {
                Gecmis = gecmis, Sapma = Math.Round(sapma, 2), Varislar = varislar,
                TasimaOnerisi = miktar > 0 ? TasimaOner(kalan, tedarik) : "",
                Uyari = StoksuzUyarisi(u.Ad, kalan, bugun, varislar)
            };
        }).OrderBy(t => t.KalanGun ?? int.MaxValue).ToList();
    }

    /// <summary>Stoğun yeteceği süreye göre taşıma türü: bol zaman varsa gemi, yoksa tır, yetişmiyorsa uçak.</summary>
    public static string TasimaOner(int? kalanGun, int tedarikGun) => kalanGun switch
    {
        null => "",
        var k when k > tedarikGun * 3 => "Gemi (ekonomik)",
        var k when k >= tedarikGun => "Tır",
        _ => "Uçak (acil)"
    };

    /// <summary>Stok, yoldaki ilk sevkiyat gelmeden bitiyorsa kaç gün stoksuz kalınacağını söyler.</summary>
    public static string StoksuzUyarisi(string urun, int? kalanGun, DateOnly bugun, IReadOnlyList<YoldakiSevk> varislar)
    {
        if (kalanGun is not { } k || varislar.Count == 0) return "";
        var ilk = varislar[0];
        var gun = Math.Max(1, ilk.Varis.DayNumber - bugun.DayNumber);
        return gun <= k ? "" : $"{ilk.No} {(ilk.Gecikmeli ? "gecikti" : "geç geliyor")}: {urun} {bugun.AddDays(k):dd.MM} tarihinde tükenecek, {gun - k} gün stoksuz kalınacak.";
    }

    /// <summary>Önümüzdeki günlerde beklenen stok: tüketim düşülür, yoldaki mal varış gününde eklenir.</summary>
    public static List<decimal> Projeksiyon(UrunTahmini t, DateOnly bugun, int gun = 30)
    {
        var sonuc = new List<decimal>(gun + 1) { t.Stok };
        var stok = t.Stok;
        var varis = t.YoldakiVaris is { } v ? Math.Max(1, v.DayNumber - bugun.DayNumber) : -1;
        for (var i = 1; i <= gun; i++)
        {
            stok = Math.Max(0, stok - t.GunlukTuketim);
            if (t.Varislar.Count == 0) { if (i == varis) stok += t.Yoldaki; }
            else stok += t.Varislar.Where(v => Math.Max(1, v.Varis.DayNumber - bugun.DayNumber) == i).Sum(v => v.Miktar);
            sonuc.Add(stok);
        }
        return sonuc;
    }
}
