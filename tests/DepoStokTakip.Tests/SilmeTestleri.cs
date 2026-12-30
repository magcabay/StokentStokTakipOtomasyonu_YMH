using DepoStokTakip.Business.Guvenlik;
using DepoStokTakip.Business.Lojistik;
using DepoStokTakip.Business.Lokasyon;
using DepoStokTakip.Business.Silme;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.Entities.Cariler;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DepoStokTakip.Tests;

/// <summary>Yanlış girilen kayıt silinir, geçmişi olan pasife alınır, kullanımda olan korunur.</summary>
public class SilmeTestleri
{
    private static async Task<Kullanici> KisiAsync(TestVeri v, string kod, KullaniciRolu rol, int? depo, Birim birim = Birim.Depolama)
    {
        var k = new Kullanici { KullaniciAdi = kod, AdSoyad = kod.ToUpper(), Rol = rol, DepoId = depo, Birim = birim };
        (k.SifreOzeti, k.SifreTuzu) = SifreServisi.Ozetle("eski-sifre");
        v.Db.Kullanicilar.Add(k);
        await v.Db.SaveChangesAsync();
        return k;
    }

    [Fact]
    public async Task Hic_kullanilmamis_urun_gercekten_silinir()
    {
        using var v = new TestVeri();
        var silici = new UrunSilici(v.Db);
        Assert.Contains("kalıcı", (await silici.SilmeSorusuAsync(v.Vida.Id)).Mesaj);
        Assert.True((await silici.SilAsync(v.Vida.Id)).Basarili);
        Assert.False(await v.Db.Urunler.AnyAsync(u => u.Id == v.Vida.Id));
    }

