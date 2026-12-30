using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Pano;

public record PanoOzeti(int KritikUrunSayisi, decimal DolulukYuzdesi, int YoldakiAracSayisi, int BugunGelenAracSayisi,
    int BugunGidenAracSayisi, decimal ToplamStokDegeri);

public record RampaSatiri(DateTime Baslangic, string RampaKodu, TasimaTuru TasimaTuru, string AracTanimi,
    SevkiyatYonu Yon, SevkiyatDurumu Durum, TimeSpan Gecikme, string SevkiyatNo);

public record TukenmeSatiri(int UrunId, string UrunAdi, decimal Stok, decimal MinStok, decimal GunlukTuketim, int? KalanGun);

public record GunlukHareket(DateOnly Gun, decimal Giris, decimal Cikis);

public record KategoriDegeri(string Kategori, decimal Deger);

/// <summary>Ana ekrandaki kartların ve listelerin verisi.</summary>
public class PanoServisi(DepoDbContext db)
{
    public const int TuketimPenceresiGun = 30;

    public async Task<PanoOzeti> OzetAsync(DateTime? simdi = null, CancellationToken ct = default)
    {
        var an = simdi ?? DateTime.UtcNow;
        var (gunBas, gunSon) = GunAraligi(an);

        var urunStoklari = await UrunStoklariAsync(ct);
        var kritik = urunStoklari.Count(u => u.MinStok > 0 && u.Stok < u.MinStok);
        var deger = urunStoklari.Sum(u => u.Stok * u.BirimFiyat);

        var toplamGoz = await db.Gozler.CountAsync(g => g.AktifMi && g.Raf!.Bolge!.Tip != Entities.Lokasyon.BolgeTipi.MalKabul, ct);
        var doluGoz = await db.StokKayitlari.Where(s => s.Miktar > 0).Select(s => s.GozId).Distinct().CountAsync(ct);
        var doluluk = toplamGoz == 0 ? 0 : Math.Round(100m * doluGoz / toplamGoz, 1);

        var aktifSevkiyatlar = db.Sevkiyatlar.Where(s => s.AktifMi && s.Durum != SevkiyatDurumu.Tamamlandi && s.Durum != SevkiyatDurumu.Iptal);
        var yolda = await aktifSevkiyatlar.CountAsync(s => s.Durum == SevkiyatDurumu.Yolda || s.Durum == SevkiyatDurumu.LimandaGumrukte, ct);
        var bugunGelen = await aktifSevkiyatlar.CountAsync(s => s.Yon == SevkiyatYonu.Gelen && s.TahminiVaris >= gunBas && s.TahminiVaris < gunSon, ct);
        var bugunGiden = await aktifSevkiyatlar.CountAsync(s => s.Yon == SevkiyatYonu.Giden && s.PlanlananCikis >= gunBas && s.PlanlananCikis < gunSon, ct);

        return new PanoOzeti(kritik, doluluk, yolda, bugunGelen, bugunGiden, deger);
    }

    public async Task<List<RampaSatiri>> BugunkuRampalarAsync(DateTime? simdi = null, CancellationToken ct = default)
    {
        var (gunBas, gunSon) = GunAraligi(simdi ?? DateTime.UtcNow);
        var randevular = await db.RampaRandevulari
            .Include(r => r.Rampa).Include(r => r.Sevkiyat).ThenInclude(s => s!.TasimaAraci)
            .Where(r => r.AktifMi && r.Baslangic >= gunBas && r.Baslangic < gunSon)
            .OrderBy(r => r.Baslangic)
            .ToListAsync(ct);

        return randevular.Select(r => new RampaSatiri(
            r.Baslangic, r.Rampa!.Kod, r.Sevkiyat!.TasimaAraci!.Tur, r.Sevkiyat.TasimaAraci.Tanim,
            r.Sevkiyat.Yon, r.Sevkiyat.Durum, r.Sevkiyat.Gecikme, r.Sevkiyat.SevkiyatNo)).ToList();
    }

