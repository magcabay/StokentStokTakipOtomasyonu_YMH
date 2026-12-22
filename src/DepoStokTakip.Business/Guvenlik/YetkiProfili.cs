using DepoStokTakip.Entities.Kullanicilar;

namespace DepoStokTakip.Business.Guvenlik;

/// <summary>
/// Kullanıcının uygulamayı nasıl gördüğü: hangi ekranlar, hangi depolar, kimleri yönetebildiği.
/// Her rol kendi sınıfında tanımlıdır; arayüz rolü sormaz, profile sorar (çok biçimlilik).
/// </summary>
public abstract class YetkiProfili
{
    /// <summary>Herkesin gördüğü ekranlar.</summary>
    protected static readonly string[] Ortak = ["pano", "uyari", "terminal", "depo3b", "asistan", "ayarlar"];

    public abstract bool Gorur(string sayfa);
    /// <summary>Depolar arasında geçiş yapabilir mi?</summary>
    public virtual bool TumDepolar => false;
    public virtual bool PersonelEkler => false;

    public static YetkiProfili Icin(Kullanici k) => k.Rol switch
    {
        KullaniciRolu.Yonetici => new GenelMerkezProfili(),
        KullaniciRolu.DepoSorumlusu => new DepoMuduruProfili(),
        KullaniciRolu.BirimSefi => new BirimSefiProfili(k.Birim),
        _ => new PersonelProfili(k.Birim)
    };

    public static string[] BirimEkranlari(Birim birim) => birim switch
    {
        Birim.MalKabul => ["giris", "satinalma", "sevkiyat", "rampa", "stok", "transfer", "kamera"],
        Birim.Depolama => ["stok", "lot", "depo", "paket", "rota", "transfer"],
        Birim.ToplamaPaketleme => ["cikis", "paket", "rota", "stok"],
        Birim.Sevkiyat => ["sevkiyat", "rampa", "harita", "paket", "transfer", "kamera"],
        Birim.KaliteSayim => ["sayim", "lot", "depo", "stok"],
        _ => ["stok", "lot", "giris", "satinalma", "cikis", "paket", "sevkiyat", "harita", "sayim", "depo", "rampa", "rota", "transfer", "kamera"]
    };

    public static string RolAdi(KullaniciRolu rol) => rol switch
    {
        KullaniciRolu.Yonetici => "Genel merkez yöneticisi",
        KullaniciRolu.DepoSorumlusu => "Depo müdürü",
        KullaniciRolu.BirimSefi => "Birim şefi",
        _ => "Depo personeli"
    };

    public static string BirimAdi(Birim birim) => birim switch
    {
        Birim.MalKabul => "Mal kabul",
        Birim.Depolama => "Depolama ve ikmal",
        Birim.ToplamaPaketleme => "Toplama ve paketleme",
        Birim.Sevkiyat => "Sevkiyat",
        Birim.KaliteSayim => "Kalite ve sayım",
        _ => "Depo yönetimi"
    };
}

public class GenelMerkezProfili : YetkiProfili
{
    public override bool Gorur(string sayfa) => true;
    public override bool TumDepolar => true;
    public override bool PersonelEkler => true;
}

/// <summary>Kendi deposunun her şeyini görür; şirket geneli ekranı göremez.</summary>
public class DepoMuduruProfili : YetkiProfili
{
    public override bool Gorur(string sayfa) => sayfa != "depolar";
    public override bool PersonelEkler => true;
}

public class BirimSefiProfili(Birim birim) : YetkiProfili
{
    public override bool Gorur(string sayfa) =>
        Ortak.Contains(sayfa) || BirimEkranlari(birim).Contains(sayfa) || sayfa is "personel" or "rapor"
        || (sayfa == "tahmin" && birim == Birim.Depolama);
}

public class PersonelProfili(Birim birim) : YetkiProfili
{
    public override bool Gorur(string sayfa) => Ortak.Contains(sayfa) || BirimEkranlari(birim).Contains(sayfa);
}
