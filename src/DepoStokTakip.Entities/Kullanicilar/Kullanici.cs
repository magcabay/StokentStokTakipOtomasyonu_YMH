using DepoStokTakip.Entities.Ortak;

namespace DepoStokTakip.Entities.Kullanicilar;

public enum KullaniciRolu { Yonetici = 1, DepoSorumlusu = 2, Operator = 3 }

public enum TemaTercihi { Acik = 0, Koyu = 1 }

public class Kullanici : BaseEntity
{
    public string KullaniciAdi { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    public KullaniciRolu Rol { get; set; } = KullaniciRolu.Operator;

    /// <summary>Şifre asla düz metin tutulmaz: PBKDF2 özeti + tuz.</summary>
    public string SifreOzeti { get; set; } = "";
    public string SifreTuzu { get; set; } = "";

    public TemaTercihi Tema { get; set; } = TemaTercihi.Acik;
    public DateTime? SonGirisTarihi { get; set; }
}
