using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Entities.Cariler;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.Entities.Ortak;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DepoStokTakip.Tests;

/// <summary>İşlem izi: IDenetlenir varlıklarda alan bazında eski → yeni değer kendiliğinden yazılır.</summary>
public class DenetimTestleri
{
    [Fact]
    public async Task Alan_degisikligi_eski_ve_yeni_degerle_yazilir()
    {
        using var v = new TestVeri();
        v.Vida.MinStok = 75;
        v.Vida.Ad = "Vida M6";
        await v.Db.SaveChangesAsync();

        var izler = await v.Db.DegisiklikKayitlari.Where(d => d.KayitId == v.Vida.Id && d.Tur == DegisiklikTuru.Guncelleme).ToListAsync();
        var min = Assert.Single(izler, d => d.Alan == "MinStok");
        Assert.Equal("50", min.EskiDeger);
        Assert.Equal("75", min.YeniDeger);
        Assert.Contains(izler, d => d.Alan == "Ad" && d.EskiDeger == "Vida" && d.YeniDeger == "Vida M6");
        Assert.DoesNotContain(izler, d => d.Alan == "GuncellemeTarihi");

        var gecmis = await new DegisiklikServisi(v.Db).GecmisAsync(v.Vida);
        Assert.Contains(gecmis, g => g.Alan == "Min. stok" && g.Eski == "50" && g.Yeni == "75");
    }

    [Fact]
    public async Task Eklenen_kayit_idsiyle_yazilir_sifre_alanlari_yazilmaz()
    {
        using var v = new TestVeri();
        var m = new Musteri { Kod = "M9", Unvan = "Deneme Örme" };
        v.Db.Cariler.Add(m);
        var k = new Kullanici { KullaniciAdi = "deneme", AdSoyad = "Deneme", SifreOzeti = "x", SifreTuzu = "y" };
        v.Db.Kullanicilar.Add(k);
        await v.Db.SaveChangesAsync();
        var ekleme = await v.Db.DegisiklikKayitlari.SingleAsync(d => d.Varlik == nameof(Musteri));
        Assert.Equal(m.Id, ekleme.KayitId);
        Assert.Equal(DegisiklikTuru.Ekleme, ekleme.Tur);
        Assert.Equal("M9 · Deneme Örme", ekleme.KayitAdi);

        k.SifreOzeti = "yeni";
        k.SifreTuzu = "yeni";
        await v.Db.SaveChangesAsync();
        Assert.False(await v.Db.DegisiklikKayitlari.AnyAsync(d => d.Alan.Contains("Sifre")));
    }

    [Fact]
    public async Task Pasife_alma_ve_kapali_denetim()
    {
        using var v = new TestVeri();
        v.Vida.PasifeAl();
        await v.Db.SaveChangesAsync();
        Assert.True(await v.Db.DegisiklikKayitlari.AnyAsync(d => d.Alan == "AktifMi" && d.EskiDeger == "Evet" && d.YeniDeger == "Hayır"));

        var once = await v.Db.DegisiklikKayitlari.CountAsync();
        v.Db.DenetimAcik = false;
        v.Sut.MinStok = 999;
        await v.Db.SaveChangesAsync();
        Assert.Equal(once, await v.Db.DegisiklikKayitlari.CountAsync());
    }
}
