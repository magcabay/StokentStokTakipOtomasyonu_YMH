using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Siparisler;

public record SiparisToplamaSatiri(int KalemId, int UrunId, string UrunAdi, int GozId, string GozKodu,
    string LotNo, DateOnly? Skt, decimal Miktar, bool Ayrilmis = false);

public record DalgaSatiri(string Goz, string Urun, string Lot, decimal Kg, string Siparis);

public record StratejiKarsilastirmasi(string Strateji, string Aciklama, int GozSayisi, int LotSayisi,
    decimal UzaklikM, string Lotlar, string Not);

public record SiparisPlani(List<SiparisToplamaSatiri> Adimlar, List<string> Eksikler, List<string> Uyarilar);

/// <summary>Satış siparişleri: stratejiye göre (varsayılan FEFO) toplama listesi ve toplamanın stoktan düşülmesi.</summary>
public class SatisSiparisServisi(DepoDbContext db, StokHareketServisi stok)
{
    /// <summary>Serbest stoktan toplanacak lotların seçim stratejisi; verilmezse uygulamada seçili olan.</summary>
    public LotSecimStratejisi? Strateji { get; init; }

    public Task<List<SatisSiparisi>> AcikSiparislerAsync(CancellationToken ct = default) =>
        db.Siparisler.OfType<SatisSiparisi>().AsNoTracking()
            .Include(s => s.Cari)
            .Include(s => s.Kalemler).ThenInclude(k => k.Urun)
            .Where(s => s.AktifMi && s.Durum != SiparisDurumu.Tamamlandi && s.Durum != SiparisDurumu.Iptal)
            .OrderByDescending(s => s.Oncelik).ThenBy(s => s.IstenenTarih)
            .ToListAsync(ct);

    public async Task<Sonuc> OlusturAsync(int musteriId, SiparisOnceligi oncelik, DateTime? istenen,
        IReadOnlyList<(int UrunId, decimal Kg)> kalemler, CancellationToken ct = default)
    {
        if (!await db.Musteriler.AnyAsync(m => m.Id == musteriId && m.AktifMi, ct)) return Sonuc.Hata("Müşteri seçin.");
        if (kalemler.Count == 0 || kalemler.Any(k => k.Kg <= 0)) return Sonuc.Hata("En az bir kalem ve pozitif miktar gerekli.");
        var sira = await db.Siparisler.IgnoreQueryFilters().CountAsync(ct) + 1;   // numara şirket genelinde tekil
        while (await db.Siparisler.AnyAsync(x => x.SiparisNo == $"SS-{sira:0000}", ct)) sira++;
        var siparis = new SatisSiparisi
        {
            SiparisNo = $"SS-{sira:0000}", CariId = musteriId, Oncelik = oncelik, Durum = SiparisDurumu.Onaylandi,
            IstenenTarih = istenen?.ToUniversalTime()
        };
        foreach (var (urunId, kg) in kalemler)
        {
            var urun = await db.Urunler.FirstAsync(u => u.Id == urunId, ct);
            siparis.Kalemler.Add(new SiparisKalemi { UrunId = urunId, Miktar = kg, BirimFiyat = urun.BirimFiyat });
        }
        db.Siparisler.Add(siparis);
        new LogServisi(db).Ekle(null, "Satış siparişi", $"{siparis.SiparisNo} oluşturuldu");
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{siparis.SiparisNo} oluşturuldu.");
    }

    public async Task<Sonuc> IptalAsync(int siparisId, CancellationToken ct = default)
    {
        var s = await GetirAsync(siparisId, ct);
        if (s is null || s.Durum is SiparisDurumu.Tamamlandi or SiparisDurumu.Iptal) return Sonuc.Hata("Sipariş iptal edilemez.");
        await new RezervasyonServisi(db).BirakAsync(siparisId, ct);   // ayrılmış stok yoksa sorun değil
        s.Durum = SiparisDurumu.Iptal;
        new LogServisi(db).Ekle(null, "Sipariş iptali", s.SiparisNo);
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{s.SiparisNo} iptal edildi.");
    }

