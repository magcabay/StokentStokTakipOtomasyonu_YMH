using DepoStokTakip.Business.Stok;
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
    public void Depo_turu_kendi_adini_soyler()
    {
        DepoBinasi d = new LimanAntreposu();
        Assert.Equal("Liman antreposu", d.TurAdi);
    }
}