using DepoStokTakip.Business.Lojistik;
using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Siparisler;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Siparisler;

public record DepoAdayi(int DepoId, string Depo, int KarsilananKalem, int ToplamKalem, decimal FazlaKg, int MesafeKm)
{
    public bool Tam => KarsilananKalem == ToplamKalem;
}

/// <summary>Siparişi hangi depo karşılasın? Sıralama ölçütü değiştirilebilir (Strateji deseni).</summary>
public interface IDepoSecimStratejisi
{
    string Ad { get; }
    IEnumerable<DepoAdayi> Sirala(IEnumerable<DepoAdayi> adaylar);
}

public class EnYakinDepo : IDepoSecimStratejisi
{
    public string Ad => "Müşteriye en yakın";
    public IEnumerable<DepoAdayi> Sirala(IEnumerable<DepoAdayi> a) => a.OrderByDescending(x => x.KarsilananKalem).ThenBy(x => x.MesafeKm);
}

public class EnBolStoklu : IDepoSecimStratejisi
{
    public string Ad => "Stoğu en bol";
    public IEnumerable<DepoAdayi> Sirala(IEnumerable<DepoAdayi> a) => a.OrderByDescending(x => x.KarsilananKalem).ThenByDescending(x => x.FazlaKg);
}

public class DepoSecimServisi(DepoDbContext db)
{
    public async Task<List<DepoAdayi>> AdaylarAsync(int siparisId, IDepoSecimStratejisi strateji, CancellationToken ct = default)
    {
        var s = await db.Siparisler.IgnoreQueryFilters().OfType<SatisSiparisi>().AsNoTracking().Include(x => x.Kalemler).Include(x => x.Cari)
            .FirstOrDefaultAsync(x => x.Id == siparisId, ct);
        if (s is null) return [];
        var istenen = s.Kalemler.GroupBy(k => k.UrunId).ToDictionary(g => g.Key, g => g.Sum(k => k.Miktar));
        var urunler = istenen.Keys.ToList();
        var stok = await db.StokKayitlari.IgnoreQueryFilters()
            .Where(k => urunler.Contains(k.UrunId) && k.Goz!.Raf!.Bolge!.Tip == BolgeTipi.Normal)
            .GroupBy(k => new { Depo = k.Goz!.Raf!.Bolge!.DepoBinasiId, k.UrunId })
            .Select(g => new { g.Key.Depo, g.Key.UrunId, Kg = g.Sum(k => k.Miktar - k.RezerveMiktar) }).ToListAsync(ct);
        var depolar = await db.DepoBinalari.AsNoTracking().Where(d => d.AktifMi).ToListAsync(ct);
        var musteri = HaritaServisi.Konum(s.Cari?.Sehir ?? "");

        return strateji.Sirala(depolar.Select(d =>
        {
            var kendi = stok.Where(x => x.Depo == d.Id).ToDictionary(x => x.UrunId, x => x.Kg);
            return new DepoAdayi(d.Id, d.Ad, istenen.Count(i => kendi.GetValueOrDefault(i.Key) >= i.Value), istenen.Count,
                Math.Round(istenen.Sum(i => Math.Max(0, kendi.GetValueOrDefault(i.Key) - i.Value))),
                musteri is null ? 0 : (int)Mesafe.Km(d.Enlem, d.Boylam, musteri[0], musteri[1]));
        })).ToList();
    }

    /// <summary>Henüz stok ayrılmamış açık sipariş başka depoya verilebilir.</summary>
    public async Task<Sonuc> AtaAsync(int siparisId, int depoId, CancellationToken ct = default)
    {
        var s = await db.Siparisler.IgnoreQueryFilters().OfType<SatisSiparisi>().FirstOrDefaultAsync(x => x.Id == siparisId, ct);
        if (s is null || s.Durum is SiparisDurumu.Tamamlandi or SiparisDurumu.Iptal) return Sonuc.Hata("Açık sipariş bulunamadı.");
        if (await db.StokRezervasyonlari.IgnoreQueryFilters().AnyAsync(r => r.SiparisId == siparisId, ct)) return Sonuc.Hata("Önce ayrılmış stoğu serbest bırakın.");
        s.DepoId = depoId;
        new LogServisi(db).Ekle(null, "Sipariş depoya atandı", $"{s.SiparisNo} → depo {depoId}");
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{s.SiparisNo} seçilen depoya atandı.");
    }
}