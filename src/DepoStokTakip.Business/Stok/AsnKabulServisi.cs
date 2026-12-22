using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Stok;

public record KabulIstegi(int UrunId, decimal Saglam, decimal Hasarli, string LotNo = "", DateOnly? Skt = null,
    int? TedarikciId = null, int? SevkiyatId = null, int? CrossDockSiparisId = null, int? KullaniciId = null, string? Aciklama = null);

/// <summary>
/// Mal kabulün tamamı: sağlam mal rafa, hasarlı mal karantinaya girer; ASN'e bağlıysa beklenen/gelen farkı işlenir;
/// cross-docking seçilirse mal beklemeden müşteri siparişine çıkar.
/// </summary>
public class AsnKabulServisi(DepoDbContext db, StokHareketServisi stok)
{
    private static readonly SevkiyatDurumu[] KabulEdilebilir =
        [SevkiyatDurumu.DepoKapisinda, SevkiyatDurumu.Rampada, SevkiyatDurumu.Bosaltildi];

    public Task<List<Sevkiyat>> BekleyenlerAsync(CancellationToken ct = default) =>
        db.Sevkiyatlar.AsNoTracking().Include(s => s.Cari).Include(s => s.Kalemler).ThenInclude(k => k.Urun)
            .Where(s => s.Yon == SevkiyatYonu.Gelen && KabulEdilebilir.Contains(s.Durum)).OrderBy(s => s.TahminiVaris).ToListAsync(ct);

    public async Task<Sonuc<List<YerlestirilenParti>>> KabulEtAsync(KabulIstegi i, CancellationToken ct = default)
    {
        Sonuc<List<YerlestirilenParti>> Hata(string m) => Sonuc<List<YerlestirilenParti>>.Hata(m);
        if (i.Saglam < 0 || i.Hasarli < 0 || i.Saglam + i.Hasarli <= 0) return Hata("Miktar sıfırdan büyük olmalı.");
        var urun = await db.Urunler.FirstOrDefaultAsync(u => u.Id == i.UrunId, ct);
        if (urun is null) return Hata("Ürün bulunamadı.");
        if (i.SevkiyatId is { } sid)
        {
            var s = await db.Sevkiyatlar.AsNoTracking().Include(x => x.Kalemler).FirstOrDefaultAsync(x => x.Id == sid, ct);
            if (s is null || s.Yon != SevkiyatYonu.Gelen || !KabulEdilebilir.Contains(s.Durum)) return Hata("Sevkiyat mal kabule uygun değil.");
            if (s.Kalemler.All(k => k.UrunId != i.UrunId)) return Hata($"'{urun.Ad}' bu sevkiyatın listesinde yok.");
        }
        if (i.CrossDockSiparisId is { } cid)
        {
            var kalan = await db.SiparisKalemleri.Where(k => k.SiparisId == cid && k.UrunId == i.UrunId).SumAsync(k => k.Miktar - k.KarsilananMiktar, ct);
            if (kalan <= 0) return Hata("Seçilen sipariş bu ürünü beklemiyor.");
        }

        var partiler = new List<YerlestirilenParti>();
        var mesaj = new List<string>();
        if (i.Saglam > 0)
        {
            var sonuc = await new MalKabulServisi(db, stok, new AyniUrunYaninaStratejisi(db))
                .KabulEtAsync(urun, i.Saglam, i.KullaniciId, i.LotNo, i.Skt, i.TedarikciId, i.SevkiyatId, i.Aciklama, ct);
            if (!sonuc.Basarili) return Hata(sonuc.Mesaj);
            partiler.AddRange(sonuc.Veri!);
            mesaj.Add(sonuc.Mesaj);
        }
        var yerlesen = partiler.Sum(p => p.Miktar);

        decimal hasarliGiren = 0;
        if (i.Hasarli > 0)
        {
            var goz = await db.Gozler.Where(g => g.AktifMi && !g.Kilitli && g.Raf!.Bolge!.Tip == BolgeTipi.Iade)
                .OrderBy(g => db.StokKayitlari.Any(s => s.GozId == g.Id && s.Miktar > 0)).ThenBy(g => g.Kod).FirstOrDefaultAsync(ct);
            if (goz is null) return Hata("Karantina (iade) bölgesinde göz yok.");
            var sonuc = await stok.UygulaAsync(new GirisHareketi
            {
                UrunId = urun.Id, Miktar = i.Hasarli, HedefGozId = goz.Id, LotNo = i.LotNo, Skt = i.Skt, KullaniciId = i.KullaniciId,
                TedarikciId = i.TedarikciId, SevkiyatId = i.SevkiyatId, Aciklama = "Hasarlı geldi"
            }, ct);
            if (!sonuc.Basarili) return Hata(sonuc.Mesaj);
            hasarliGiren = i.Hasarli;
            partiler.Add(new YerlestirilenParti(goz.Kod, i.Hasarli, sonuc.Veri!.HareketNo));
            mesaj.Add($"{i.Hasarli:#,##0.##} hasarlı, karantinaya ({goz.Kod}).");
        }

        if (i.SevkiyatId is { } sevkiyatId)
        {
            var kalem = await db.SevkiyatKalemleri.Where(k => k.SevkiyatId == sevkiyatId && k.UrunId == i.UrunId)
                .OrderBy(k => k.GelenMiktar).FirstAsync(ct);
            kalem.GelenMiktar += yerlesen + hasarliGiren;
            kalem.HasarliMiktar += hasarliGiren;
            if (i.LotNo.Length > 0) kalem.LotNo = i.LotNo;
            var asnNo = await db.Sevkiyatlar.Where(s => s.Id == sevkiyatId).Select(s => s.AsnNo).FirstAsync(ct);
            if (await new Siparisler.SatinAlmaServisi(db).KabulIsleAsync(asnNo, i.UrunId, yerlesen, ct) is { } satinAlma) mesaj.Add(satinAlma);
            await db.SaveChangesAsync(ct);
        }

        if (i.CrossDockSiparisId is { } siparisId && yerlesen > 0)
            mesaj.Add(await CrossDockAsync(siparisId, i, partiler.Take(partiler.Count - (hasarliGiren > 0 ? 1 : 0)).ToList(), ct));

        new LogServisi(db).Ekle(i.KullaniciId, "Mal kabul", $"{urun.Sku} · sağlam {yerlesen:0.##}, hasarlı {hasarliGiren:0.##}");
        await db.SaveChangesAsync(ct);
        return Sonuc<List<YerlestirilenParti>>.Tamam(partiler, string.Join(" ", mesaj));
    }

