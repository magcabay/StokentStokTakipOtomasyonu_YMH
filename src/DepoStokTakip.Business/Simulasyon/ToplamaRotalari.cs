using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Siparisler;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Simulasyon;

/// <summary>Depo planındaki bir durak (metre). Y koridoru, X koridor boyunca konumu gösterir.</summary>
public record Durak(string Kod, double X, double Y);

/// <summary>Depo geometrisi: koridor değiştirmek için koridorun iki ucundaki ana yoldan geçilir.</summary>
public record DepoPlani(double SolYol, double SagYol, Durak Cikis, List<Durak> Gozler)
{
    public List<(double X, double Y)> Yol(Durak a, Durak b)
    {
        if (Math.Abs(a.Y - b.Y) < 0.01) return [(a.X, a.Y), (b.X, b.Y)];
        var sol = Math.Abs(a.X - SolYol) + Math.Abs(b.X - SolYol);
        var sag = Math.Abs(a.X - SagYol) + Math.Abs(b.X - SagYol);
        var yol = sol <= sag ? SolYol : SagYol;
        return [(a.X, a.Y), (yol, a.Y), (yol, b.Y), (b.X, b.Y)];
    }

    public double Mesafe(Durak a, Durak b)
    {
        var y = Yol(a, b);
        return y.Zip(y.Skip(1), (p, q) => Math.Abs(p.X - q.X) + Math.Abs(p.Y - q.Y)).Sum();
    }

    /// <summary>Çıkıştan başlayıp duraklardan geçerek çıkışa dönen turun uzunluğu.</summary>
    public double TurUzunlugu(IReadOnlyList<Durak> sira)
    {
        var tur = sira.Prepend(Cikis).Append(Cikis).ToList();
        return tur.Zip(tur.Skip(1), Mesafe).Sum();
    }
}

/// <summary>Toplama sırası stratejisi: aynı durak listesi, farklı yürüme sırası.</summary>
public interface IToplamaRotasi
{
    string Ad { get; }
    List<Durak> Sirala(DepoPlani plan, IReadOnlyList<Durak> duraklar);
}

public class ListeSirasiRotasi : IToplamaRotasi
{
    public string Ad => "Liste sırası";
    public List<Durak> Sirala(DepoPlani plan, IReadOnlyList<Durak> duraklar) => duraklar.ToList();
}

/// <summary>Koridorlar sırayla gezilir; her koridorda yön değiştirilir (yılan gibi).</summary>
public class SSekliRotasi : IToplamaRotasi
{
    public string Ad => "S şekli";
    public List<Durak> Sirala(DepoPlani plan, IReadOnlyList<Durak> duraklar) =>
        duraklar.GroupBy(d => d.Y).OrderBy(g => g.Key)
            .SelectMany((g, i) => i % 2 == 0 ? g.OrderBy(d => d.X) : g.OrderByDescending(d => d.X)).ToList();
}

public class EnYakinKomsuRotasi : IToplamaRotasi
{
    public string Ad => "En yakın komşu";

    public List<Durak> Sirala(DepoPlani plan, IReadOnlyList<Durak> duraklar)
    {
        var kalan = duraklar.ToList();
        var sonuc = new List<Durak>();
        var konum = plan.Cikis;
        while (kalan.Count > 0)
        {
            konum = kalan.MinBy(d => plan.Mesafe(konum, d))!;
            kalan.Remove(konum);
            sonuc.Add(konum);
        }
        return sonuc;
    }
}

public record DalgaOzeti(List<Durak> Duraklar, double AyriTurlarM, double TekDalgaM, int SiparisSayisi);

public class SimulasyonServisi(DepoDbContext db)
{
    public async Task<DepoPlani> PlanAsync(CancellationToken ct = default)
    {
        var gozler = await db.Gozler.AsNoTracking().Include(g => g.Raf).Where(g => g.AktifMi && g.Kat == 1).ToListAsync(ct);
        var duraklar = gozler.Select(g => new Durak(g.Kod,
            (double)(g.Raf!.KonumX + (g.Sira - 0.5m) * g.Raf.GozGenislikM), (double)g.Raf.KonumY)).ToList();
        var sol = duraklar.Count == 0 ? 0 : duraklar.Min(d => d.X) - 1.5;
        var sag = duraklar.Count == 0 ? 10 : duraklar.Max(d => d.X) + 1.5;
        var alt = duraklar.Count == 0 ? 0 : duraklar.Max(d => d.Y) + 2;
        return new DepoPlani(sol, sag, new Durak("Çıkış", sol, alt), duraklar);
    }

