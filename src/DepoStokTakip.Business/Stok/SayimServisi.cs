using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.Entities.Sayim;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Stok;

/// <summary>Döngüsel sayım: bir koridorun listesi çıkarılır, sayılan kg girilir, farklar düzeltme hareketi olur.</summary>
public class SayimServisi(DepoDbContext db, StokHareketServisi stok)
{
    public Task<SayimOturumu?> AcikOturumAsync(CancellationToken ct = default) =>
        db.SayimOturumlari.AsNoTracking()
            .Include(o => o.Satirlar).ThenInclude(s => s.Goz)
            .Include(o => o.Satirlar).ThenInclude(s => s.Urun)
            .Where(o => o.Durum == SayimDurumu.Acik).OrderByDescending(o => o.Id).FirstOrDefaultAsync(ct);

    public async Task<Sonuc> BaslatAsync(string koridor, CancellationToken ct = default)
    {
        if (await db.SayimOturumlari.AnyAsync(o => o.Durum == SayimDurumu.Acik, ct))
            return Sonuc.Hata("Açık bir sayım var; önce onu tamamlayın veya iptal edin.");
        var kayitlar = await db.StokKayitlari.Where(s => s.Miktar > 0 && s.Goz!.Raf!.Koridor == koridor).ToListAsync(ct);
        if (kayitlar.Count == 0) return Sonuc.Hata($"{koridor} koridorunda sayılacak stok yok.");

        db.SayimOturumlari.Add(new SayimOturumu
        {
            SayimNo = NumaraUretici.Uret("SAY"), Tip = SayimTipi.Dongusel,
            Satirlar = kayitlar.Select(k => new SayimSatiri { GozId = k.GozId, UrunId = k.UrunId, LotNo = k.LotNo, SistemMiktari = k.Miktar }).ToList()
        });
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{koridor} koridoru için {kayitlar.Count} satırlık sayım açıldı.");
    }

    /// <summary>
    /// Aylık sayım: yalnız vadesi gelen ürünler (son 90 günün çıkış değerine göre A: ayda bir, B: üç ayda bir, C: yılda bir).
    /// Yıllık sayım: depodaki bütün stok.
    /// </summary>
    public async Task<Sonuc> PlanBaslatAsync(SayimTipi tip, CancellationToken ct = default)
    {
        if (await db.SayimOturumlari.AnyAsync(o => o.Durum == SayimDurumu.Acik, ct))
            return Sonuc.Hata("Açık bir sayım var; önce onu tamamlayın veya iptal edin.");
        var kayitlar = await db.StokKayitlari.AsNoTracking().Where(s => s.Miktar > 0).ToListAsync(ct);
        if (tip == SayimTipi.Aylik)
        {
            var vadeli = await VadesiGelenUrunlerAsync(ct);
            kayitlar = kayitlar.Where(k => vadeli.Contains(k.UrunId)).ToList();
        }
        if (kayitlar.Count == 0) return Sonuc.Hata("Sayılacak stok yok (vadesi gelen ürün kalmadı).");
        db.SayimOturumlari.Add(new SayimOturumu
        {
            SayimNo = NumaraUretici.Uret(tip == SayimTipi.Tam ? "YIL" : "AY"), Tip = tip,
            Satirlar = kayitlar.Select(k => new SayimSatiri { GozId = k.GozId, UrunId = k.UrunId, LotNo = k.LotNo, SistemMiktari = k.Miktar }).ToList()
        });
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{(tip == SayimTipi.Tam ? "Yıllık" : "Aylık")} sayım açıldı: {kayitlar.Count} satır, {kayitlar.Select(k => k.UrunId).Distinct().Count()} iplik.");
    }

