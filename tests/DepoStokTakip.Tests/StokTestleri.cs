using DepoStokTakip.Business.Stok;
using DepoStokTakip.Entities.Stok;

namespace DepoStokTakip.Tests;

public class StokTestleri
{
    [Fact]
    public void StokKaydi_mevcuttan_fazla_dusulemez()
    {
        var k = new StokKaydi();
        k.Ekle(10);
        Assert.Throws<YetersizStokException>(() => k.Dus(11));
        Assert.Equal(10, k.Miktar);
    }

    [Fact]
    public void StokKaydi_rezerve_edilen_kullanilabilirden_duser()
    {
        var k = new StokKaydi();
        k.Ekle(10);
        k.RezerveEt(4);
        Assert.Equal(6, k.KullanilabilirMiktar);
        Assert.Throws<YetersizStokException>(() => k.RezerveEt(7));
    }

    [Fact]
    public async Task Giris_cikis_ve_transfer_stogu_dogru_degistirir()
    {
        using var t = new TestVeri();
        var servis = new StokHareketServisi(t.Db);
        var g1 = t.NormalGozler[0]; var g2 = t.NormalGozler[1];

        Assert.True((await servis.UygulaAsync(new GirisHareketi { UrunId = t.Vida.Id, HedefGozId = g1.Id, Miktar = 100 })).Basarili);
        Assert.True((await servis.UygulaAsync(new CikisHareketi { UrunId = t.Vida.Id, KaynakGozId = g1.Id, Miktar = 30 })).Basarili);
        Assert.True((await servis.UygulaAsync(new TransferHareketi { UrunId = t.Vida.Id, KaynakGozId = g1.Id, HedefGozId = g2.Id, Miktar = 20 })).Basarili);

        Assert.Equal(50, t.StokMiktari(t.Vida.Id, g1.Id));
        Assert.Equal(20, t.StokMiktari(t.Vida.Id, g2.Id));
        Assert.Equal(3, t.Db.StokHareketleri.Count());
    }

    [Fact]
    public async Task Yetersiz_stokta_cikis_reddedilir_ve_stok_degismez()
    {
        using var t = new TestVeri();
        var servis = new StokHareketServisi(t.Db);
        var g = t.NormalGozler[0];
        await servis.UygulaAsync(new GirisHareketi { UrunId = t.Vida.Id, HedefGozId = g.Id, Miktar = 10 });

        var sonuc = await servis.UygulaAsync(new CikisHareketi { UrunId = t.Vida.Id, KaynakGozId = g.Id, Miktar = 15 });

        Assert.False(sonuc.Basarili);
        Assert.Equal(10, t.StokMiktari(t.Vida.Id, g.Id));
        Assert.Single(t.Db.StokHareketleri);
    }

    [Fact]
    public async Task Sayim_duzeltmesi_farki_isler()
    {
        using var t = new TestVeri();
        var servis = new StokHareketServisi(t.Db);
        var g = t.NormalGozler[0];
        await servis.UygulaAsync(new GirisHareketi { UrunId = t.Vida.Id, HedefGozId = g.Id, Miktar = 40 });

        await servis.UygulaAsync(new SayimDuzeltmeHareketi { UrunId = t.Vida.Id, GozId = g.Id, SistemMiktari = 40, SayilanMiktar = 37, Miktar = 3 });

        Assert.Equal(37, t.StokMiktari(t.Vida.Id, g.Id));
    }

    [Fact]
    public async Task Soguk_zincir_urunu_normal_goze_konamaz()
    {
        using var t = new TestVeri();
        var servis = new StokHareketServisi(t.Db);

        var sonuc = await servis.UygulaAsync(new GirisHareketi
        {
            UrunId = t.Sut.Id, HedefGozId = t.NormalGozler[0].Id, Miktar = 10, LotNo = "L1", Skt = new DateOnly(2027, 1, 1)
        });

        Assert.False(sonuc.Basarili);
        Assert.Contains("soğuk", sonuc.Mesaj);
    }

