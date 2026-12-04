using DepoStokTakip.Entities.Ortak;

namespace DepoStokTakip.Entities.Cariler;

/// <summary>Tedarikçi ve müşterinin ortak tabanı (kalıtım örneği).</summary>
public abstract class Cari : BaseEntity, IDenetlenir
{
    public string Kod { get; set; } = "";
    public string Unvan { get; set; } = "";
    public string? VergiNo { get; set; }
    public string? Telefon { get; set; }
    public string? Eposta { get; set; }
    public string? Adres { get; set; }
    public string? Sehir { get; set; }
    public string Ulke { get; set; } = "Türkiye";

    public abstract string CariTuruAdi { get; }
}

public class Tedarikci : Cari
{
    /// <summary>Siparişten teslimata ortalama gün. Stok tahmininde yeniden sipariş noktası için kullanılır.</summary>
    public int OrtalamaTedarikSuresiGun { get; set; } = 7;
    public override string CariTuruAdi => "Tedarikçi";
}

public class Musteri : Cari
{
    public string? TeslimatAdresi { get; set; }
    public override string CariTuruAdi => "Müşteri";
}