    public async Task<HashSet<int>> VadesiGelenUrunlerAsync(CancellationToken ct = default)
    {
        var simdi = DateTime.UtcNow;
        var sinir = simdi.AddDays(-90);
        var cikis = await db.StokHareketleri.OfType<CikisHareketi>().Where(h => h.Tarih >= sinir)
            .GroupBy(h => h.UrunId).Select(g => new { g.Key, Kg = g.Sum(h => h.Miktar) }).ToDictionaryAsync(x => x.Key, x => x.Kg, ct);
        var urunler = await db.Urunler.AsNoTracking().Where(u => u.AktifMi).ToListAsync(ct);
        var sirali = urunler.OrderByDescending(u => cikis.GetValueOrDefault(u.Id) * u.BirimFiyat).ToList();
        var toplam = sirali.Sum(u => cikis.GetValueOrDefault(u.Id) * u.BirimFiyat);
        var sayilan = (await db.SayimSatirlari.AsNoTracking()
                .Where(s => s.SayilanMiktar != null && s.SayimOturumu!.Durum == SayimDurumu.Tamamlandi)
                .Select(s => new { s.UrunId, s.SayimOturumu!.Bitis }).ToListAsync(ct))
            .GroupBy(s => s.UrunId).ToDictionary(g => g.Key, g => g.Max(s => s.Bitis));

        var sonuc = new HashSet<int>();
        decimal birikim = 0;
        foreach (var u in sirali)
        {
            var oran = toplam == 0 ? 0 : birikim / toplam;
            birikim += cikis.GetValueOrDefault(u.Id) * u.BirimFiyat;
            var aralik = oran < 0.8m ? 30 : oran < 0.95m ? 90 : 365;
            if (sayilan.GetValueOrDefault(u.Id) is not { } son || (simdi - son).TotalDays >= aralik) sonuc.Add(u.Id);
        }
        return sonuc;
    }

    public async Task<Sonuc> SayAsync(int satirId, decimal miktar, int? kullaniciId, CancellationToken ct = default)
    {
        if (miktar < 0) return Sonuc.Hata("Sayılan miktar eksi olamaz.");
        var satir = await db.SayimSatirlari.Include(s => s.SayimOturumu).FirstOrDefaultAsync(s => s.Id == satirId, ct);
        if (satir?.SayimOturumu?.Durum != SayimDurumu.Acik) return Sonuc.Hata("Açık sayım satırı bulunamadı.");
        satir.SayilanMiktar = miktar;
        satir.SayanKullaniciId = kullaniciId;
        satir.SayimAdedi++;
        satir.IkinciSayimBekliyor = satir.SayimAdedi == 1 && satir.BuyukFark;
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam(satir.IkinciSayimBekliyor ? "Fark büyük: bu gözü bir kez daha sayın." : "");
    }

    /// <summary>Sayılmayan satırlara dokunulmaz. Fark, uygulama anındaki stok üzerinden hesaplanır.</summary>
    public async Task<Sonuc> TamamlaAsync(int oturumId, int? kullaniciId, CancellationToken ct = default)
    {
        var satirlar = await db.SayimSatirlari.AsNoTracking()
            .Where(s => s.SayimOturumuId == oturumId && s.SayimOturumu!.Durum == SayimDurumu.Acik).ToListAsync(ct);
        if (!satirlar.Any(s => s.SayilanMiktar is not null)) return Sonuc.Hata("Henüz sayılmış satır yok.");

        if (satirlar.Count(s => s.IkinciSayimBekliyor) is > 0 and var bekleyen)
            return Sonuc.Hata($"{bekleyen} satır ikinci sayım bekliyor.");
        if (satirlar.Any(s => s.BuyukFark) && await db.Kullanicilar.AnyAsync(k => k.Id == kullaniciId && k.Rol == KullaniciRolu.Operator, ct))
            return Sonuc.Hata("Büyük farklar var: sayımı birim şefi veya depo müdürü onaylamalı.");

        var duzeltilen = 0;
        foreach (var s in satirlar.Where(s => s.SayilanMiktar is not null && s.Fark != 0))
        {
            var guncel = await db.StokKayitlari.Where(k => k.UrunId == s.UrunId && k.GozId == s.GozId && k.LotNo == s.LotNo)
                .Select(k => k.Miktar).FirstOrDefaultAsync(ct);
            if (guncel == s.SayilanMiktar) continue;
            var sonuc = await stok.UygulaAsync(new SayimDuzeltmeHareketi
            {
                UrunId = s.UrunId, GozId = s.GozId, LotNo = s.LotNo, SistemMiktari = guncel, SayilanMiktar = s.SayilanMiktar!.Value,
                Miktar = Math.Abs(s.SayilanMiktar!.Value - guncel), SayimOturumuId = oturumId, KullaniciId = kullaniciId
            }, ct);
            if (!sonuc.Basarili) return Sonuc.Hata(sonuc.Mesaj);
            duzeltilen++;
        }
        await KapatAsync(oturumId, SayimDurumu.Tamamlandi, ct);
        return Sonuc.Tamam($"Sayım tamamlandı, {duzeltilen} satırda stok düzeltildi.");
    }

    public async Task KapatAsync(int oturumId, SayimDurumu durum, CancellationToken ct = default)
    {
        var o = await db.SayimOturumlari.FirstAsync(x => x.Id == oturumId, ct);
        o.Durum = durum;
        o.Bitis = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}
