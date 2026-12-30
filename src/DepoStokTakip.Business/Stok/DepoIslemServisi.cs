using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;
using LokasyonOlusturucu = DepoStokTakip.Business.Lokasyon.DepoYerlesimOlusturucu;

namespace DepoStokTakip.Business.Stok;

public record StokSatiri(int KayitId, int UrunId, string Iplik, string Lot, int GozId, string Goz, decimal Kg);
public record GozSatiri(int Id, string Bolge, string Kod, string Barkod, string Tip, decimal Kg, string Durum);

/// <summary>Elle transfer, karantina kalite kararı (stoğa al / tedarikçiye iade / imha) ve depo yapısı.</summary>
public class DepoIslemServisi(DepoDbContext db, StokHareketServisi stok)
{
    public async Task<List<StokSatiri>> StoklarAsync(bool yalnizKarantina, CancellationToken ct = default) =>
        await db.StokKayitlari.AsNoTracking()
            .Where(s => s.Miktar > 0 && (!yalnizKarantina || s.Goz!.Raf!.Bolge!.Tip == BolgeTipi.Iade))
            .OrderBy(s => s.Goz!.Kod)
            .Select(s => new StokSatiri(s.Id, s.UrunId, s.Urun!.Ad, s.LotNo, s.GozId, s.Goz!.Kod, s.Miktar)).ToListAsync(ct);

    public async Task<Sonuc> TasiAsync(StokSatiri kaynak, string hedefGoz, decimal kg, int? kullaniciId, string aciklama = "Transfer", CancellationToken ct = default)
    {
        var kod = hedefGoz.Trim().ToUpperInvariant();
        if (kod.Length == 0) return Sonuc.Hata("Hedef gözü listeden seçin veya kodunu yazın.");
        var hedef = await db.Gozler.FirstOrDefaultAsync(g => g.Kod == kod || g.Barkod == kod, ct);
        if (hedef is null) return Sonuc.Hata($"{kod} kodlu göz bu depoda yok.");
        var sonuc = await stok.UygulaAsync(new TransferHareketi
        {
            UrunId = kaynak.UrunId, LotNo = kaynak.Lot, Miktar = kg, KaynakGozId = kaynak.GozId, HedefGozId = hedef.Id,
            KullaniciId = kullaniciId, Aciklama = aciklama
        }, ct);
        return sonuc.Basarili ? Sonuc.Tamam($"{kg:#,##0.##} kg {kaynak.Goz} → {hedef.Kod} taşındı.") : Sonuc.Hata(sonuc.Mesaj);
    }

    /// <summary>Kalite onayı: karantinadaki mal ilk boş stok gözüne döner.</summary>
    public async Task<Sonuc> StogaAlAsync(StokSatiri k, int? kullaniciId, CancellationToken ct = default)
    {
        var hedef = await db.Gozler.Where(g => g.AktifMi && !g.Kilitli && g.Raf!.Bolge!.Tip == BolgeTipi.Normal
                && !db.StokKayitlari.Any(s => s.GozId == g.Id && s.Miktar > 0)).OrderBy(g => g.Tip).ThenBy(g => g.Kod)
            .Select(g => g.Kod).FirstOrDefaultAsync(ct);
        return hedef is null ? Sonuc.Hata("Boş stok gözü yok.") : await TasiAsync(k, hedef, k.Kg, kullaniciId, "Kalite onayı", ct);
    }

    public async Task<Sonuc> TedarikciyeIadeAsync(StokSatiri k, int tedarikciId, string neden, int? kullaniciId, CancellationToken ct = default)
    {
        if (!await db.Tedarikciler.AnyAsync(t => t.Id == tedarikciId, ct)) return Sonuc.Hata("Tedarikçi seçin.");
        var sonuc = await stok.UygulaAsync(new TedarikciIadeHareketi
        {
            UrunId = k.UrunId, LotNo = k.Lot, Miktar = k.Kg, KaynakGozId = k.GozId, TedarikciId = tedarikciId,
            KullaniciId = kullaniciId, Aciklama = neden
        }, ct);
        return sonuc.Basarili ? Sonuc.Tamam($"{k.Kg:#,##0.##} kg tedarikçiye iade edildi ({sonuc.Veri!.HareketNo}).") : Sonuc.Hata(sonuc.Mesaj);
    }

    public async Task<Sonuc> ImhaAsync(StokSatiri k, string neden, int? kullaniciId, CancellationToken ct = default)
    {
        var sonuc = await stok.UygulaAsync(new FireHareketi
        {
            UrunId = k.UrunId, LotNo = k.Lot, Miktar = k.Kg, GozId = k.GozId, Neden = FireNedeni.Hasarli,
            KullaniciId = kullaniciId, Aciklama = "İmha: " + neden
        }, ct);
        return sonuc.Basarili ? Sonuc.Tamam($"{k.Kg:#,##0.##} kg imha edildi.") : Sonuc.Hata(sonuc.Mesaj);
    }

