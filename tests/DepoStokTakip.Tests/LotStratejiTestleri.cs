using DepoStokTakip.Business.Stok;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.Entities.Urunler;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DepoStokTakip.Tests;

/// <summary>Lot seçim stratejileri (Strategy) ve boya partisi devamlılığı.</summary>
public class LotStratejiTestleri
{
    /// <summary>Eski ve bol stok üst katta, yeni ve az stok alt katta, en erken SKT ise üçüncü gözde.</summary>
    private static async Task<TestVeri> UcGozlu()
    {
        var v = new TestVeri();
        var stok = new StokHareketServisi(v.Db);
        var ust = v.NormalGozler.First(g => g.Kat == 2);
        var alt = v.NormalGozler.First(g => g.Kat == 1);
        var diger = v.NormalGozler.Last(g => g.Kat == 1);
        await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 100, LotNo = "ESKI", HedefGozId = ust.Id });
        await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 10, LotNo = "AZ", HedefGozId = alt.Id });
        await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 50, LotNo = "SKT", Skt = new DateOnly(2027, 1, 1), HedefGozId = diger.Id });
        var gun = 30;
        foreach (var k in await v.Db.StokKayitlari.OrderBy(s => s.Id).ToListAsync())
            k.OlusturmaTarihi = DateTime.UtcNow.AddDays(-gun--);   // ESKI en eski, SKT en yeni
        await v.Db.SaveChangesAsync();
        return v;
    }

    private static async Task<string> IlkLot(TestVeri v, LotSecimStratejisi s, decimal kg = 5)
    {
        var plan = await new ToplamaPlanlayici(v.Db, s).PlanlaAsync(v.Vida.Id, kg);
        Assert.True(plan.Basarili, plan.Mesaj);
        return plan.Veri![0].LotNo;
    }

    [Fact]
    public async Task Her_strateji_kendi_ilkesine_gore_lot_secer()
    {
        using var v = await UcGozlu();
        Assert.Equal("ESKI", await IlkLot(v, new FifoStratejisi()));
        Assert.Equal("SKT", await IlkLot(v, new FefoStratejisi()));
        Assert.Equal("AZ", await IlkLot(v, new AzKalaniBitirStratejisi()));
        Assert.NotEqual("ESKI", await IlkLot(v, new EnYakinGozStratejisi()));   // üst kat sona kalır
    }

    [Fact]
    public async Task Strateji_miktari_birden_cok_gozden_tamamlar()
    {
        using var v = await UcGozlu();
        var plan = await new ToplamaPlanlayici(v.Db, new AzKalaniBitirStratejisi()).PlanlaAsync(v.Vida.Id, 40);
        Assert.Equal(["AZ", "SKT"], plan.Veri!.Select(a => a.LotNo));
        Assert.Equal(40, plan.Veri!.Sum(a => a.Miktar));
    }

    [Fact]
    public void Stratejiler_adlariyla_bulunur()
    {
        Assert.Equal(4, LotSecimStratejisi.Tumu.Count);
        Assert.IsType<FifoStratejisi>(LotSecimStratejisi.Bul("FIFO"));
        Assert.IsType<FefoStratejisi>(LotSecimStratejisi.Bul("olmayan"));
    }

    private static async Task<(TestVeri, IplikUrunu)> IkiLotluIplik()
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
    public async Task Musterinin_onceki_boya_partisi_yetiyorsa_ondan_toplanir()
    {
        var (v, iplik) = await IkiLotluIplik();
        using var _ = v;
        v.Db.StokHareketleri.Add(new CikisHareketi { UrunId = iplik.Id, Miktar = 5, LotNo = "L1", KaynakGozId = v.NormalGozler[0].Id, MusteriId = 7, HareketNo = "X1" });
        await v.Db.SaveChangesAsync();

        var onceki = await ToplamaPlanlayici.OncekiLotAsync(v.Db, 7, iplik.Id);
        Assert.Equal("L1", onceki);
        Assert.Null(await ToplamaPlanlayici.OncekiLotAsync(v.Db, 8, iplik.Id));

        var plan = await new ToplamaPlanlayici(v.Db, new FifoStratejisi()).PlanlaAsync(iplik.Id, 30, tercihLot: onceki);
        Assert.Equal("L1", Assert.Single(plan.Veri!).LotNo);   // L2 tek başına da yeterdi ama müşteri L1 almıştı
        Assert.Contains("Boya partisi devam", plan.Mesaj);
    }

    [Fact]
    public async Task Onceki_boya_partisi_yetmiyorsa_once_o_bitirilir_ve_uyarilir()
    {
        var (v, iplik) = await IkiLotluIplik();
        using var _ = v;
        var plan = await new ToplamaPlanlayici(v.Db, new FifoStratejisi()).PlanlaAsync(iplik.Id, 60, tercihLot: "L1");
        Assert.Equal(["L1", "L2"], plan.Veri!.Select(a => a.LotNo));
        Assert.Contains("yetmiyor", plan.Mesaj);
    }

    [Fact]
    public async Task Lot_karisacaksa_en_az_lot_kullanilir()
    {
        var v = new TestVeri();
        using var _ = v;
        var iplik = new IplikUrunu { Sku = "IP", Barkod = "98", Ad = "Ne 20/1", Kategori = v.Vida.Kategori!, EnCm = 5, BoyCm = 5, YukseklikCm = 5 };
        v.Db.Urunler.Add(iplik);
        await v.Db.SaveChangesAsync();
        var stok = new StokHareketServisi(v.Db);
        foreach (var (lot, kg, i) in new[] { ("K1", 10m, 0), ("K2", 15m, 1), ("B1", 80m, 2) })
            await stok.UygulaAsync(new GirisHareketi { UrunId = iplik.Id, Miktar = kg, LotNo = lot, HedefGozId = v.NormalGozler[i].Id });
        // 90 kg için FIFO sırası K1+K2+B1 (3 lot) olurdu; kural büyük lottan başlar: B1+K2 (2 lot)
        var plan = await new ToplamaPlanlayici(v.Db, new FifoStratejisi()).PlanlaAsync(iplik.Id, 90);
        Assert.Equal(2, plan.Veri!.Select(a => a.LotNo).Distinct().Count());
        Assert.Equal("B1", plan.Veri![0].LotNo);
    }
}
