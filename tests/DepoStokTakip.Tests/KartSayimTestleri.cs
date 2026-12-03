using DepoStokTakip.Business.Kartlar;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DepoStokTakip.Tests;

public class KartSayimTestleri
{
    [Fact]
    public void Ean13_kontrol_hanesi() => Assert.Equal("4006381333931", KartServisi.Ean13("400638133393"));

    [Fact]
    public async Task Sayim_farki_stogu_duzeltir()
    {
        using var v = new TestVeri();
        var stok = new StokHareketServisi(v.Db);
        var goz = v.NormalGozler[0];
        var giris = await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 100, HedefGozId = goz.Id });
        Assert.True(giris.Basarili, giris.Mesaj);
        var servis = new SayimServisi(v.Db, stok);
        var koridor = await v.Db.Gozler.Where(g => g.Id == goz.Id).Select(g => g.Raf!.Koridor).FirstAsync();

        Assert.True((await servis.BaslatAsync(koridor)).Basarili);
        var oturum = (await servis.AcikOturumAsync())!;
        await servis.SayAsync(oturum.Satirlar[0].Id, 90, null);
        await servis.SayAsync(oturum.Satirlar[0].Id, 90, null);   // büyük fark: ikinci sayım
        var sonuc = await servis.TamamlaAsync(oturum.Id, null);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(90, await stok.ToplamStokAsync(v.Vida.Id));
        Assert.Null(await servis.AcikOturumAsync());
    }
}
