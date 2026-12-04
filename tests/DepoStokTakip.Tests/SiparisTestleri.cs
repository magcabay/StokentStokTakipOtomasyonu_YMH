using DepoStokTakip.Business.Siparisler;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.Entities.Cariler;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Stok;
using Xunit;

namespace DepoStokTakip.Tests;

public class SiparisTestleri
{
    [Fact]
    public async Task Simulasyon_stoktan_buyuk_olmayan_rastgele_siparisler_uretir()
    {
        using var v = new TestVeri();
        await new StokHareketServisi(v.Db).UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 500, HedefGozId = v.NormalGozler[0].Id });
        v.Db.Musteriler.Add(new Musteri { Kod = "M1", Unvan = "Müşteri" });
        await v.Db.SaveChangesAsync();

        var sonuc = await new Business.Simulasyon.SimulasyonServisi(v.Db).RastgeleSiparislerAsync(3, tohum: 7);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var siparisler = v.Db.Siparisler.OfType<SatisSiparisi>().ToList();
        Assert.Equal(3, siparisler.Count);
        Assert.All(v.Db.Set<SiparisKalemi>(), k => Assert.InRange(k.Miktar, 5m, 50m));
    }

    [Fact]
    public async Task Toplama_onayi_stoku_duser_ve_siparisi_tamamlar()
    {
        using var v = new TestVeri();
        var stok = new StokHareketServisi(v.Db);
        await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 30, HedefGozId = v.NormalGozler[0].Id });
        var siparis = new SatisSiparisi
        {
            SiparisNo = "S-1", Durum = SiparisDurumu.Onaylandi, Cari = new Musteri { Kod = "M1", Unvan = "Müşteri" },
            Kalemler = { new SiparisKalemi { UrunId = v.Vida.Id, Miktar = 10 }, new SiparisKalemi { UrunId = v.Vida.Id, Miktar = 5 } }
        };
        v.Db.Siparisler.Add(siparis);
        await v.Db.SaveChangesAsync();

        var sonuc = await new SatisSiparisServisi(v.Db, stok).ToplamayiOnaylaAsync(siparis.Id, null);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(15, await stok.ToplamStokAsync(v.Vida.Id));
        Assert.Equal(SiparisDurumu.Tamamlandi, v.Db.Siparisler.Single(s => s.Id == siparis.Id).Durum);
    }

    [Theory]
    [InlineData(0, "A")]
    [InlineData(0.85, "B")]
    [InlineData(0.99, "C")]
    public void Abc_sinifi_birikimli_paya_gore(double pay, string beklenen) =>
        Assert.Equal(beklenen, DepoStokTakip.Business.Raporlar.AbcRaporu.Sinif((decimal)pay));

    [Theory]
    [InlineData(0, 50, StokDurumu.Tukendi)]
    [InlineData(40, 50, StokDurumu.Kritik)]
    [InlineData(60, 50, StokDurumu.Azaliyor)]
    [InlineData(100, 50, StokDurumu.Normal)]
    public void Stok_durumu_minimuma_gore_belirlenir(int miktar, int min, StokDurumu beklenen) =>
        Assert.Equal(beklenen, StokSorguServisi.DurumBelirle(miktar, min));
}
