using DepoStokTakip.Business.Tahmin;
using DepoStokTakip.Business.Terminal;
using Xunit;

namespace DepoStokTakip.Tests;

public class TerminalTestleri
{
    [Fact]
    public async Task Mal_kabul_akisi_uc_adimda_stoga_alir()
    {
        using var v = new TestVeri();
        var akis = new KabulAkisi(null);
        Assert.False((await akis.OkutAsync(v.Db, "yok")).Basarili);
        Assert.True((await akis.OkutAsync(v.Db, v.Vida.Barkod)).Basarili);
        Assert.True((await akis.OkutAsync(v.Db, "25")).Basarili);
        var son = await akis.OkutAsync(v.Db, "L-1");
        Assert.True(son.Basarili, son.Mesaj);
        Assert.Contains("Yerleştir", akis.Talimat);
    }

    [Fact]
    public void Holt_winters_haftalik_deseni_yakalar()
    {
        // Hafta içi 100, hafta sonu 0: günlük ortalama 71 civarı olmalı
        var seri = Enumerable.Range(0, 364).Select(i => i % 7 < 5 ? 100m : 0m).ToArray();
        Assert.InRange(new HoltWintersModeli().GunlukTuketim(seri), 60m, 85m);
    }
}
