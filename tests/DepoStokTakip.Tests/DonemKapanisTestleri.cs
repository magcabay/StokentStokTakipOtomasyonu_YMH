using DepoStokTakip.Business.Stok;
using DepoStokTakip.Entities.Stok;
using Xunit;

namespace DepoStokTakip.Tests;

public class DonemKapanisTestleri
{
    private static readonly DateTime Bugun = new(2026, 12, 4, 12, 0, 0, DateTimeKind.Local);

    [Fact]
    public async Task Kapanis_envanteri_arsivler_ve_geriye_donuk_hareketi_engeller()
    {
        using var v = new TestVeri();
        var stok = new StokHareketServisi(v.Db);
        var ekim = new DateTime(2026, 10, 15, 10, 0, 0, DateTimeKind.Local);
        Assert.True((await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 100, HedefGozId = v.NormalGozler[0].Id, Tarih = ekim })).Basarili);

        var servis = new DonemKapanisServisi(v.Db);
        DonemKapanisi? haber = null;
        servis.Kapandi += (_, k) => haber = k;
        var sonuc = await servis.KapatAsync(2026, 10, null, Bugun);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Same(sonuc.Veri, haber);
        Assert.Equal(100, Assert.Single(v.Db.DonemKapanisSatirlari, s => s.UrunId == v.Vida.Id).Kapanis);

        var geriye = await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 5, HedefGozId = v.NormalGozler[0].Id, Tarih = ekim.AddDays(5) });
        Assert.False(geriye.Basarili);
        Assert.Contains("kapatılmış dönem", geriye.Mesaj);
        Assert.True((await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 5, HedefGozId = v.NormalGozler[0].Id })).Basarili);
    }

    [Fact]
    public async Task Bitmemis_ay_ve_ikinci_kez_kapatma_reddedilir_siradaki_donem_ilerler()
    {
        using var v = new TestVeri();
        var servis = new DonemKapanisServisi(v.Db);
        Assert.Equal((2026, 11), await servis.SiradakiDonemAsync(Bugun));
        Assert.False((await servis.KapatAsync(2026, 12, null, Bugun)).Basarili);
        Assert.True((await servis.KapatAsync(2026, 10, null, Bugun)).Basarili);
        Assert.False((await servis.KapatAsync(2026, 10, null, Bugun)).Basarili);
        Assert.Equal((2026, 11), await servis.SiradakiDonemAsync(Bugun));
        Assert.True((await servis.KapatAsync(2026, 11, null, Bugun)).Basarili);
    }
}
