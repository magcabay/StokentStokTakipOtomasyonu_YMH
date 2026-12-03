using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Urunler;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Stok;

/// <summary>
/// Mal kabulde "bu ürünü hangi göze koyayım?" sorusunun cevabı.
/// Strategy deseni: farklı kurallar aynı arayüzle değiştirilebilir.
/// </summary>
public interface IYerlestirmeStratejisi
{
    string Ad { get; }
    Task<Goz?> OnerAsync(Urun urun, decimal miktar, CancellationToken ct = default);
}

/// <summary>Ortak yardımcılar: uygun bölge ve gözün boş hacmi.</summary>
public abstract class YerlestirmeStratejisiTabani(DepoDbContext db) : IYerlestirmeStratejisi
{
    protected readonly DepoDbContext Db = db;
    public abstract string Ad { get; }
    public abstract Task<Goz?> OnerAsync(Urun urun, decimal miktar, CancellationToken ct = default);

    /// <summary>Ürünün girebileceği, kilitsiz, aktif gözler (soğuk zincir → sadece soğuk bölge).</summary>
    protected IQueryable<Goz> UygunGozler(Urun urun)
    {
        var tip = urun.SogukZincir ? BolgeTipi.Soguk : BolgeTipi.Normal;
        return Db.Gozler.Include(g => g.Raf)
            .Where(g => g.AktifMi && !g.Kilitli && g.Raf!.Bolge!.Tip == tip);
    }

    /// <summary>Gözdeki dolu hacim (dm³).</summary>
    protected async Task<decimal> DoluHacimAsync(int gozId, CancellationToken ct)
    {
        var kayitlar = await Db.StokKayitlari.Where(s => s.GozId == gozId && s.Miktar > 0)
            .Select(s => new { s.Miktar, s.Urun!.EnCm, s.Urun.BoyCm, s.Urun.YukseklikCm })
            .ToListAsync(ct);
        return kayitlar.Sum(k => k.Miktar * k.EnCm * k.BoyCm * k.YukseklikCm / 1000m);
    }

    protected async Task<bool> SigarMiAsync(Goz goz, Urun urun, decimal miktar, CancellationToken ct) =>
        await DoluHacimAsync(goz.Id, ct) + urun.HacimDm3 * miktar <= goz.KapasiteDm3;
}

/// <summary>Önce aynı ürünün zaten durduğu gözlere bakar (ürün dağılmasın), yoksa ilk boş göze.</summary>
public class AyniUrunYaninaStratejisi(DepoDbContext db) : YerlestirmeStratejisiTabani(db)
{
    public override string Ad => "Aynı ürünün yanına";

    public override async Task<Goz?> OnerAsync(Urun urun, decimal miktar, CancellationToken ct = default)
    {
        var ayniUrunGozIdleri = await Db.StokKayitlari
            .Where(s => s.UrunId == urun.Id && s.Miktar > 0).Select(s => s.GozId).Distinct().ToListAsync(ct);

        var adaylar = await UygunGozler(urun).Where(g => ayniUrunGozIdleri.Contains(g.Id)).ToListAsync(ct);
        foreach (var goz in adaylar)
            if (await SigarMiAsync(goz, urun, miktar, ct)) return goz;

        return await new IlkBosGozStratejisi(Db).OnerAsync(urun, miktar, ct);
    }
}

/// <summary>Kapıya en yakın (koridor, raf, kat, sıra) tamamen boş göz. Alt katlar (toplama gözleri) önce.</summary>
public class IlkBosGozStratejisi(DepoDbContext db) : YerlestirmeStratejisiTabani(db)
{
    public override string Ad => "İlk boş göz";

    public override async Task<Goz?> OnerAsync(Urun urun, decimal miktar, CancellationToken ct = default)
    {
        var doluGozIdleri = Db.StokKayitlari.Where(s => s.Miktar > 0).Select(s => s.GozId);
        var adaylar = await UygunGozler(urun)
            .Where(g => !doluGozIdleri.Contains(g.Id))
            .OrderBy(g => g.Tip).ThenBy(g => g.Raf!.Koridor).ThenBy(g => g.Raf!.RafNo).ThenBy(g => g.Kat).ThenBy(g => g.Sira)
            .Take(50).ToListAsync(ct);

        foreach (var goz in adaylar)
            if (urun.HacimDm3 * miktar <= goz.KapasiteDm3) return goz;
        return null;
    }
}
