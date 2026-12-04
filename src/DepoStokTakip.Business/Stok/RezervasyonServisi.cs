using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Stok;

/// <summary>Sipariş için stok ayırma: ayrılan mal başka siparişin toplama listesine girmez.</summary>
public class RezervasyonServisi(DepoDbContext db)
{
    public async Task<Sonuc> AyirAsync(int siparisId, CancellationToken ct = default)
    {
        var siparis = await db.Siparisler.OfType<SatisSiparisi>().Include(s => s.Kalemler).ThenInclude(k => k.Urun)
            .FirstOrDefaultAsync(s => s.Id == siparisId, ct);
        if (siparis is null) return Sonuc.Hata("Sipariş bulunamadı.");
        if (siparis.Durum is SiparisDurumu.Tamamlandi or SiparisDurumu.Iptal) return Sonuc.Hata("Kapanmış siparişe stok ayrılamaz.");

        var planlayici = new ToplamaPlanlayici(db);
        decimal ayrilan = 0;
        var eksik = new List<string>();
        foreach (var grup in siparis.Kalemler.Where(k => k.KalanMiktar > 0).GroupBy(k => k.UrunId))
        {
            var onceki = await db.StokRezervasyonlari.Where(r => r.SiparisId == siparisId && r.UrunId == grup.Key).SumAsync(r => r.Miktar, ct);
            var istenen = grup.Sum(k => k.KalanMiktar) - onceki;
            if (istenen <= 0) continue;
            var plan = await planlayici.PlanlaAsync(grup.Key, istenen, ct, await ToplamaPlanlayici.OncekiLotAsync(db, siparis.CariId, grup.Key, ct));
            if (!plan.Basarili) { eksik.Add(grup.First().Urun!.Ad); continue; }
            foreach (var a in plan.Veri!)
            {
                var kayit = await db.StokKayitlari.FirstAsync(s => s.UrunId == grup.Key && s.GozId == a.GozId && s.LotNo == a.LotNo, ct);
                kayit.RezerveEt(a.Miktar);
                db.StokRezervasyonlari.Add(new StokRezervasyonu { SiparisId = siparisId, UrunId = grup.Key, GozId = a.GozId, LotNo = a.LotNo, Miktar = a.Miktar });
                ayrilan += a.Miktar;
            }
            await db.SaveChangesAsync(ct);
        }
        if (ayrilan == 0)
            return eksik.Count > 0 ? Sonuc.Hata("Yeterli serbest stok yok: " + string.Join(", ", eksik)) : Sonuc.Tamam("Siparişin stoğu zaten ayrılmış.");
        new LogServisi(db).Ekle(null, "Stok ayırma", $"{siparis.SiparisNo} · {ayrilan:0.##} kg");
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{siparis.SiparisNo} için {ayrilan:#,##0.##} kg ayrıldı." + (eksik.Count > 0 ? " Yetmeyen: " + string.Join(", ", eksik) : ""));
    }

    public async Task<Sonuc> BirakAsync(int siparisId, CancellationToken ct = default)
    {
        var liste = await db.StokRezervasyonlari.Where(r => r.SiparisId == siparisId).ToListAsync(ct);
        if (liste.Count == 0) return Sonuc.Hata("Bu sipariş için ayrılmış stok yok.");
        foreach (var r in liste)
        {
            var kayit = await db.StokKayitlari.FirstOrDefaultAsync(s => s.UrunId == r.UrunId && s.GozId == r.GozId && s.LotNo == r.LotNo, ct);
            if (r.Miktar > 0) kayit?.RezervasyonuBirak(r.Miktar);
        }
        db.StokRezervasyonlari.RemoveRange(liste);
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam("Ayrılan stok serbest bırakıldı.");
    }

    public async Task<Dictionary<int, decimal>> AyrilanlarAsync(CancellationToken ct = default) =>
        (await db.StokRezervasyonlari.AsNoTracking().ToListAsync(ct)).GroupBy(r => r.SiparisId).ToDictionary(g => g.Key, g => g.Sum(r => r.Miktar));
}
