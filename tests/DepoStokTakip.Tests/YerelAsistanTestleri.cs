using DepoStokTakip.Business.Asistan;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.Entities.Urunler;
using Xunit;

namespace DepoStokTakip.Tests;

public class YerelAsistanTestleri
{
    private static async Task<TestVeri> IplikliAsync()
    {
        var v = new TestVeri();
        IplikUrunu I(string sku, string numara, string ad, NumaraSistemi s = NumaraSistemi.Ne) => new()
        { Sku = sku, Barkod = "B" + sku, Ad = ad, Numara = numara, NumaraSistemi = s, Kategori = v.Vida.Kategori!, EnCm = 5, BoyCm = 5, YukseklikCm = 5, MinStok = 10 };
        var penye = I("PA-3001-P", "30/1", "Ne 30/1 %100 Pamuk Ring penye");
        v.Db.Urunler.AddRange(penye, I("PA-3001-SY", "30/1", "Ne 30/1 %100 Pamuk Ring penye Siyah"),
            I("PA-4001-KP", "40/1", "Ne 40/1 %100 Pamuk Kompakt penye"), I("EL-40D", "40", "Denye 40 %100 Elastan Filament", NumaraSistemi.Denye));
        await v.Db.SaveChangesAsync();
        var stok = new StokHareketServisi(v.Db);
        await stok.UygulaAsync(new GirisHareketi { UrunId = penye.Id, Miktar = 100, HedefGozId = v.NormalGozler[0].Id, LotNo = "P26-0101" });
        await stok.UygulaAsync(new CikisHareketi { UrunId = penye.Id, Miktar = 30, KaynakGozId = v.NormalGozler[0].Id, LotNo = "P26-0101" });
        return v;
    }

    /// <summary>Modelin örneklerinde birebir geçmeyen, günlük dilde ve yazım hatalı sorular doğru ekrana gitmeli.</summary>
    [Theory]
    [InlineData("depoda toplam kac kilo iplik var acaba", "stok")]
    [InlineData("hangi iplikler bitmek uzre", "tahmin")]
    [InlineData("boş gözümüz kaldı mı", "depo3b")]
    [InlineData("bugün gelecek tırlar hangileri", "rampa")]
    [InlineData("müşteriden gelen siparişi nasıl gireceğim", "cikis")]
    [InlineData("yedeği nasıl alıyoruz", "ayarlar")]
    [InlineData("tedarikçiden ne satın alalım", "satinalma")]
    [InlineData("geciken bir sevkiyatımız var mı", "sevkiyat")]
    [InlineData("işler nasıl gidiyor", "pano")]
    [InlineData("acil bir sorun var mı", "uyari")]
    [InlineData("dün kaç kilo çıkış oldu", "rapor")]
    [InlineData("en eski lot hangisi", "lot")]
    [InlineData("son sayım nasıl sonuçlandı", "sayim")]
    public async Task Gunluk_dildeki_soru_dogru_konuya_eslenir(string soru, string ekran)
    {
        using var v = await IplikliAsync();
        Assert.Equal(ekran, (await new YerelAsistan(v.Db).YanitlaAsync(soru)).Ekran);
    }

    [Theory]
    [InlineData("hava yarın nasıl olacak")]
    [InlineData("galatasaray maçı kaç kaç")]
    [InlineData("asdfgh")]
    [InlineData("?")]
    public async Task Alakasiz_soruda_uydurmaz_yakin_sorulari_onerir(string soru)
    {
        using var v = await IplikliAsync();
        var c = await new YerelAsistan(v.Db).YanitlaAsync(soru);
        Assert.Contains("anlayamadım", c.Metin);
        Assert.Equal(3, c.Oneriler!.Count);
    }

    [Fact]
    public async Task Sohbet_hafizasi_son_ipligi_hatirlar()
    {
        using var v = await IplikliAsync();
        var h = new SohbetHafizasi();
        Assert.Contains("70 kg", (await new YerelAsistan(v.Db, h).YanitlaAsync("Ne 30/1 penye nerede?")).Metin);
        Assert.Contains("30/1", (await new YerelAsistan(v.Db, h).YanitlaAsync("peki o ne zaman biter?")).Metin);
        Assert.Contains("Elastan", (await new YerelAsistan(v.Db, h).YanitlaAsync("peki elastan?")).Metin);
        // "bu ay" zaman ifadesidir, ipliğe gönderme sayılmaz
        Assert.DoesNotContain("Elastan", (await new YerelAsistan(v.Db, h).YanitlaAsync("bu ay ne kadar çıkış yapıldı")).Metin);
    }

    [Theory]
    [InlineData("siyah penye nerede", "Siyah")]
    [InlineData("40/1 kompakt kaç kilo var", "40/1")]
    [InlineData("elastandan ne kadar kaldı", "Elastan")]
    public async Task Iplik_adindan_taninir(string soru, string beklenen)
    {
        using var v = await IplikliAsync();
        Assert.Equal(beklenen, (await AracBaglami.OlusturAsync(v.Db, soru)).Urun?.Ad.Split(' ').First(k => k.Contains(beklenen)));
    }

    [Fact]
    public async Task Lot_numarasi_lot_kunyesine_gider()
    {
        using var v = await IplikliAsync();
        var c = await new YerelAsistan(v.Db).YanitlaAsync("p26-0101 lotu hatalı");
        Assert.Equal("lot", c.Ekran);
        Assert.Contains("70 kg", c.Metin);
    }

    [Fact]
    public void Donem_turkiye_gunune_gore_hesaplanir()
    {
        // 21 Aralık 22:30 UTC, Türkiye'de 22 Aralık 01:30'dur
        var an = new DateTime(2026, 12, 21, 22, 30, 0, DateTimeKind.Utc);
        var (ad, bas, _) = DonemHareketAraci.Donem("bugün ne çıktı", an);
        Assert.Equal(("Bugün", new DateTime(2026, 12, 21, 21, 0, 0)), (ad, bas));
        Assert.Equal("Dün", DonemHareketAraci.Donem("dün ne çıktı", an).Ad);
        Assert.Equal(new DateTime(2026, 11, 30, 21, 0, 0), DonemHareketAraci.Donem("geçen ay", an).Son);
    }
}
