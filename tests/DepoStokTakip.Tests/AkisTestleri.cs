using DepoStokTakip.Business.Lojistik;
using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Simulasyon;
using DepoStokTakip.Business.Siparisler;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.Entities.Cariler;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Stok;
using Xunit;

namespace DepoStokTakip.Tests;

public class AkisTestleri
{
    [Fact]
    public void Akilli_rotalar_liste_sirasindan_uzun_olmaz()
    {
        var gozler = new List<Durak> { new("a", 2, 0), new("b", 9, 6), new("c", 3, 0), new("d", 8, 6) };
        var plan = new DepoPlani(0, 10, new Durak("Çıkış", 0, 8), gozler);
        var liste = plan.TurUzunlugu(new ListeSirasiRotasi().Sirala(plan, gozler));
        Assert.True(plan.TurUzunlugu(new EnYakinKomsuRotasi().Sirala(plan, gozler)) < liste);
        Assert.True(plan.TurUzunlugu(new SSekliRotasi().Sirala(plan, gozler)) < liste);
    }

    [Fact]
    public void Paket_kontrolu_yanlis_ve_fazla_koliyi_reddeder()
    {
        var kontrol = new PaketKontrolu("SS-1", "m", [new PaketSatiri { Barkod = "111", Kod = "A", Koli = 2 }]);
        Assert.False(kontrol.Okut("999").Basarili);
        Assert.True(kontrol.Okut("111").Basarili);
        Assert.False(kontrol.Tamam);
        Assert.True(kontrol.Okut("a").Basarili);
        Assert.True(kontrol.Tamam);
        Assert.False(kontrol.Okut("111").Basarili);
    }

    [Fact]
    public async Task Saglam_iade_stoga_doner()
    {
        using var v = new TestVeri();
        var stok = new StokHareketServisi(v.Db);
        var sonuc = await new IadeServisi(v.Db, stok).KabulEtAsync(v.Vida.Barkod, "", 5, null, saglam: true, "fazla sevk", null);
        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(5, await stok.ToplamStokAsync(v.Vida.Id));
    }