    [Fact]
    public async Task Stoklu_urun_silinmez_stok_bitince_pasife_alinir_ve_geri_alinir()
    {
        using var v = new TestVeri();
        var stok = new StokHareketServisi(v.Db);
        var goz = v.NormalGozler[0].Id;
        await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 10, HedefGozId = goz });
        var silici = new UrunSilici(v.Db);

        v.Db.AktifDepoId = 999;   // stok başka depodayken de fark edilmeli
        Assert.False((await silici.SilAsync(v.Vida.Id)).Basarili);
        v.Db.AktifDepoId = null;

        await stok.UygulaAsync(new CikisHareketi { UrunId = v.Vida.Id, Miktar = 10, KaynakGozId = goz });
        Assert.True((await silici.SilAsync(v.Vida.Id)).Basarili);
        Assert.False((await v.Db.Urunler.FirstAsync(u => u.Id == v.Vida.Id)).AktifMi);
        Assert.Equal(2, await v.Db.StokHareketleri.CountAsync());   // geçmiş duruyor

        Assert.Single(await silici.PasiflerAsync());
        Assert.True((await silici.GeriAlAsync(v.Vida.Id)).Basarili);
        Assert.True((await v.Db.Urunler.FirstAsync(u => u.Id == v.Vida.Id)).AktifMi);
    }

    [Fact]
    public async Task Cari_acik_siparisteyken_silinmez_kapaninca_pasife_alinir()
    {
        using var v = new TestVeri();
        var bos = new Tedarikci { Kod = "T1", Unvan = "Yanlış" };
        var m = new Musteri { Kod = "M1", Unvan = "Alıcı" };
        var s = new SatisSiparisi { SiparisNo = "S1", Cari = m, Durum = SiparisDurumu.Onaylandi };
        v.Db.AddRange(bos, m, s);
        await v.Db.SaveChangesAsync();
        var silici = new CariSilici(v.Db);

        Assert.True((await silici.SilAsync(bos.Id)).Basarili);
        Assert.False(await v.Db.Cariler.AnyAsync(c => c.Id == bos.Id));
        Assert.False((await silici.SilAsync(m.Id)).Basarili);
        s.Durum = SiparisDurumu.Iptal;
        await v.Db.SaveChangesAsync();
        Assert.True((await silici.SilAsync(m.Id)).Basarili);
        Assert.False((await v.Db.Cariler.FirstAsync(c => c.Id == m.Id)).AktifMi);
    }

    [Fact]
    public async Task Isten_ayrilan_giris_yapamaz_yanlis_acilan_hesap_silinir()
    {
        using var v = new TestVeri();
        var depo = (await v.Db.DepoBinalari.FirstAsync()).Id;
        var mudur = await KisiAsync(v, "mudur", KullaniciRolu.DepoSorumlusu, depo, Birim.Genel);
        var eski = await KisiAsync(v, "calisan", KullaniciRolu.Operator, depo);
        var yanlis = await KisiAsync(v, "yanlis", KullaniciRolu.Operator, depo);
        var giris = new GirisServisi(v.Db);
        Assert.True((await giris.GirisYapAsync("calisan", "eski-sifre")).Basarili);
        var silici = new PersonelSilici(v.Db, mudur);

        Assert.True((await silici.SilAsync(eski.Id)).Basarili);
        Assert.False((await giris.GirisYapAsync("calisan", "eski-sifre")).Basarili);
        Assert.True(await v.Db.Kullanicilar.AnyAsync(k => k.Id == eski.Id));

        Assert.True((await silici.SilAsync(yanlis.Id)).Basarili);
        Assert.False(await v.Db.Kullanicilar.AnyAsync(k => k.Id == yanlis.Id));

        Assert.True((await silici.GeriAlAsync(eski.Id)).Basarili);
        Assert.True((await giris.GirisYapAsync("calisan", "eski-sifre")).Basarili);
    }

    [Fact]
    public async Task Yetkisiz_kisi_personel_silemez_ve_duzenleyemez()
    {
        using var v = new TestVeri();
        var depo = (await v.Db.DepoBinalari.FirstAsync()).Id;
        var mudur = await KisiAsync(v, "mudur", KullaniciRolu.DepoSorumlusu, depo, Birim.Genel);
        var yonetici = await KisiAsync(v, "merkez", KullaniciRolu.Yonetici, null, Birim.Genel);
        var baska = await KisiAsync(v, "baska", KullaniciRolu.Operator, depo + 100);
        var isci = await KisiAsync(v, "isci", KullaniciRolu.Operator, depo);
        var servis = new DepoYonetimServisi(v.Db);

        foreach (var hedef in new[] { mudur, yonetici, baska })
        {
            Assert.False((await new PersonelSilici(v.Db, mudur).SilAsync(hedef.Id)).Basarili);
            Assert.False((await servis.PersonelGuncelleAsync(mudur, hedef.Id, "yeni", "Yeni", "", KullaniciRolu.Operator, Birim.Sevkiyat)).Basarili);
        }
        Assert.False((await new PersonelSilici(v.Db, isci).SilAsync(mudur.Id)).Basarili);
        Assert.False((await servis.PersonelGuncelleAsync(mudur, isci.Id, "isci", "İşçi", "", KullaniciRolu.DepoSorumlusu, Birim.Genel)).Basarili);
        Assert.Equal(4, await v.Db.Kullanicilar.CountAsync(k => k.AktifMi));
    }

    [Fact]
    public async Task Yeni_depo_listede_gorunur_ve_haritada_dogru_yerdedir()
    {
        using var v = new TestVeri();
        var servis = new DepoYonetimServisi(v.Db);
        var sonuc = await servis.EkleAsync(new YeniDepo("elz", "Elazığ Deposu", 1, "elazığ", "Doğu Anadolu", 1, 1, 1, 1));
        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Contains(await servis.OzetlerAsync(), d => d.Kod == "ELZ" && d.Il == "Elazığ");
        var depo = await v.Db.DepoBinalari.FirstAsync(d => d.Kod == "ELZ");
        Assert.Equal((38.67, 39.22), (depo.Enlem, depo.Boylam));
        Assert.False((await servis.EkleAsync(new YeniDepo("YOK", "Yok", 1, "Olmayanşehir", "Ege", 1, 1, 1, 1))).Basarili);

        // Konumu eksik kalmış eski kayıt düzenlenince tamamlanır
        depo.Enlem = 0;
        Assert.True((await servis.GuncelleAsync(depo.Id, depo.Ad, "Elazığ", "Doğu Anadolu", null)).Basarili);
        Assert.Equal(38.67, depo.Enlem);
    }

    [Fact]
    public void Il_listesinde_81_il_alfabetik_durur()
    {
        var iller = DepoStokTakip.Business.Lojistik.HaritaServisi.Iller;
        Assert.Equal(81, iller.Distinct().Count());
        Assert.Equal(("Adana", "Zonguldak"), (iller[0], iller[^1]));
        Assert.True(iller.ToList().IndexOf("Çanakkale") < iller.ToList().IndexOf("Denizli"));
    }

    [Theory]
    [InlineData("IĞDIR", "Iğdır")]
    [InlineData("istanbul", "İstanbul")]
    [InlineData("Izmir Depo", "İzmir")]
    [InlineData("Yumak Van Deposu", "Van")]
    [InlineData("Yavan Tekstil", null)]
    public void Sehir_adi_turkce_harflere_takilmadan_bulunur(string metin, string? beklenen) =>
        Assert.Equal(beklenen, DepoStokTakip.Business.Lojistik.HaritaServisi.SehirBul(metin));

    [Fact]
    public async Task Personel_duzenlenir_sifre_bossa_eskisi_kalir()
    {
        using var v = new TestVeri();
        var depo = (await v.Db.DepoBinalari.FirstAsync()).Id;
        var mudur = await KisiAsync(v, "mudur", KullaniciRolu.DepoSorumlusu, depo, Birim.Genel);
        var k = await KisiAsync(v, "ahmt", KullaniciRolu.Operator, depo);
        await KisiAsync(v, "sef", KullaniciRolu.BirimSefi, depo, Birim.Sevkiyat);
        var servis = new DepoYonetimServisi(v.Db);

        Assert.False((await servis.PersonelGuncelleAsync(mudur, k.Id, "ahmet", "Ahmet", "", KullaniciRolu.BirimSefi, Birim.Sevkiyat)).Basarili);   // şefi var
        Assert.False((await servis.PersonelGuncelleAsync(mudur, k.Id, "sef", "Ahmet", "", KullaniciRolu.Operator, Birim.Sevkiyat)).Basarili);        // ad kullanılıyor
        var sonuc = await servis.PersonelGuncelleAsync(mudur, k.Id, "ahmet", "Ahmet Yılmaz", "", KullaniciRolu.Operator, Birim.Sevkiyat);
        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.True((await new GirisServisi(v.Db).GirisYapAsync("ahmet", "eski-sifre")).Basarili);
        Assert.Equal(Birim.Sevkiyat, (await v.Db.Kullanicilar.FirstAsync(x => x.Id == k.Id)).Birim);
    }

    [Fact]
    public async Task Arac_ve_randevu_silinir()
    {
        using var v = new TestVeri();
        var yanlis = new Tir { TasiyiciFirma = "X", Plaka = "16 XX 1" };
        var tir = new Tir { TasiyiciFirma = "Y", Plaka = "16 YY 2" };
        var s = new Sevkiyat { SevkiyatNo = "SVK1", Yon = SevkiyatYonu.Gelen, TasimaAraci = tir };
        v.Db.AddRange(yanlis, tir, s);
        await v.Db.SaveChangesAsync();
        var silici = new AracSilici(v.Db);
        Assert.True((await silici.SilAsync(yanlis.Id)).Basarili);
        Assert.False((await silici.SilAsync(tir.Id)).Basarili);

        var randevu = new RampaRandevuServisi(v.Db);
        var bas = DateTime.UtcNow.Date.AddHours(6);
        var r = await randevu.OlusturAsync(v.GelenRampa.Id, s.Id, bas, bas.AddHours(1));
        Assert.True(r.Basarili, r.Mesaj);
        Assert.False((await randevu.OlusturAsync(v.GelenRampa.Id, s.Id, bas, bas.AddHours(1))).Basarili);
        Assert.True((await randevu.IptalAsync(r.Veri!.Id)).Basarili);
        Assert.True((await randevu.OlusturAsync(v.GelenRampa.Id, s.Id, bas, bas.AddHours(1))).Basarili);   // saat boşaldı
    }

    [Fact]
    public async Task Bos_depo_silinir_stoklu_ve_son_depo_silinmez()
    {
        using var v = new TestVeri();
        var ilk = await v.Db.DepoBinalari.FirstAsync();
        var silici = new DepoSilici(v.Db);
        Assert.False((await silici.SilAsync(ilk.Id)).Basarili);   // tek depo
        await new DepoYonetimServisi(v.Db).EkleAsync(new YeniDepo("YNL", "Yanlış depo", 1, "Bursa", "Marmara", 1, 1, 1, 1));
        var yeni = await v.Db.DepoBinalari.FirstAsync(d => d.Kod == "YNL");
        await new StokHareketServisi(v.Db).UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 5, HedefGozId = v.NormalGozler[0].Id });
        Assert.False((await silici.SilAsync(ilk.Id)).Basarili);   // stok var
        Assert.True((await silici.SilAsync(yeni.Id)).Basarili);
        Assert.False(await v.Db.DepoBinalari.AnyAsync(d => d.Kod == "YNL"));
    }

    [Fact]
    public async Task Kullanilmis_koridor_silinmez_bos_koridor_silinir()
    {
        using var v = new TestVeri();
        var stok = new StokHareketServisi(v.Db);
        await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 5, HedefGozId = v.NormalGozler[0].Id });
        var servis = new DepoIslemServisi(v.Db, stok);
        Assert.False((await servis.KoridorSilAsync("A")).Basarili);
        Assert.True((await servis.KoridorSilAsync("S")).Basarili);
        Assert.False(await v.Db.Raflar.AnyAsync(r => r.Koridor == "S"));
    }

    [Fact]
    public async Task Yanlis_giris_bir_kez_geri_alinir_mal_ciktiysa_alinmaz()
    {
        using var v = new TestVeri();
        var stok = new StokHareketServisi(v.Db);
        var goz = v.NormalGozler[0].Id;
        var dogru = (await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 100, HedefGozId = goz })).Veri!;
        var yanlis = (await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 40, HedefGozId = goz })).Veri!;
        var servis = new GirisGeriAlmaServisi(v.Db, stok);

        Assert.Equal(2, (await servis.ListeAsync()).Count);
        var sonuc = await servis.GeriAlAsync(yanlis.Id, null);
        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(100, v.StokMiktari(v.Vida.Id, goz));
        Assert.False((await servis.GeriAlAsync(yanlis.Id, null)).Basarili);
        Assert.Single(await servis.ListeAsync());

        await stok.UygulaAsync(new CikisHareketi { UrunId = v.Vida.Id, Miktar = 1, KaynakGozId = goz });
        Assert.False((await servis.GeriAlAsync(dogru.Id, null)).Basarili);
        Assert.Equal(99, v.StokMiktari(v.Vida.Id, goz));
    }
}
