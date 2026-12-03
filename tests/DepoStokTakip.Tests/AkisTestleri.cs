using DepoStokTakip.Business.Lojistik;
using DepoStokTakip.Business.Simulasyon;
using DepoStokTakip.Business.Siparisler;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.Entities.Cariler;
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

    [Theory]
    [InlineData("Yumak İplik Bursa Deposu", true)]
    [InlineData("Bilinmeyen Liman", false)]
    public void Haritada_sehir_metinden_bulunur(string metin, bool var_) => Assert.Equal(var_, HaritaServisi.Konum(metin) is not null);
}
