using DepoStokTakip.Business.Guvenlik;
using DepoStokTakip.Business.Lojistik;
using DepoStokTakip.Entities.Lojistik;

namespace DepoStokTakip.Tests;

public class LojistikTestleri
{
    [Fact]
    public void Tasima_araclari_sureyi_kendi_kurallariyla_hesaplar()
    {
        TasimaAraci[] araclar = [new Tir(), new Gemi(), new Ucak()];

        // Çok biçimlilik: aynı çağrı, farklı sonuç
        var sureler = araclar.Select(a => a.TahminiSure(1400)).ToArray();

        Assert.Equal(TimeSpan.FromHours(20 + 2 * 11), sureler[0]);          // 1400/70 = 20 sa sürüş (9+9+2) → 2 mola
        Assert.Equal(TimeSpan.FromHours(1400.0 / 30 + 84), sureler[1]);     // + liman ve gümrük
        Assert.Equal(TimeSpan.FromHours(1.75 + 22), sureler[2]);            // + havalimanı ve gümrük
    }

    [Fact]
    public void Kisa_tir_yolculugunda_mola_eklenmez()
    {
        Assert.Equal(TimeSpan.FromHours(2), new Tir().TahminiSure(140));
    }

    [Fact]
    public void Gelen_sevkiyat_izinli_durumlardan_gecer()
    {
        var s = new Sevkiyat { Yon = SevkiyatYonu.Gelen };
        var t = new DateTime(2026, 12, 3, 8, 0, 0, DateTimeKind.Utc);
        s.DurumDegistir(SevkiyatDurumu.Yuklendi, t);
        s.DurumDegistir(SevkiyatDurumu.Yolda, t);
        s.DurumDegistir(SevkiyatDurumu.LimandaGumrukte, t);
        s.DurumDegistir(SevkiyatDurumu.DepoKapisinda, t.AddHours(5));

        Assert.Equal(SevkiyatDurumu.DepoKapisinda, s.Durum);
        Assert.Equal(t.AddHours(5), s.GercekVaris);
        Assert.Equal(4, s.DurumGecmisi.Count);
    }

    [Fact]
    public void Sevkiyat_izinsiz_duruma_atlayamaz()
    {
        var s = new Sevkiyat { Yon = SevkiyatYonu.Gelen };
        Assert.Throws<InvalidOperationException>(() => s.DurumDegistir(SevkiyatDurumu.Bosaltildi, DateTime.UtcNow));
    }

    [Fact]
    public void Gecikme_tahmini_varisi_oteler()
    {
        var plan = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);
        var s = new Sevkiyat { PlanlananVaris = plan, TahminiVaris = plan };
        s.GecikmeBildir(TimeSpan.FromDays(3), "Liman yoğunluğu");

        Assert.Equal(plan.AddDays(3), s.TahminiVaris);
        Assert.True(s.GecikmeliMi);
    }

    private static async Task<Sevkiyat> SevkiyatEkle(TestVeri t, SevkiyatYonu yon, TasimaAraci arac)
    {
        var s = new Sevkiyat { SevkiyatNo = Guid.NewGuid().ToString()[..8], Yon = yon, TasimaAraci = arac };
        t.Db.Sevkiyatlar.Add(s);
        await t.Db.SaveChangesAsync();
        return s;
    }

    [Fact]
    public async Task Ayni_rampaya_cakisan_randevu_verilmez()
    {
        using var t = new TestVeri();
        var servis = new RampaRandevuServisi(t.Db);
        var s1 = await SevkiyatEkle(t, SevkiyatYonu.Gelen, new Tir { Plaka = "1" });
        var s2 = await SevkiyatEkle(t, SevkiyatYonu.Gelen, new Tir { Plaka = "2" });
        var bas = new DateTime(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc);

        Assert.True((await servis.OlusturAsync(t.GelenRampa.Id, s1.Id, bas, bas.AddHours(2))).Basarili);
        Assert.False((await servis.OlusturAsync(t.GelenRampa.Id, s2.Id, bas.AddHours(1), bas.AddHours(3))).Basarili);
        Assert.True((await servis.OlusturAsync(t.GelenRampa.Id, s2.Id, bas.AddHours(2), bas.AddHours(3))).Basarili);
    }

    [Fact]
    public async Task Frigo_tir_sadece_soguk_rampaya_yanasir()
    {
        using var t = new TestVeri();
        var servis = new RampaRandevuServisi(t.Db);
        var s = await SevkiyatEkle(t, SevkiyatYonu.Gelen, new Tir { Plaka = "F", DorseTipi = DorseTipi.Frigo });
        var bas = DateTime.UtcNow;

        Assert.False((await servis.OlusturAsync(t.GelenRampa.Id, s.Id, bas, bas.AddHours(1))).Basarili);
        Assert.True((await servis.OlusturAsync(t.SogukRampa.Id, s.Id, bas, bas.AddHours(1))).Basarili);
    }

    [Fact]
    public async Task Giden_arac_gelen_rampasina_alinmaz()
    {
        using var t = new TestVeri();
        var s = await SevkiyatEkle(t, SevkiyatYonu.Giden, new Tir { Plaka = "G" });
        var sonuc = await new RampaRandevuServisi(t.Db).OlusturAsync(t.GelenRampa.Id, s.Id, DateTime.UtcNow, DateTime.UtcNow.AddHours(1));
        Assert.False(sonuc.Basarili);
    }

    [Fact]
    public void Sifre_ozeti_dogrulanir_ve_yanlis_sifre_reddedilir()
    {
        var (ozet, tuz) = SifreServisi.Ozetle("gizli123");
        Assert.True(SifreServisi.Dogrula("gizli123", ozet, tuz));
        Assert.False(SifreServisi.Dogrula("gizli124", ozet, tuz));
        Assert.NotEqual(SifreServisi.Ozetle("gizli123").ozet, ozet); // tuz her seferinde farklı
    }
}
