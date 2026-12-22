using DepoStokTakip.Business.Kalite;
using DepoStokTakip.Business.Lojistik;
using DepoStokTakip.Business.Raporlar;
using DepoStokTakip.Business.Siparisler;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.Entities.Cariler;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DepoStokTakip.Tests;

public class SatinAlmaTestleri
{
    private static async Task<(TestVeri V, Tedarikci T, Tir Arac)> KurAsync()
    {
        var v = new TestVeri();
        var t = new Tedarikci { Kod = "T1", Unvan = "Maraş Pamuk", Sehir = "Kahramanmaraş" };
        var arac = new Tir { TasiyiciFirma = "Hızlı", Plaka = "46 AB 1" };
        v.Db.AddRange(t, arac);
        await v.Db.SaveChangesAsync();
        return (v, t, arac);
    }

    [Fact]
    public async Task Siparis_sevkiyat_ve_mal_kabulle_kapanir()
    {
        var (v, t, arac) = await KurAsync();
        using var _ = v;
        var servis = new SatinAlmaServisi(v.Db);
        var s = (await servis.OlusturAsync(t.Id, [(v.Vida.Id, 60), (v.Vida.Id, 40)])).Veri!;
        Assert.Equal(100, Assert.Single(s.Kalemler).Miktar);

        Assert.False((await servis.SevkiyatOlusturAsync(s.Id, arac.Id, 900, DateTime.UtcNow)).Basarili);   // onaysız gönderilemez
        Assert.True((await servis.OnaylaAsync(s.Id)).Basarili);
        Assert.True((await servis.SevkiyatOlusturAsync(s.Id, arac.Id, 900, DateTime.UtcNow)).Basarili);
        Assert.False((await servis.SevkiyatOlusturAsync(s.Id, arac.Id, 900, DateTime.UtcNow)).Basarili);   // ikinci kez açılmaz
        Assert.False((await servis.IptalAsync(s.Id)).Basarili);

        var sevk = await v.Db.Sevkiyatlar.SingleAsync(x => x.AsnNo == s.SiparisNo);
        foreach (var d in new[] { SevkiyatDurumu.Yuklendi, SevkiyatDurumu.Yolda, SevkiyatDurumu.DepoKapisinda }) sevk.DurumDegistir(d, DateTime.UtcNow);
        await v.Db.SaveChangesAsync();

        var kabul = new AsnKabulServisi(v.Db, new StokHareketServisi(v.Db));
        Assert.True((await kabul.KabulEtAsync(new KabulIstegi(v.Vida.Id, 60, 0, SevkiyatId: sevk.Id))).Basarili);
        Assert.Equal(SiparisDurumu.KismenKarsilandi, (await servis.ListeAsync()).Single().Durum);
        Assert.True((await kabul.KabulEtAsync(new KabulIstegi(v.Vida.Id, 40, 0, SevkiyatId: sevk.Id))).Basarili);
        Assert.Equal(SiparisDurumu.Tamamlandi, (await servis.ListeAsync()).Single().Durum);
    }

