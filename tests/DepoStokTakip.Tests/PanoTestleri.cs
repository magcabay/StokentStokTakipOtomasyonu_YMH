using DepoStokTakip.Business.Pano;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.Entities.Cariler;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Stok;

namespace DepoStokTakip.Tests;

public class PanoTestleri
{
    [Fact]
    public async Task Tukenme_gunu_son_30_gunluk_cikis_ortalamasindan_hesaplanir()
    {
        using var t = new TestVeri();
        var stok = new StokHareketServisi(t.Db);
        var g = t.NormalGozler[0];
        var simdi = DateTime.UtcNow;

        await stok.UygulaAsync(new GirisHareketi { UrunId = t.Vida.Id, HedefGozId = g.Id, Miktar = 400, Tarih = simdi.AddDays(-31) });
        // 30 günde toplam 300 çıkış → günde 10; kalan 100 → 10 gün
        for (var i = 0; i < 30; i++)
            await stok.UygulaAsync(new CikisHareketi { UrunId = t.Vida.Id, KaynakGozId = g.Id, Miktar = 10, Tarih = simdi.AddDays(-29 + i).AddMinutes(-1) });

        var liste = await new PanoServisi(t.Db).YakindaTukenecekAsync(simdi: simdi);

        var vida = Assert.Single(liste, x => x.UrunId == t.Vida.Id);
        Assert.Equal(10, vida.GunlukTuketim);
        Assert.Equal(10, vida.KalanGun);
    }

    [Fact]
    public async Task Cikisi_olmayan_ama_minimumun_altindaki_urun_listede_gorunur()
    {
        using var t = new TestVeri();
        await new StokHareketServisi(t.Db).UygulaAsync(new GirisHareketi { UrunId = t.Vida.Id, HedefGozId = t.NormalGozler[0].Id, Miktar = 20 });

        var liste = await new PanoServisi(t.Db).YakindaTukenecekAsync();

        var vida = Assert.Single(liste, x => x.UrunId == t.Vida.Id);
        Assert.Null(vida.KalanGun);
    }

    [Fact]
    public async Task Gorevler_birime_gore_suzulur_birimsiz_personel_hepsini_gorur()
    {
        using var t = new TestVeri();
        var musteri = new Musteri { Kod = "M1", Unvan = "Örnek Triko" };
        t.Db.Musteriler.Add(musteri);
        var gelen = new Sevkiyat { SevkiyatNo = "SVK-2", Yon = SevkiyatYonu.Gelen, Cari = musteri };
        foreach (var d in new[] { SevkiyatDurumu.Yuklendi, SevkiyatDurumu.Yolda, SevkiyatDurumu.DepoKapisinda })
            if (gelen.GecebilirMi(d)) gelen.DurumDegistir(d, DateTime.UtcNow, null, "test");
        Assert.Equal(SevkiyatDurumu.DepoKapisinda, gelen.Durum);
        t.Db.Sevkiyatlar.AddRange(
            new Sevkiyat { SevkiyatNo = "SVK-1", Yon = SevkiyatYonu.Giden, Cari = musteri },
            gelen, new Sevkiyat { SevkiyatNo = "SVK-3", Yon = SevkiyatYonu.Gelen, Cari = musteri });   // henüz yola çıkmadı: kabul işi değil
        await t.Db.SaveChangesAsync();
        var servis = new GorevServisi(t.Db);

        var sevkiyat = Assert.Single(await servis.ListeAsync(Birim.Sevkiyat));
        Assert.Contains("SVK-1", sevkiyat.Aciklama);
        Assert.Equal("sevkiyat", sevkiyat.Sayfa);
        Assert.Contains("SVK-2", Assert.Single(await servis.ListeAsync(Birim.MalKabul)).Aciklama);
        Assert.Empty(await servis.ListeAsync(Birim.KaliteSayim));
        Assert.Equal(2, (await servis.ListeAsync(null)).Count);
    }
}
