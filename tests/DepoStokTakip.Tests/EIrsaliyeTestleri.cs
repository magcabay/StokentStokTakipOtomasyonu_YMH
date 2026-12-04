using DepoStokTakip.Business.Lojistik;
using DepoStokTakip.Entities.Cariler;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Urunler;
using Xunit;

namespace DepoStokTakip.Tests;

public class EIrsaliyeTestleri
{
    private static Sevkiyat Ornek(SevkiyatYonu yon) => new()
    {
        Id = 42, SevkiyatNo = "SV-42", Yon = yon, PlanlananCikis = DateTime.UtcNow,
        Cari = new Musteri { Unvan = "Örnek Örme", VergiNo = "1234567890", Sehir = "İstanbul" },
        TasimaAraci = new Tir { Plaka = "16 ABC 123", SoforAdi = "Ali" },
        Kalemler = { new SevkiyatKalemi { UrunId = 1, BeklenenMiktar = 450.5m, LotNo = "P26-0101",
            Urun = new IplikUrunu { Sku = "NE301", Ad = "Ne 30/1 Pamuk", Harman = "%100 Pamuk" } } }
    };

    [Fact]
    public void Giden_sevkiyattan_ubl_tr_irsaliye_uretilir()
    {
        var sonuc = EIrsaliyeUretici.Uret(Ornek(SevkiyatYonu.Giden), new DateTime(2026, 12, 4, 10, 0, 0));
        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var xml = sonuc.Veri!.ToString();
        Assert.Contains("<cbc:ID>YMK2026000000042</cbc:ID>", xml);
        Assert.Contains("TEMELIRSALIYE", xml);
        Assert.Contains("<cbc:LotNumberID>P26-0101</cbc:LotNumberID>", xml);
        Assert.Contains("unitCode=\"KGM\">450.5<", xml);
        Assert.Contains("16 ABC 123", xml);
    }

    [Fact]
    public void Gelen_sevkiyat_icin_irsaliye_uretilmez() =>
        Assert.False(EIrsaliyeUretici.Uret(Ornek(SevkiyatYonu.Gelen)).Basarili);
}