    /// <summary>Dalga toplama: seçilen siparişlerin stoğu ayrılır, tek listede göz sırasıyla birleştirilir.</summary>
    public async Task<Sonuc<List<DalgaSatiri>>> DalgaHazirlaAsync(IReadOnlyList<int> siparisIdleri, CancellationToken ct = default)
    {
        if (siparisIdleri.Count < 2) return Sonuc<List<DalgaSatiri>>.Hata("Dalga için en az iki sipariş seçin.");
        var uyarilar = new List<string>();
        var satirlar = new List<DalgaSatiri>();
        foreach (var id in siparisIdleri)
        {
            var ayirma = await new RezervasyonServisi(db).AyirAsync(id, ct);
            if (!ayirma.Basarili) uyarilar.Add(ayirma.Mesaj);
            var plan = await ToplamaListesiAsync(id, ct);
            if (!plan.Basarili) continue;
            var no = await db.Siparisler.Where(s => s.Id == id).Select(s => s.SiparisNo).FirstAsync(ct);
            satirlar.AddRange(plan.Veri!.Adimlar.Select(a => new DalgaSatiri(a.GozKodu, a.UrunAdi, a.LotNo, a.Miktar, no)));
        }
        return satirlar.Count == 0
            ? Sonuc<List<DalgaSatiri>>.Hata("Seçilen siparişler için toplanacak stok yok.")
            : Sonuc<List<DalgaSatiri>>.Tamam(satirlar.OrderBy(x => x.Goz).ThenBy(x => x.Siparis).ToList(), string.Join(" ", uyarilar));
    }

    public async Task<Sonuc> DalgaOnaylaAsync(IReadOnlyList<int> siparisIdleri, int? kullaniciId, CancellationToken ct = default)
    {
        var mesajlar = new List<string>();
        foreach (var id in siparisIdleri)
            mesajlar.Add((await ToplamayiOnaylaAsync(id, kullaniciId, ct)).Mesaj);
        return Sonuc.Tamam(string.Join(Environment.NewLine, mesajlar));
    }

    private Task<SatisSiparisi?> GetirAsync(int id, CancellationToken ct) =>
        db.Siparisler.OfType<SatisSiparisi>()
            .Include(s => s.Kalemler).ThenInclude(k => k.Urun)
            .FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<Sonuc<SiparisPlani>> ToplamaListesiAsync(int siparisId, CancellationToken ct = default)
    {
        var siparis = await GetirAsync(siparisId, ct);
        if (siparis is null) return Sonuc<SiparisPlani>.Hata("Sipariş bulunamadı.");

        var planlayici = new ToplamaPlanlayici(db, Strateji);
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
            var plan = await planlayici.PlanlaAsync(grup.Key, istenen, ct, await ToplamaPlanlayici.OncekiLotAsync(db, siparis.CariId, grup.Key, ct));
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

    /// <summary>Aynı sipariş için her lot seçim stratejisinin planını yan yana çıkarır (stok değişmez).</summary>
    public async Task<List<StratejiKarsilastirmasi>> StratejileriKarsilastirAsync(int siparisId, CancellationToken ct = default)
    {
        var sonuc = new List<StratejiKarsilastirmasi>();
        foreach (var strateji in LotSecimStratejisi.Tumu)
        {
            var plan = await new SatisSiparisServisi(db, stok) { Strateji = strateji }.ToplamaListesiAsync(siparisId, ct);
            if (!plan.Basarili) { sonuc.Add(new(strateji.Ad, strateji.Aciklama, 0, 0, 0, "", plan.Mesaj)); continue; }
            var adimlar = plan.Veri!.Adimlar;
            var gozIdler = adimlar.Select(a => a.GozId).Distinct().ToList();
            var gozler = await db.Gozler.AsNoTracking().Include(g => g.Raf).Where(g => gozIdler.Contains(g.Id)).ToListAsync(ct);
            sonuc.Add(new(strateji.Ad, strateji.Aciklama, gozIdler.Count, adimlar.Select(a => a.LotNo).Distinct().Count(),
                Math.Round(gozler.Sum(EnYakinGozStratejisi.Mesafe), 1),
                string.Join(", ", adimlar.Select(a => a.LotNo).Distinct().Take(3)),
                string.Join(" ", plan.Veri.Uyarilar.Concat(plan.Veri.Eksikler))));
        }
        return sonuc;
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
