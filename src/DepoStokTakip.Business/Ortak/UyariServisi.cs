using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Siparisler;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Ortak;

public enum UyariSeviyesi { Kritik, Dikkat }

/// <summary>Bir uyarı satırı; Sayfa, tıklanınca gidilecek ekranın anahtarıdır.</summary>
public record Uyari(UyariSeviyesi Seviye, string Tur, string Mesaj, string Sayfa);

/// <summary>Bir uyarı kaynağı. Yeni uyarı türü eklemek için bundan türetmek yeterli (çok biçimlilik).</summary>
public abstract class UyariKaynagi
{
    public abstract Task<IEnumerable<Uyari>> UretAsync(DepoDbContext db, DateTime simdi, CancellationToken ct);
}

public class KritikStokUyarisi : UyariKaynagi
{
    public override async Task<IEnumerable<Uyari>> UretAsync(DepoDbContext db, DateTime simdi, CancellationToken ct)
    {
        var liste = await db.Urunler.AsNoTracking().Where(u => u.AktifMi && u.MinStok > 0)
            .Select(u => new { u.Ad, u.MinStok, Toplam = db.StokKayitlari.Where(s => s.UrunId == u.Id).Sum(s => s.Miktar) }).ToListAsync(ct);
        return liste.Where(x => x.Toplam < x.MinStok).Select(x => new Uyari(x.Toplam == 0 ? UyariSeviyesi.Kritik : UyariSeviyesi.Dikkat,
            "Kritik stok", $"{x.Ad}: {x.Toplam:#,##0.##} kg (asgari {x.MinStok:#,##0.##})", "stok"));
    }
}

public class SonKullanmaUyarisi : UyariKaynagi
{
    public override async Task<IEnumerable<Uyari>> UretAsync(DepoDbContext db, DateTime simdi, CancellationToken ct)
    {
        var bugun = DateOnly.FromDateTime(simdi);
        var sinir = bugun.AddDays(30);
        var liste = await db.StokKayitlari.AsNoTracking().Include(s => s.Urun).Include(s => s.Goz)
            .Where(s => s.Miktar > 0 && s.Skt != null && s.Skt <= sinir).ToListAsync(ct);
        return liste.Select(s => new Uyari(s.Skt < bugun ? UyariSeviyesi.Kritik : UyariSeviyesi.Dikkat,
            "Son kullanma", $"{s.Urun!.Ad} · {s.Goz!.Kod}: {s.Skt:dd.MM.yyyy}", "stok"));
    }
}

public class DoluGozUyarisi : UyariKaynagi
{
    public override async Task<IEnumerable<Uyari>> UretAsync(DepoDbContext db, DateTime simdi, CancellationToken ct)
    {
        var kayitlar = await db.StokKayitlari.AsNoTracking().Include(s => s.Urun).Include(s => s.Goz).Where(s => s.Miktar > 0).ToListAsync(ct);
        var dolu = kayitlar.GroupBy(s => s.GozId)
            .Where(g => g.Sum(s => s.Miktar * s.Urun!.HacimDm3) >= 0.95m * Math.Max(1, g.First().Goz!.KapasiteDm3))
            .Select(g => g.First().Goz!.Kod).OrderBy(k => k).ToList();
        // Onlarca satır diğer uyarıları boğmasın diye tek satırda özetlenir
        return dolu.Count == 0 ? [] : [new Uyari(UyariSeviyesi.Dikkat, "Dolu göz",
            $"{dolu.Count} göz dolu (%95+): {string.Join(", ", dolu.Take(8))}{(dolu.Count > 8 ? " …" : "")}", "depo3b")];
    }
}

public class GecikmeUyarisi : UyariKaynagi
{
    public override async Task<IEnumerable<Uyari>> UretAsync(DepoDbContext db, DateTime simdi, CancellationToken ct)
    {
        var sevkiyatlar = await db.Sevkiyatlar.AsNoTracking()
            .Where(s => s.AktifMi && s.Durum != SevkiyatDurumu.Tamamlandi && s.Durum != SevkiyatDurumu.Iptal).ToListAsync(ct);
        var siparisler = await db.Siparisler.AsNoTracking().OfType<SatisSiparisi>()
            .Where(s => s.Durum != SiparisDurumu.Tamamlandi && s.Durum != SiparisDurumu.Iptal && s.IstenenTarih != null && s.IstenenTarih < simdi)
            .ToListAsync(ct);
        return sevkiyatlar.Where(s => s.GecikmeliMi)
            .Select(s => new Uyari(UyariSeviyesi.Dikkat, "Geciken sevkiyat", $"{s.SevkiyatNo}: {s.Gecikme.TotalHours:N0} saat", "sevkiyat"))
            .Concat(siparisler.Select(s => new Uyari(UyariSeviyesi.Kritik, "Geciken sipariş", $"{s.SiparisNo}: istenen {s.IstenenTarih:dd.MM}", "cikis")));
    }
}

public class UyariServisi(DepoDbContext db)
{
    private static readonly UyariKaynagi[] Kaynaklar = [new KritikStokUyarisi(), new SonKullanmaUyarisi(), new DoluGozUyarisi(), new GecikmeUyarisi()];

    public async Task<List<Uyari>> ListeAsync(CancellationToken ct = default)
    {
        var liste = new List<Uyari>();
        foreach (var k in Kaynaklar) liste.AddRange(await k.UretAsync(db, DateTime.UtcNow, ct));
        return liste.OrderBy(u => u.Seviye).ThenBy(u => u.Tur).ToList();
    }
}
