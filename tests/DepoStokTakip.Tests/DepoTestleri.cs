using DepoStokTakip.Business.Stok;
using DepoStokTakip.Business.Tahmin;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Sayim;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Tests;

public class DepoTestleri
{
    [Fact]
    public void Transfer_durumlari_sirayla_ilerler()
    {
        var t = new DepoTransferi { No = "DT-1" };
        Assert.Throws<InvalidOperationException>(t.TeslimAl);
        t.SevkEt();
        Assert.Throws<InvalidOperationException>(t.Reddet);
        t.TeslimAl();
        Assert.Equal(TransferDurumu.Tamamlandi, t.Durum);
    }

    [Fact]
    public void Buyuk_fark_ikinci_sayim_ister()
    {
        var s = new SayimSatiri { SistemMiktari = 400, SayilanMiktar = 398 };
        Assert.False(s.BuyukFark);
        s.SayilanMiktar = 350;
        Assert.True(s.BuyukFark);
    }

    [Fact]
    public void Gec_gelen_sevkiyat_stoksuz_gun_uyarisi_verir()
    {
        var bugun = new DateOnly(2026, 12, 3);
        var uyari = TahminServisi.StoksuzUyarisi("İplik", 5, bugun, [new YoldakiSevk(bugun.AddDays(8), 100, "SVK-1", true)]);
        Assert.Contains("3 gün stoksuz", uyari);
        Assert.Equal("Uçak (acil)", TahminServisi.TasimaOner(2, 7));
        Assert.Equal("Gemi (ekonomik)", TahminServisi.TasimaOner(40, 7));
    }

    [Fact]
    public void Depo_turu_kendi_adini_soyler()
    {
        DepoBinasi d = new LimanAntreposu();
        Assert.Equal("Liman antreposu", d.TurAdi);
    }
}