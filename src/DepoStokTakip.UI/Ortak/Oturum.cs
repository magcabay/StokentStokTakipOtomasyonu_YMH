using DepoStokTakip.Entities.Kullanicilar;

namespace DepoStokTakip.UI.Ortak;

/// <summary>Giriş yapmış kullanıcı. Uygulama boyunca tek bir oturum vardır.</summary>
public static class Oturum
{
    public static Kullanici? Kullanici { get; private set; }

    public static void Baslat(Kullanici kullanici) => Kullanici = kullanici;
    public static void Kapat() => Kullanici = null;

    public static string AdSoyad => Kullanici?.AdSoyad ?? "";
    public static string RolAdi => Kullanici?.Rol switch
    {
        KullaniciRolu.Yonetici => "Yönetici",
        KullaniciRolu.DepoSorumlusu => "Depo sorumlusu",
        KullaniciRolu.Operator => "Operatör",
        _ => ""
    };

    public static string BasHarfler
    {
        get
        {
            var parcalar = AdSoyad.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parcalar.Length switch
            {
                0 => "?",
                1 => parcalar[0][..1].ToUpper(),
                _ => (parcalar[0][..1] + parcalar[^1][..1]).ToUpper()
            };
        }
    }
}
