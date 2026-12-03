using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.Entities.Urunler;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Siparisler;

public class PaketSatiri
{
    public string Iplik { get; init; } = "";
    public string Barkod { get; init; } = "";
    public string Kod { get; init; } = "";
    public string Lot { get; init; } = "";
    public decimal Kg { get; init; }
    public int Koli { get; init; }
    public int Bobin { get; init; }
    public int Okunan { get; set; }
    public string Durum => Okunan >= Koli ? "Tamam" : $"{Koli - Okunan} koli bekliyor";
}

/// <summary>Toplanan malın barkodla doğrulanması: her koli bir kez okutulur, yanlış veya fazla koli reddedilir.</summary>
public class PaketKontrolu(string siparisNo, string musteri, List<PaketSatiri> satirlar)
{
    public string SiparisNo { get; } = siparisNo;
    public string Musteri { get; } = musteri;
    public List<PaketSatiri> Satirlar { get; } = satirlar;
    public int ToplamKoli => Satirlar.Sum(s => s.Koli);
    public int Okunan => Satirlar.Sum(s => s.Okunan);
    public bool Tamam => Satirlar.Count > 0 && Satirlar.All(s => s.Okunan >= s.Koli);

    public Sonuc Okut(string barkodVeyaKod)
    {
        var kod = barkodVeyaKod.Trim();
        var uyan = Satirlar.Where(s => s.Barkod == kod || s.Kod.Equals(kod, StringComparison.OrdinalIgnoreCase)).ToList();
        if (uyan.Count == 0) return Sonuc.Hata("Bu iplik siparişte yok!");
        var satir = uyan.FirstOrDefault(s => s.Okunan < s.Koli);
        if (satir is null) return Sonuc.Hata("Fazla koli: bu ipliğin hepsi okutuldu.");
        satir.Okunan++;
        return Sonuc.Tamam(Tamam ? "Paket tamam, sevke hazır." : $"{Okunan}/{ToplamKoli} koli doğrulandı.");
    }
}

public class PaketlemeServisi(DepoDbContext db)
{
    public async Task<List<SatisSiparisi>> ToplananSiparislerAsync(CancellationToken ct = default)
    {
        var idler = await db.StokHareketleri.OfType<CikisHareketi>().Where(h => h.SiparisId != null)
            .Select(h => h.SiparisId!.Value).Distinct().ToListAsync(ct);
        return await db.Siparisler.OfType<SatisSiparisi>().AsNoTracking().Include(s => s.Cari)
            .Where(s => idler.Contains(s.Id)).OrderByDescending(s => s.Id).ToListAsync(ct);
    }

    public async Task<PaketKontrolu?> HazirlaAsync(string siparisNo, CancellationToken ct = default)
    {
        var no = siparisNo.Trim().ToUpperInvariant();
        var s = await db.Siparisler.OfType<SatisSiparisi>().AsNoTracking().Include(x => x.Cari).FirstOrDefaultAsync(x => x.SiparisNo == no, ct);
        if (s is null) return null;
        var cikislar = await db.StokHareketleri.AsNoTracking().OfType<CikisHareketi>().Include(h => h.Urun)
            .Where(h => h.SiparisId == s.Id).ToListAsync(ct);
        if (cikislar.Count == 0) return null;
        var satirlar = cikislar.GroupBy(h => (h.UrunId, h.LotNo)).Select(g =>
        {
            var u = g.First().Urun!;
            var kg = g.Sum(h => h.Miktar);
            var iplik = u as IplikUrunu;
            return new PaketSatiri
            {
                Iplik = u.Ad, Barkod = u.Barkod, Kod = u.Sku, Lot = g.Key.LotNo, Kg = kg,
                Koli = iplik is { KoliKg: > 0 } ? (int)Math.Ceiling(kg / iplik.KoliKg) : 1, Bobin = iplik?.BobinSayisi(kg) ?? 0
            };
        }).OrderBy(x => x.Iplik).ToList();
        return new PaketKontrolu(s.SiparisNo, s.Cari?.Unvan ?? "", satirlar);
    }
}
