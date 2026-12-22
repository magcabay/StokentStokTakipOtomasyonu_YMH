using DepoStokTakip.Entities.Lojistik;

namespace DepoStokTakip.Business.Lojistik;

/// <summary>Sevkiyat durumlarının ekranda görünen adı; bütün ekranlarda aynıdır.</summary>
public static class SevkiyatDurumAdi
{
    public static string Bul(SevkiyatDurumu d) => d switch
    {
        SevkiyatDurumu.Planlandi => "Planlandı", SevkiyatDurumu.Hazirlaniyor => "Hazırlanıyor",
        SevkiyatDurumu.Yuklendi => "Yüklendi", SevkiyatDurumu.Yolda => "Yolda",
        SevkiyatDurumu.LimandaGumrukte => "Gümrükte", SevkiyatDurumu.DepoKapisinda => "Kapıda",
        SevkiyatDurumu.Rampada => "Rampada", SevkiyatDurumu.Bosaltildi => "Boşaltıldı",
        SevkiyatDurumu.Tamamlandi => "Tamamlandı", _ => "İptal"
    };
}