    [Fact]
    public async Task Acik_siparis_oneriden_dusulur_ve_tedarikci_son_alimdan_gelir()
    {
        var (v, t, _) = await KurAsync();
        using var __ = v;
        v.Vida.MaxStok = 500;
        var stok = new StokHareketServisi(v.Db);
        await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 100, HedefGozId = v.NormalGozler[0].Id, TedarikciId = t.Id });
        await stok.UygulaAsync(new CikisHareketi { UrunId = v.Vida.Id, Miktar = 90, KaynakGozId = v.NormalGozler[0].Id });

        var servis = new SatinAlmaServisi(v.Db);
        var oneri = Assert.Single(await servis.OnerilerAsync());
        Assert.Equal((490m, t.Id), (oneri.Miktar, oneri.TedarikciId!.Value));
        Assert.True((await servis.OnerilerdenOlusturAsync([oneri])).Basarili);
        Assert.Empty(await servis.OnerilerAsync());   // aynı mal ikinci kez önerilmez
    }

    [Fact]
    public async Task Lot_kunyesi_tedarikciden_musteriye_izlenir()
    {
        var (v, t, _) = await KurAsync();
        using var __ = v;
        var m = new Musteri { Kod = "M1", Unvan = "Uludağ Örme" };
        v.Db.Add(m);
        await v.Db.SaveChangesAsync();
        var stok = new StokHareketServisi(v.Db);
        await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 100, HedefGozId = v.NormalGozler[0].Id, LotNo = "L1", TedarikciId = t.Id, Tarih = DateTime.UtcNow.AddDays(-100) });
        await stok.UygulaAsync(new TransferHareketi { UrunId = v.Vida.Id, Miktar = 40, KaynakGozId = v.NormalGozler[0].Id, HedefGozId = v.NormalGozler[1].Id, LotNo = "L1" });
        await stok.UygulaAsync(new CikisHareketi { UrunId = v.Vida.Id, Miktar = 30, KaynakGozId = v.NormalGozler[0].Id, LotNo = "L1", MusteriId = m.Id });

        var servis = new LotIzlemeServisi(v.Db);
        var lot = Assert.Single(await servis.LotlarAsync());
        Assert.Equal((70m, 2, 100), (lot.Kg, lot.GozSayisi, lot.YasGun!.Value));
        var k = (await servis.KunyeAsync(v.Vida.Id, "L1"))!;
        Assert.Equal("Maraş Pamuk", k.Tedarikci);
        Assert.Equal(3, k.Adimlar.Count);
        Assert.Equal("Uludağ Örme", Assert.Single(k.Analiz.Sevkler).Musteri);

        var yas = await new StokYaslandirmaRaporu().UretAsync(v.Db);
        Assert.Equal(70m, yas.Rows[0]["91-180 gün"]);
    }

    [Fact]
    public async Task Yeni_raporlar_bos_ve_dolu_veride_calisir()
    {
        var (v, t, _) = await KurAsync();
        using var __ = v;
        Rapor[] raporlar = [new StokYaslandirmaRaporu(), new StokDevirRaporu(), new TedarikciPerformansRaporu(), new SiparisKarsilamaRaporu()];
        foreach (var r in raporlar) Assert.Equal(0, (await r.UretAsync(v.Db)).Rows.Count);
        var stok = new StokHareketServisi(v.Db);
        await stok.UygulaAsync(new GirisHareketi { UrunId = v.Vida.Id, Miktar = 200, HedefGozId = v.NormalGozler[0].Id, Tarih = DateTime.UtcNow.AddDays(-20) });
        await stok.UygulaAsync(new CikisHareketi { UrunId = v.Vida.Id, Miktar = 100, KaynakGozId = v.NormalGozler[0].Id });
        var devir = (await new StokDevirRaporu().UretAsync(v.Db)).Rows[0];
        // Açılış 0, kapanış 100 → ortalama 50; 100 / 50 = 2 kez
        Assert.Equal((2m, "Yavaş"), ((decimal)devir["Devir (kez/yıl)"], (string)devir["Durum"]));
    }

    [Theory]
    [InlineData("00614141123456789", 0)]
    [InlineData("37610425002123456", 9)]
    public void Sscc_kontrol_hanesi_gs1_kuralina_uyar(string govde, int beklenen) => Assert.Equal(beklenen, Sscc.KontrolHanesi(govde));

    [Fact]
    public void Sscc_tekil_ve_tekrar_uretilebilir()
    {
        var kodlar = Enumerable.Range(1, 99).Select(p => Sscc.Uret(1234, p)).ToList();
        Assert.All(kodlar, k => Assert.True(Sscc.Gecerli(k)));
        Assert.Equal(99, kodlar.Distinct().Count());
        Assert.Equal(kodlar[0], Sscc.Uret(1234, 1));
        Assert.False(Sscc.Gecerli(kodlar[0][..17] + (kodlar[0][17] == '0' ? '1' : '0')));
    }
}