    [Fact]
    public async Task Ikmal_yedek_gozden_toplama_gozune_indirir()
    {
        using var v = new TestVeri();
        var yedek = v.NormalGozler.Last();
        yedek.Tip = DepoStokTakip.Entities.Lokasyon.GozTipi.Yedek;
        v.Db.SaveChanges();
        var stok = new StokHareketServisi(v.Db);
        var giris = await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 40, HedefGozId = yedek.Id });
        Assert.True(giris.Basarili, giris.Mesaj);

        var servis = new IkmalServisi(v.Db, stok);
        var gorev = Assert.Single(await servis.OnerilerAsync());
        var sonuc = await servis.UygulaAsync(gorev, null);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(40, v.StokMiktari(v.Vida.Id, gorev.HedefGozId));
        Assert.Empty(await servis.OnerilerAsync());
    }

    [Fact]
    public async Task Ayrilan_stok_baska_siparise_gitmez_ve_toplamada_kullanilir()
    {
        using var v = new TestVeri();
        var stok = new StokHareketServisi(v.Db);
        await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 100, HedefGozId = v.NormalGozler[0].Id });
        var musteri = new Musteri { Kod = "M", Unvan = "M" };
        SatisSiparisi Yeni(string no) => new() { SiparisNo = no, Cari = musteri, Durum = SiparisDurumu.Onaylandi,
            Kalemler = { new SiparisKalemi { UrunId = v.Vida.Id, Miktar = 70 } } };
        var s1 = Yeni("S1"); var s2 = Yeni("S2");
        v.Db.Siparisler.AddRange(s1, s2);
        v.Db.SaveChanges();

        var rezervasyon = new RezervasyonServisi(v.Db);
        var servis = new SatisSiparisServisi(v.Db, stok);
        Assert.True((await rezervasyon.AyirAsync(s1.Id)).Basarili);
        Assert.False((await rezervasyon.AyirAsync(s2.Id)).Basarili);   // serbest 30 kg kaldı
        Assert.False((await stok.UygulaAsync(new CikisHareketi { UrunId = v.Vida.Id, Miktar = 50, KaynakGozId = v.NormalGozler[0].Id })).Basarili);

        var sonuc = await servis.ToplamayiOnaylaAsync(s1.Id, null);
        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(30, await stok.ToplamStokAsync(v.Vida.Id));
        Assert.Empty(v.Db.StokRezervasyonlari);
        Assert.Equal(0, v.Db.StokKayitlari.Sum(k => k.RezerveMiktar));
    }

    [Fact]
    public async Task Asn_kabulde_beklenen_gelen_hasarli_islenir_ve_cross_dock_siparise_cikar()
    {
        using var v = new TestVeri();
        var stok = new StokHareketServisi(v.Db);
        var sevkiyat = new Sevkiyat { SevkiyatNo = "G1", Yon = SevkiyatYonu.Gelen, TasimaAraci = new Tir { Plaka = "1" },
            Kalemler = { new SevkiyatKalemi { UrunId = v.Vida.Id, BeklenenMiktar = 100 } } };
        foreach (var d in new[] { SevkiyatDurumu.Yuklendi, SevkiyatDurumu.Yolda, SevkiyatDurumu.DepoKapisinda })
            sevkiyat.DurumDegistir(d, DateTime.UtcNow);
        var karantina = new Bolge { DepoBinasiId = v.Db.DepoBinalari.First().Id, Kod = "K", Ad = "İade", Tip = BolgeTipi.Iade };
        karantina.Raflar.Add(new Raf { Koridor = "K", RafNo = 1, Gozler = { new Goz { Kod = "K-1", Barkod = "K1", KapasiteDm3 = 5000 } } });
        var siparis = new SatisSiparisi { SiparisNo = "S9", Cari = new Musteri { Kod = "M", Unvan = "M" }, Durum = SiparisDurumu.Onaylandi,
            Kalemler = { new SiparisKalemi { UrunId = v.Vida.Id, Miktar = 30 } } };
        v.Db.AddRange(sevkiyat, karantina, siparis);
        v.Db.SaveChanges();

        var servis = new AsnKabulServisi(v.Db, stok);
        var sonuc = await servis.KabulEtAsync(new KabulIstegi(v.Vida.Id, 80, 5, SevkiyatId: sevkiyat.Id, CrossDockSiparisId: siparis.Id));
        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var kalem = v.Db.SevkiyatKalemleri.Single();
        Assert.Equal((85m, 5m, -15m), (kalem.GelenMiktar, kalem.HasarliMiktar, kalem.Fark));
        Assert.Equal(55, await stok.ToplamStokAsync(v.Vida.Id));   // 80 sağlam - 30 cross-dock + 5 karantina
        Assert.Equal(SiparisDurumu.Tamamlandi, v.Db.Siparisler.Single().Durum);

        Assert.True((await servis.KapatAsync(sevkiyat.Id, null)).Basarili);
        Assert.Equal(SevkiyatDurumu.Tamamlandi, v.Db.Sevkiyatlar.Single().Durum);
    }

    [Fact]
    public async Task Siparis_olusur_dalga_toplanir_ve_giden_sevkiyata_yuklenir()
    {
        using var v = new TestVeri();
        var stok = new StokHareketServisi(v.Db);
        await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 100, HedefGozId = v.NormalGozler[0].Id });
        var musteri = new Musteri { Kod = "M", Unvan = "M" };
        var tir = new Tir { Plaka = "16 A 1", TasiyiciFirma = "x" };
        v.Db.AddRange(musteri, tir);
        v.Db.SaveChanges();
        var servis = new SatisSiparisServisi(v.Db, stok);
        for (var i = 0; i < 2; i++)
            Assert.True((await servis.OlusturAsync(musteri.Id, SiparisOnceligi.Normal, null, [(v.Vida.Id, 20m)])).Basarili);
        var idler = v.Db.Siparisler.Select(s => s.Id).ToList();

        var dalga = await servis.DalgaHazirlaAsync(idler);
        Assert.Equal(40, dalga.Veri!.Sum(s => s.Kg));
        await servis.DalgaOnaylaAsync(idler, null);
        Assert.Equal(60, await stok.ToplamStokAsync(v.Vida.Id));

        var sevk = new SevkiyatServisi(v.Db);
        var sonuc = await sevk.SiparistenAsync("SS-0001", tir.Id, "İzmir", 330, DateTime.Now);
        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.False((await sevk.SiparistenAsync("SS-0001", tir.Id, "İzmir", 330, DateTime.Now)).Basarili);
        Assert.Equal(20, v.Db.SevkiyatKalemleri.Single().BeklenenMiktar);
    }

    [Fact]
    public async Task Karantina_tedarikciye_iade_goz_kilidi_koridor_ve_uyari()
    {
        using var v = new TestVeri();
        var stok = new StokHareketServisi(v.Db);
        var islem = new DepoIslemServisi(v.Db, stok);
        await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 20, HedefGozId = v.NormalGozler[0].Id });
        var tedarikci = new Tedarikci { Kod = "T", Unvan = "T" };
        v.Db.Add(tedarikci); v.Db.SaveChanges();

        var satir = (await islem.StoklarAsync(false)).Single();
        Assert.True((await islem.TasiAsync(satir, v.NormalGozler[1].Kod, 5, null)).Basarili);
        var kalan = (await islem.StoklarAsync(false)).First(s => s.Kg == 15);
        Assert.True((await islem.TedarikciyeIadeAsync(kalan, tedarikci.Id, "lekeli", null)).Basarili);
        Assert.Equal(5, await stok.ToplamStokAsync(v.Vida.Id));

        Assert.True((await islem.KilitDegistirAsync(v.NormalGozler[0].Id)).Basarili);
        Assert.False((await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 1, HedefGozId = v.NormalGozler[0].Id })).Basarili);
        var bolge = v.Db.Bolgeler.First();
        Assert.True((await islem.KoridorEkleAsync(bolge.Id, "z", 2, 2, 2)).Basarili);
        Assert.False((await islem.KoridorEkleAsync(bolge.Id, "Z", 2, 2, 2)).Basarili);

        Assert.Contains(await new UyariServisi(v.Db).ListeAsync(), u => u.Tur == "Kritik stok");
        Assert.NotEmpty(await new LogServisi(v.Db).ListeAsync());
    }

    [Theory]
    [InlineData("Yumak İplik Bursa Deposu", true)]
    [InlineData("Bilinmeyen Liman", false)]
    public void Haritada_sehir_metinden_bulunur(string metin, bool var_) => Assert.Equal(var_, HaritaServisi.Konum(metin) is not null);
}