    // ---------- Depo yapısı ----------
    public async Task<List<GozSatiri>> GozlerAsync(CancellationToken ct = default)
    {
        var dolu = (await db.StokKayitlari.AsNoTracking().Where(s => s.Miktar > 0).ToListAsync(ct))
            .GroupBy(s => s.GozId).ToDictionary(g => g.Key, g => g.Sum(s => s.Miktar));
        var gozler = await db.Gozler.AsNoTracking().Include(g => g.Raf).ThenInclude(r => r!.Bolge).OrderBy(g => g.Kod).ToListAsync(ct);
        return gozler.Select(g => new GozSatiri(g.Id, g.Raf!.Bolge!.Ad, g.Kod, g.Barkod, g.Tip == GozTipi.Toplama ? "Toplama" : "Yedek",
            dolu.GetValueOrDefault(g.Id), g.Kilitli ? "Kilitli" : dolu.ContainsKey(g.Id) ? "Dolu" : "Boş")).ToList();
    }

    public async Task<Sonuc> KilitDegistirAsync(int gozId, CancellationToken ct = default)
    {
        var g = await db.Gozler.FirstOrDefaultAsync(x => x.Id == gozId, ct);
        if (g is null) return Sonuc.Hata("Göz bulunamadı.");
        g.Kilitli = !g.Kilitli;
        new LogServisi(db).Ekle(null, g.Kilitli ? "Göz kilitlendi" : "Göz kilidi açıldı", g.Kod);
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{g.Kod} {(g.Kilitli ? "kilitlendi" : "açıldı")}.");
    }

    public async Task<Sonuc> KoridorEkleAsync(int bolgeId, string harf, int rafSayisi, int kat, int goz, CancellationToken ct = default)
    {
        harf = harf.Trim().ToUpperInvariant();
        if (harf.Length is 0 or > 3) return Sonuc.Hata("Koridor adı 1-3 harf olmalı.");
        if (rafSayisi is < 1 or > 20 || kat is < 1 or > 6 || goz is < 1 or > 10) return Sonuc.Hata("Raf 1-20, kat 1-6, göz 1-10 aralığında olmalı.");
        if (await db.Raflar.AnyAsync(r => r.Koridor == harf, ct)) return Sonuc.Hata($"{harf} koridoru zaten var.");
        var bolge = await db.Bolgeler.FirstOrDefaultAsync(b => b.Id == bolgeId, ct);
        if (bolge is null) return Sonuc.Hata("Bölge seçin.");
        var enAlt = await db.Raflar.MaxAsync(r => (decimal?)r.KonumY, ct) ?? 0;
        var onEk = await db.DepoBinalari.Where(d => d.Id == bolge.DepoBinasiId).Select(d => d.GozOnEki).FirstOrDefaultAsync(ct) ?? "";
        var raflar = LokasyonOlusturucu.RaflariOlustur(bolge, new([harf], rafSayisi, kat, goz, BaslangicY: enAlt + 5.5m, GozOnEki: onEk));
        db.Raflar.AddRange(raflar);
        new LogServisi(db).Ekle(null, "Koridor eklendi", $"{harf} · {raflar.Sum(r => r.Gozler.Count)} göz");
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{harf} koridoru eklendi: {raflar.Sum(r => r.Gozler.Count)} göz.");
    }

    /// <summary>Yanlış açılan koridor silinir. Bir kez bile mal konmuş koridor silinmez; gözleri kilitlenebilir.</summary>
    public async Task<Sonuc> KoridorSilAsync(string harf, CancellationToken ct = default)
    {
        var raflar = await db.Raflar.Include(r => r.Gozler).Where(r => r.Koridor == harf).ToListAsync(ct);
        if (raflar.Count == 0) return Sonuc.Hata("Koridor bulunamadı.");
        var gozler = raflar.SelectMany(r => r.Gozler).Select(g => g.Id).ToList();
        if (await db.StokKayitlari.AnyAsync(s => gozler.Contains(s.GozId), ct) || await db.SayimSatirlari.AnyAsync(s => gozler.Contains(s.GozId), ct))
            return Sonuc.Hata($"{harf} koridoru daha önce kullanılmış, silinemez. Kullanılmasın istiyorsanız gözlerini kilitleyin.");
        db.Raflar.RemoveRange(raflar);
        new LogServisi(db).Ekle(null, "Koridor silindi", $"{harf} · {gozler.Count} göz");
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{harf} koridoru silindi: {gozler.Count} göz.");
    }
}