    [Fact]
    public async Task Lot_takipli_urunde_lot_zorunlu()
    {
        using var t = new TestVeri();
        var sonuc = await new StokHareketServisi(t.Db).UygulaAsync(new GirisHareketi
        {
            UrunId = t.Sut.Id, HedefGozId = t.SogukGozler[0].Id, Miktar = 10, Skt = new DateOnly(2027, 1, 1)
        });
        Assert.False(sonuc.Basarili);
    }

    [Fact]
    public async Task Stok_minimumun_altina_inince_olay_tetiklenir()
    {
        using var t = new TestVeri();
        var servis = new StokHareketServisi(t.Db);
        KritikStokEventArgs? yakalanan = null;
        servis.KritikStokaDustu += (_, e) => yakalanan = e;
        var g = t.NormalGozler[0];

        await servis.UygulaAsync(new GirisHareketi { UrunId = t.Vida.Id, HedefGozId = g.Id, Miktar = 60 });
        Assert.Null(yakalanan);

        await servis.UygulaAsync(new CikisHareketi { UrunId = t.Vida.Id, KaynakGozId = g.Id, Miktar = 20 });
        Assert.NotNull(yakalanan);
        Assert.Equal(40, yakalanan!.ToplamStok);
    }

    [Fact]
    public async Task Toplama_FEFO_ile_son_kullanmasi_yakin_olani_once_alir()
    {
        using var t = new TestVeri();
        var servis = new StokHareketServisi(t.Db);
        var (g1, g2) = (t.SogukGozler[0], t.SogukGozler[1]);
        await servis.UygulaAsync(new GirisHareketi { UrunId = t.Sut.Id, HedefGozId = g1.Id, Miktar = 10, LotNo = "GEC", Skt = new DateOnly(2027, 3, 1) });
        await servis.UygulaAsync(new GirisHareketi { UrunId = t.Sut.Id, HedefGozId = g2.Id, Miktar = 10, LotNo = "ERKEN", Skt = new DateOnly(2027, 1, 1) });

        var plan = await new ToplamaPlanlayici(t.Db).PlanlaAsync(t.Sut.Id, 15);

        Assert.True(plan.Basarili);
        Assert.Equal("ERKEN", plan.Veri![0].LotNo);
        Assert.Equal(10, plan.Veri[0].Miktar);
        Assert.Equal("GEC", plan.Veri[1].LotNo);
        Assert.Equal(5, plan.Veri[1].Miktar);
    }

    [Fact]
    public async Task Toplama_yetersiz_stokta_hata_verir()
    {
        using var t = new TestVeri();
        var plan = await new ToplamaPlanlayici(t.Db).PlanlaAsync(t.Vida.Id, 5);
        Assert.False(plan.Basarili);
    }

    [Fact]
    public async Task Mal_kabul_sigmayan_miktari_birden_fazla_goze_boler()
    {
        using var t = new TestVeri();
        var stok = new StokHareketServisi(t.Db);
        var servis = new MalKabulServisi(t.Db, stok, new AyniUrunYaninaStratejisi(t.Db));
        // Büyük koli 250 dm³; bir göz ~1560 dm³ → göz başına 6 koli sığar
        var sonuc = await servis.KabulEtAsync(t.Koli, 15, kullaniciId: null);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.True(sonuc.Veri!.Count >= 3);
        Assert.Equal(15, sonuc.Veri.Sum(p => p.Miktar));
        Assert.Equal(15, t.Db.StokKayitlari.Where(s => s.UrunId == t.Koli.Id).Sum(s => s.Miktar));
    }

    [Fact]
    public async Task Yerlestirme_soguk_urunu_soguk_bolgeye_onerir()
    {
        using var t = new TestVeri();
        var goz = await new IlkBosGozStratejisi(t.Db).OnerAsync(t.Sut, 10);
        Assert.NotNull(goz);
        Assert.Contains(goz!.Id, t.SogukGozler.Select(g => g.Id));
    }
}
