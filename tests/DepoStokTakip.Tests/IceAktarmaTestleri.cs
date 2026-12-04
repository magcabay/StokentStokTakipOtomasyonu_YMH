using DepoStokTakip.Business.Kartlar;
using DepoStokTakip.Entities.Urunler;
using Xunit;

namespace DepoStokTakip.Tests;

public class IceAktarmaTestleri
{
    [Fact]
    public async Task Csv_satirlari_eklenir_guncellenir_hatalilar_raporlanir()
    {
        using var v = new TestVeri();
        var csv = string.Join(";", IplikIceAktarici.Basliklar) + "\n" +
                  "PA-1;Genel;Ne;30/1;%100 Pamuk;Ring penye;Ham;1,89;12;1500;8000;4,25\n" +
                  "PA-2;Yok grubu;Ne;20/1;%100 Pamuk;Ring karde;Ham;1,9;12;0;0;0\n" +
                  "PA-1;Genel;Ne;30/1;%100 Pamuk;Kompakt;Ham;2;12;1600;8000;4,5\n";
        var sonuc = await new IplikIceAktarici(v.Db).IceAktarAsync(new StringReader(csv));

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal((1, 1, 1), (sonuc.Veri!.Eklenen, sonuc.Veri.Guncellenen, sonuc.Veri.Hatalar.Count));
        var pa1 = v.Db.Urunler.OfType<IplikUrunu>().Single(u => u.Sku == "PA-1");
        Assert.Equal((EgirmeTipi.Kompakt, 1600m, 2m), (pa1.EgirmeTipi, pa1.MinStok, pa1.BobinKg));
    }
}
