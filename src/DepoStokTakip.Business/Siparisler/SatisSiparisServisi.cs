using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Siparisler;

public record SiparisToplamaSatiri(int KalemId, int UrunId, string UrunAdi, int GozId, string GozKodu,
    string LotNo, DateOnly? Skt, decimal Miktar, bool Ayrilmis = false);

public record SiparisPlani(List<SiparisToplamaSatiri> Adimlar, List<string> Eksikler, List<string> Uyarilar);

/// <summary>Satış siparişleri: FEFO toplama listesi ve toplamanın stoktan düşülmesi.</summary>
public class SatisSiparisServisi(DepoDbContext db, StokHareketServisi stok)
{
    public Task<List<SatisSiparisi>> AcikSiparislerAsync(CancellationToken ct = default) =>
        db.Siparisler.OfType<SatisSiparisi>().AsNoTracking()
            .Include(s => s.Cari)
            .Include(s => s.Kalemler).ThenInclude(k => k.Urun)
            .Where(s => s.AktifMi && s.Durum != SiparisDurumu.Tamamlandi && s.Durum != SiparisDurumu.Iptal)
            .OrderByDescending(s => s.Oncelik).ThenBy(s => s.IstenenTarih)
            .ToListAsync(ct);

    private Task<SatisSiparisi?> GetirAsync(int id, CancellationToken ct) =>
        db.Siparisler.OfType<SatisSiparisi>()
            .Include(s => s.Kalemler).ThenInclude(k => k.Urun)
            .FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<Sonuc<SiparisPlani>> ToplamaListesiAsync(int siparisId, CancellationToken ct = default)
    {
        var siparis = await GetirAsync(siparisId, ct);
        if (siparis is null) return Sonuc<SiparisPlani>.Hata("Sipariş bulunamadı.");

        var planlayici = new ToplamaPlanlayici(db);
        var adimlar = new List<SiparisToplamaSatiri>();
        var eksikler = new List<string>();
        var uyarilar = new List<string>();
        // Aynı ürün iki kalemde geçerse aynı stok iki kez planlanmasın diye ürün bazında toplanır
        foreach (var grup in siparis.Kalemler.Where(k => k.KalanMiktar > 0).GroupBy(k => k.UrunId))
        {
            var kalem = grup.First();
            var istenen = grup.Sum(k => k.KalanMiktar);
            // Önce bu siparişe ayrılmış stok kullanılır, kalan serbest stoktan planlanır
            var ayrilanlar = await db.StokRezervasyonlari.AsNoTracking().Where(r => r.SiparisId == siparisId && r.UrunId == grup.Key).ToListAsync(ct);
            foreach (var r in ayrilanlar)
            {
                var al = Math.Min(r.Miktar, istenen);
                if (al <= 0) break;
                var gozKodu = await db.Gozler.Where(g => g.Id == r.GozId).Select(g => g.Kod).FirstAsync(ct);
                adimlar.Add(new SiparisToplamaSatiri(kalem.Id, grup.Key, kalem.Urun!.Ad, r.GozId, gozKodu, r.LotNo, null, al, true));
                istenen -= al;
            }
            if (istenen <= 0) continue;
            var plan = await planlayici.PlanlaAsync(grup.Key, istenen, ct);
            if (!plan.Basarili)
            {
                eksikler.Add($"{kalem.Urun!.Ad}: {plan.Mesaj}");
                continue;
            }
            if (plan.Mesaj.Length > 0) uyarilar.Add($"{kalem.Urun!.Ad}: {plan.Mesaj}");
            adimlar.AddRange(plan.Veri!.Select(a => new SiparisToplamaSatiri(
                kalem.Id, grup.Key, kalem.Urun!.Ad, a.GozId, a.GozKodu, a.LotNo, a.Skt, a.Miktar)));
        }
        return Sonuc<SiparisPlani>.Tamam(new SiparisPlani(adimlar.OrderBy(a => a.GozKodu).ToList(), eksikler, uyarilar));
    }

    /// <summary>Toplama listesindeki her adımı çıkış hareketi olarak işler ve sipariş durumunu günceller.</summary>
    public async Task<Sonuc> ToplamayiOnaylaAsync(int siparisId, int? kullaniciId, CancellationToken ct = default)
    {
        var plan = await ToplamaListesiAsync(siparisId, ct);
        if (!plan.Basarili) return Sonuc.Hata(plan.Mesaj);
        if (plan.Veri!.Adimlar.Count == 0) return Sonuc.Hata("Toplanacak stok yok.");

        var siparis = (await GetirAsync(siparisId, ct))!;
        string? hata = null;
        foreach (var adim in plan.Veri.Adimlar)
        {
            var sonuc = await stok.UygulaAsync(new CikisHareketi
            {
                UrunId = adim.UrunId, Miktar = adim.Miktar, KaynakGozId = adim.GozId, LotNo = adim.LotNo, Skt = adim.Skt,
                SiparisId = siparisId, MusteriId = siparis.CariId, KullaniciId = kullaniciId, BelgeNo = siparis.SiparisNo
            }, ct);
            if (!sonuc.Basarili) { hata = sonuc.Mesaj; break; }

            // Hata sonrası ChangeTracker temizlenebildiği için sipariş her adımda taze okunur
            siparis = (await GetirAsync(siparisId, ct))!;
            var dagitilacak = adim.Miktar;
            foreach (var k in siparis.Kalemler.Where(k => k.UrunId == adim.UrunId && k.KalanMiktar > 0))
            {
                var pay = Math.Min(dagitilacak, k.KalanMiktar);
                k.KarsilananMiktar += pay;
                dagitilacak -= pay;
                if (dagitilacak <= 0) break;
            }
            siparis.Durum = siparis.TamamenKarsilandiMi ? SiparisDurumu.Tamamlandi : SiparisDurumu.KismenKarsilandi;
            await db.SaveChangesAsync(ct);
        }

        if (hata is not null) return Sonuc.Hata(hata);
        return Sonuc.Tamam(plan.Veri.Eksikler.Count == 0
            ? $"{siparis.SiparisNo} toplandı."
            : $"{siparis.SiparisNo} kısmen toplandı; eksik ürünler var.");
    }
}