    /// <summary>Kat farkı yürüme planını değiştirmediği için göz kodu aynı raf sırasının zemin durağına eşlenir.</summary>
    public static Durak? Bul(DepoPlani plan, string gozKodu)
    {
        var p = gozKodu.Split('-');
        return p.Length == 4 ? plan.Gozler.FirstOrDefault(d => d.Kod == $"{p[0]}-{p[1]}-1-{p[3]}") : null;
    }

    /// <summary>Açık siparişleri tek tek toplamakla hepsini tek turda (dalga) toplamayı karşılaştırır.</summary>
    /// <summary>
    /// Simülasyon için gerçek satış siparişi üretir: stoğu olan ipliklerden rastgele 1-4 kalem, stoğun en fazla %10'u.
    /// Siparişler normal akışa girer (toplama, paketleme, sevkiyat).
    /// </summary>
    public async Task<Sonuc> RastgeleSiparislerAsync(int adet, int? tohum = null, CancellationToken ct = default)
    {
        var zar = tohum is null ? Random.Shared : new Random(tohum.Value);
        var musteriler = await db.Musteriler.AsNoTracking().Where(m => m.AktifMi).Select(m => m.Id).ToListAsync(ct);
        var stoklar = await db.StokKayitlari.AsNoTracking().Where(s => s.Miktar > 0 && s.Goz!.Raf!.Bolge!.Tip != BolgeTipi.Iade)
            .GroupBy(s => s.UrunId).Select(g => new { UrunId = g.Key, Kg = g.Sum(s => s.Miktar) }).ToListAsync(ct);
        if (musteriler.Count == 0 || stoklar.Count == 0) return Sonuc.Hata("Sipariş üretmek için müşteri ve stok gerekli.");
        var servis = new SatisSiparisServisi(db, new StokHareketServisi(db));
        for (var i = 0; i < adet; i++)
        {
            var kalemler = stoklar.OrderBy(_ => zar.Next()).Take(zar.Next(1, 5))
                .Select(s => (s.UrunId, Kg: Math.Max(5m, Math.Round(s.Kg * (decimal)(0.02 + zar.NextDouble() * 0.08) / 5) * 5))).ToList();
            var oncelik = zar.Next(10) == 0 ? SiparisOnceligi.Acil : SiparisOnceligi.Normal;
            var sonuc = await servis.OlusturAsync(musteriler[zar.Next(musteriler.Count)], oncelik, DateTime.Now.AddDays(zar.Next(1, 4)), kalemler, ct);
            if (!sonuc.Basarili) return sonuc;
        }
        return Sonuc.Tamam($"{adet} rastgele sipariş oluşturuldu; açık siparişler dalgasına eklendi.");
    }

    public async Task<DalgaOzeti> DalgaAsync(DepoPlani plan, IToplamaRotasi rota, CancellationToken ct = default)
    {
        var servis = new SatisSiparisServisi(db, new StokHareketServisi(db));
        var hepsi = new List<Durak>();
        double ayri = 0;
        var sayi = 0;
        foreach (var s in await servis.AcikSiparislerAsync(ct))
        {
            var liste = await servis.ToplamaListesiAsync(s.Id, ct);
            if (!liste.Basarili) continue;
            var duraklar = liste.Veri!.Adimlar.Select(a => Bul(plan, a.GozKodu)).OfType<Durak>().Distinct().ToList();
            if (duraklar.Count == 0) continue;
            sayi++;
            ayri += plan.TurUzunlugu(rota.Sirala(plan, duraklar));
            hepsi.AddRange(duraklar);
        }
        var birlesik = hepsi.Distinct().ToList();
        return new DalgaOzeti(birlesik, ayri, plan.TurUzunlugu(rota.Sirala(plan, birlesik)), sayi);
    }
}
