using DepoStokTakip.Entities.Ortak;

namespace DepoStokTakip.Entities.Kullanicilar;

/// <summary>Yonetici = genel merkez (tüm depolar), DepoSorumlusu = depo müdürü, Operator = personel.</summary>
public enum KullaniciRolu { Yonetici = 1, DepoSorumlusu = 2, Operator = 3, BirimSefi = 4 }

public enum Birim { Genel = 0, MalKabul = 1, Depolama = 2, ToplamaPaketleme = 3, Sevkiyat = 4, KaliteSayim = 5 }

public enum TemaTercihi { Acik = 0, Koyu = 1 }

public class Kullanici : BaseEntity, IDenetlenir
{
    public string KullaniciAdi { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    public KullaniciRolu Rol { get; set; } = KullaniciRolu.Operator;

    /// <summary>Boşsa genel merkez: bütün depolar.</summary>
    public int? DepoId { get; set; }
    public Birim Birim { get; set; } = Birim.Genel;

    /// <summary>Şifre asla düz metin tutulmaz: PBKDF2 özeti + tuz.</summary>
    public string SifreOzeti { get; set; } = "";
    public string SifreTuzu { get; set; } = "";

    public TemaTercihi Tema { get; set; } = TemaTercihi.Acik;
    public DateTime? SonGirisTarihi { get; set; }
}