    /// <summary>Gelen mal rafta beklemeden, indirildiği gözden doğrudan siparişe çıkılır.</summary>
    private async Task<string> CrossDockAsync(int siparisId, KabulIstegi i, List<YerlestirilenParti> partiler, CancellationToken ct)
    {
        decimal aktarilan = 0;
        foreach (var p in partiler)
        {
            var siparis = await db.Siparisler.OfType<SatisSiparisi>().Include(s => s.Kalemler).FirstAsync(s => s.Id == siparisId, ct);
            var kalemler = siparis.Kalemler.Where(k => k.UrunId == i.UrunId && k.KalanMiktar > 0).ToList();
            var al = Math.Min(p.Miktar, kalemler.Sum(k => k.KalanMiktar));
            if (al <= 0) break;
            var gozId = await db.Gozler.Where(g => g.Kod == p.GozKodu).Select(g => g.Id).FirstAsync(ct);
            var sonuc = await stok.UygulaAsync(new CikisHareketi
            {
                UrunId = i.UrunId, Miktar = al, KaynakGozId = gozId, LotNo = i.LotNo, Skt = i.Skt, SiparisId = siparisId,
                MusteriId = siparis.CariId, KullaniciId = i.KullaniciId, BelgeNo = siparis.SiparisNo, Aciklama = "Cross-dock"
            }, ct);
            if (!sonuc.Basarili) break;
            var dagit = al;
            foreach (var k in kalemler)
            {
                var pay = Math.Min(dagit, k.KalanMiktar);
                k.KarsilananMiktar += pay;
                dagit -= pay;
            }
            siparis.Durum = siparis.TamamenKarsilandiMi ? SiparisDurumu.Tamamlandi : SiparisDurumu.KismenKarsilandi;
            await db.SaveChangesAsync(ct);
            aktarilan += al;
        }
        return $"Cross-dock: {aktarilan:#,##0.##} doğrudan siparişe aktarıldı.";
    }

    /// <summary>Mal kabulü bitirir: sevkiyatı kalan adımlardan geçirip tamamlar ve farkı bildirir.</summary>
    public async Task<Sonuc> KapatAsync(int sevkiyatId, int? kullaniciId, CancellationToken ct = default)
    {
        var s = await db.Sevkiyatlar.Include(x => x.Kalemler).ThenInclude(k => k.Urun).Include(x => x.DurumGecmisi)
            .FirstOrDefaultAsync(x => x.Id == sevkiyatId, ct);
        if (s is null || s.Yon != SevkiyatYonu.Gelen || !KabulEdilebilir.Contains(s.Durum)) return Sonuc.Hata("Sevkiyat kapatılamaz.");
        if (s.Kalemler.All(k => k.GelenMiktar == 0)) return Sonuc.Hata("Henüz hiç mal kabul edilmedi.");
        while (s.Durum != SevkiyatDurumu.Tamamlandi)
            s.DurumDegistir(s.IzinVerilenSonrakiDurumlar()[0], DateTime.UtcNow, kullaniciId);
        var farklar = s.Kalemler.Where(k => k.Fark != 0 || k.HasarliMiktar > 0)
            .Select(k => $"{k.Urun?.Sku}: fark {k.Fark:+#,##0.##;-#,##0.##;0}, hasarlı {k.HasarliMiktar:0.##}").ToList();
        var ozet = farklar.Count == 0 ? "Eksiksiz teslim alındı." : "Farklar → " + string.Join("; ", farklar);
        new LogServisi(db).Ekle(kullaniciId, "Mal kabul kapatma", $"{s.SevkiyatNo} · {ozet}");
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{s.SevkiyatNo} kapatıldı. {ozet}");
    }
}
