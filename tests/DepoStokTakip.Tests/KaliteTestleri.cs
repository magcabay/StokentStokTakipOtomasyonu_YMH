using DepoStokTakip.Business.Asistan;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.Entities.Urunler;
using Xunit;

namespace DepoStokTakip.Tests;

public class KaliteTestleri
{
    [Fact]
    public async Task Karantinaya_alinan_lot_toplanmaz()
    {
        using var v = new TestVeri();
        var bina = v.NormalGozler[0];
        var iade = new Goz { Kod = "I-01-1-1", Barkod = "GI", KapasiteDm3 = 1000,
            Raf = new Raf { Koridor = "I", RafNo = 1, Bolge = new Bolge { Kod = "I", Ad = "İade", Tip = BolgeTipi.Iade, DepoBinasi = new BolgeDeposu { Kod = "T2", Ad = "T2" } } } };
        var iplik = new IplikUrunu { Sku = "IP", Barkod = "99", Ad = "Ne 30/1", Numara = "30/1", Kategori = v.Vida.Kategori!, EnCm = 5, BoyCm = 5, YukseklikCm = 5 };
        v.Db.AddRange(iade, iplik);
        await v.Db.SaveChangesAsync();
        var stok = new StokHareketServisi(v.Db);
        await stok.UygulaAsync(new GirisHareketi { UrunId = iplik.Id, Miktar = 50, LotNo = "P26-01", HedefGozId = bina.Id });

        var sonuc = await new KaliteServisi(v.Db, stok).KarantinayaAlAsync(iplik.Id, "P26-01", null, "ton farkı");

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.False((await new ToplamaPlanlayici(v.Db).PlanlaAsync(iplik.Id, 10)).Basarili);
        Assert.Contains("Karantinada: 50", await new YerelAsistan(v.Db).CevaplaAsync("P26-01 lotu bozuk"));
    }
}
