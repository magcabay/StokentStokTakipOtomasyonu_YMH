namespace DepoStokTakip.Entities.Ortak;

/// <summary>
/// İşaret arayüzü: bu varlıklarda yapılan her ekleme, alan değişikliği ve silme,
/// eski ve yeni değeriyle <see cref="DegisiklikKaydi"/> olarak kendiliğinden yazılır.
/// </summary>
public interface IDenetlenir { }

public enum DegisiklikTuru { Ekleme = 1, Guncelleme = 2, Silme = 3 }

/// <summary>Bir varlığın bir alanındaki tek değişiklik (kim, ne zaman, eski → yeni).</summary>
public class DegisiklikKaydi
{
    public long Id { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
    public int? KullaniciId { get; set; }
    /// <summary>Varlığın sınıf adı (ör. IplikUrunu, Musteri).</summary>
    public string Varlik { get; set; } = "";
    public int KayitId { get; set; }
    /// <summary>Kaydın okunur adı (kod, ad, sipariş no...): kayıt silinse bile iz anlaşılır kalır.</summary>
    public string KayitAdi { get; set; } = "";
    public DegisiklikTuru Tur { get; set; }
    public string Alan { get; set; } = "";
    public string? EskiDeger { get; set; }
    public string? YeniDeger { get; set; }
}
