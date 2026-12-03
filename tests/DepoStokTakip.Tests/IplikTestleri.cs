using DepoStokTakip.Business.Stok;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.Entities.Urunler;
using Xunit;

namespace DepoStokTakip.Tests;

public class IplikTestleri
{
    private static async Task<(TestVeri, IplikUrunu)> IkiLotlu()
    {
        var v = new TestVeri();
        var iplik = new IplikUrunu { Sku = "IP", Barkod = "99", Ad = "Ne 30/1", Kategori = v.Vida.Kategori!, EnCm = 5, BoyCm = 5, YukseklikCm = 5 };
        v.Db.Urunler.Add(iplik);
        await v.Db.SaveChangesAsync();
        var stok = new StokHareketServisi(v.Db);
        await stok.UygulaAsync(new GirisHareketi { UrunId = iplik.Id, Miktar = 40, LotNo = "L1", HedefGozId = v.NormalGozler[0].Id });
        await stok.UygulaAsync(new GirisHareketi { UrunId = iplik.Id, Miktar = 100, LotNo = "L2", HedefGozId = v.NormalGozler[1].Id });
        return (v, iplik);
    }

    [Fact]
    public async Task Tek_lot_yetiyorsa_lotlar_karistirilmaz()
    {
        var (v, iplik) = await IkiLotlu();
        using var _ = v;
        var plan = await new ToplamaPlanlayici(v.Db).PlanlaAsync(iplik.Id, 60);
        Assert.True(plan.Basarili);
        Assert.Equal("L2", Assert.Single(plan.Veri!).LotNo);
        Assert.Equal("", plan.Mesaj);
    }

    [Fact]
    public async Task Tek_lot_yetmiyorsa_karisim_uyarisi_verilir()
    {
        var (v, iplik) = await IkiLotlu();
        using var _ = v;
        var plan = await new ToplamaPlanlayici(v.Db).PlanlaAsync(iplik.Id, 120);
        Assert.True(plan.Basarili);
        Assert.Equal(2, plan.Veri!.Count);
        Assert.Contains("lot", plan.Mesaj);
    }

    [Fact]
    public void Bobin_ve_koli_hesabi()
    {
        var iplik = new IplikUrunu { BobinKg = 2, KolidekiBobin = 12 };
        Assert.Equal(51, iplik.BobinSayisi(101));
        Assert.Equal(2m, iplik.KoliSayisi(48));
    }
}