    /// <summary>
    /// Son 30 günün ortalama günlük çıkışına göre kaç gün sonra biteceği. Pano için hızlı ve basit hesap;
    /// gelişmiş yöntemler (ML.NET SSA, Holt-Winters) stok tahmini ekranındadır (TahminServisi).
    /// </summary>
    public async Task<List<TukenmeSatiri>> YakindaTukenecekAsync(int adet = 8, DateTime? simdi = null, CancellationToken ct = default)
    {
        var an = simdi ?? DateTime.UtcNow;
        var baslangic = an.AddDays(-TuketimPenceresiGun);

        var cikislar = await db.StokHareketleri.OfType<CikisHareketi>()
            .Where(h => h.Tarih >= baslangic && h.Tarih <= an)
            .GroupBy(h => h.UrunId)
            .Select(g => new { UrunId = g.Key, Toplam = g.Sum(h => h.Miktar) })
            .ToDictionaryAsync(x => x.UrunId, x => x.Toplam, ct);

        var satirlar = (await UrunStoklariAsync(ct)).Select(u =>
        {
            var gunluk = cikislar.TryGetValue(u.Id, out var t) ? Math.Round(t / TuketimPenceresiGun, 2) : 0m;
            int? kalan = gunluk > 0 ? (int)Math.Floor(u.Stok / gunluk) : null;
            return new TukenmeSatiri(u.Id, u.Ad, u.Stok, u.MinStok, gunluk, kalan);
        });

        // Önce tüketimi olup en erken bitecekler, sonra tüketimi bilinmeyen ama minimumun altındakiler
        return satirlar
            .Where(s => s.KalanGun.HasValue || s.Stok < s.MinStok)
            .OrderBy(s => s.KalanGun ?? int.MaxValue)
            .ThenBy(s => s.MinStok == 0 ? 1 : s.Stok / s.MinStok)
            .Take(adet)
            .ToList();
    }

    /// <summary>Son günlerin toplam giriş ve çıkış miktarları (Türkiye gününe göre).</summary>
    public async Task<List<GunlukHareket>> GunlukHareketlerAsync(int gunSayisi = 14, DateTime? simdi = null, CancellationToken ct = default)
    {
        var an = simdi ?? DateTime.UtcNow;
        var ilkGun = GunAraligi(an).bas.AddDays(-(gunSayisi - 1));
        var girisler = await db.StokHareketleri.OfType<GirisHareketi>().Where(h => h.Tarih >= ilkGun && h.Tarih <= an).Select(h => new { h.Tarih, h.Miktar }).ToListAsync(ct);
        var cikislar = await db.StokHareketleri.OfType<CikisHareketi>().Where(h => h.Tarih >= ilkGun && h.Tarih <= an).Select(h => new { h.Tarih, h.Miktar }).ToListAsync(ct);
        var tz = TurkiyeSaati();

        return Enumerable.Range(0, gunSayisi).Select(i =>
        {
            var bas = ilkGun.AddDays(i);
            var son = bas.AddDays(1);
            return new GunlukHareket(DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(bas, tz)),
                girisler.Where(h => h.Tarih >= bas && h.Tarih < son).Sum(h => h.Miktar), cikislar.Where(h => h.Tarih >= bas && h.Tarih < son).Sum(h => h.Miktar));
        }).ToList();
    }

    public async Task<List<KategoriDegeri>> KategoriDegerleriAsync(int adet = 5, CancellationToken ct = default)
    {
        var kayitlar = await db.StokKayitlari.Where(s => s.Miktar > 0)
            .Select(s => new { Kategori = s.Urun!.Kategori!.Ad, s.Miktar, s.Urun.BirimFiyat })
            .ToListAsync(ct);
        return kayitlar.GroupBy(k => k.Kategori)
            .Select(g => new KategoriDegeri(g.Key, g.Sum(k => k.Miktar)))
            .OrderByDescending(k => k.Deger).Take(adet).ToList();
    }

    private record UrunStok(int Id, string Ad, decimal Stok, decimal MinStok, decimal BirimFiyat);

    private Task<List<UrunStok>> UrunStoklariAsync(CancellationToken ct) =>
        db.Urunler.Where(u => u.AktifMi)
            .Select(u => new UrunStok(u.Id, u.Ad,
                db.StokKayitlari.Where(s => s.UrunId == u.Id).Sum(s => s.Miktar), u.MinStok, u.BirimFiyat))
            .ToListAsync(ct);

    /// <summary>Türkiye saatine göre bugünün başı ve sonu (UTC).</summary>
    private static (DateTime bas, DateTime son) GunAraligi(DateTime anUtc)
    {
        var tz = TurkiyeSaati();
        var yerel = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(anUtc, DateTimeKind.Utc), tz).Date;
        var bas = TimeZoneInfo.ConvertTimeToUtc(yerel, tz);
        return (bas, bas.AddDays(1));
    }

    public static TimeZoneInfo TurkiyeSaati()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time"); }
    }
}
