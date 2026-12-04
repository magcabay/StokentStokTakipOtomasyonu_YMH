using DepoStokTakip.Business.Asistan;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.Entities.Stok;
using Xunit;

namespace DepoStokTakip.Tests;

public class AsistanTestleri
{
    private static async Task<TestVeri> HareketliVeriAsync()
    {
        var v = new TestVeri();
        var stok = new StokHareketServisi(v.Db);
        await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 100, HedefGozId = v.NormalGozler[0].Id, LotNo = "L1" });
        await stok.UygulaAsync(new CikisHareketi { UrunId = v.Vida.Id, Miktar = 30, KaynakGozId = v.NormalGozler[0].Id, LotNo = "L1" });
        return v;
    }

    [Fact]
    public async Task Yerel_asistan_en_cok_cikanlari_hareketten_hesaplar()
    {
        using var v = await HareketliVeriAsync();
        var cevap = await new YerelAsistan(v.Db).CevaplaAsync("Geçen ay en çok çıkan 5 ürün?");
        Assert.Contains("Vida: 30 kg", cevap);
    }

    [Fact]
    public async Task Yerel_asistan_koridor_dolulugunu_verir()
    {
        using var v = await HareketliVeriAsync();
        var cevap = await new YerelAsistan(v.Db).CevaplaAsync("Koridorların doluluğu ne?");
        Assert.Contains("koridoru: %", cevap);
    }

    [Fact]
    public async Task Gemini_icin_arac_adi_ile_calistirilir_ve_bilinmeyen_arac_reddedilir()
    {
        using var v = await HareketliVeriAsync();
        var yerel = new YerelAsistan(v.Db);
        Assert.Contains("Vida", await yerel.AracCalistirAsync("en_cok_cikanlar", null, "?"));
        Assert.Contains("araç yok", await yerel.AracCalistirAsync("sql_calistir", "DROP TABLE", "?"));
        Assert.All(YerelAsistan.Araclar, a => Assert.Matches("^[a-z0-9_]+$", a.Kod));
        Assert.Equal(YerelAsistan.Araclar.Count, YerelAsistan.Araclar.Select(a => a.Kod).Distinct().Count());
    }
}
