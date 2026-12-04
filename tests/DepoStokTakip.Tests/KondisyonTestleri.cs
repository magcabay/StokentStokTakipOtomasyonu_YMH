using DepoStokTakip.Business.Kalite;
using DepoStokTakip.Entities.Urunler;
using Xunit;

namespace DepoStokTakip.Tests;

public class KondisyonTestleri
{
    [Theory]
    [InlineData("%100 Pamuk", 8.5)]
    [InlineData("%65 Polyester %35 Pamuk", 3.24)]
    [InlineData("%100 Viskon", 13)]
    public void Harmandan_agirlikli_standart_nem(string harman, double beklenen) =>
        Assert.Equal((decimal)beklenen, KondisyonHesabi.StandartNem(harman));

    [Fact]
    public void Fazla_nemli_iplik_ticari_agirlikta_duser_bilinmeyen_elyaf_hesaplanmaz()
    {
        var pamuk = new IplikUrunu { Harman = "%100 Pamuk" };
        var s = KondisyonHesabi.Hesapla(pamuk, 1000, 10.5m)!;
        Assert.Equal(981.90m, s.TicariKg);   // 1000 × 108.5 / 110.5
        Assert.True(s.Fark < 0);
        Assert.Null(KondisyonHesabi.Hesapla(new IplikUrunu { Harman = "%100 Bambu" }, 1000, 9));
    }
}
