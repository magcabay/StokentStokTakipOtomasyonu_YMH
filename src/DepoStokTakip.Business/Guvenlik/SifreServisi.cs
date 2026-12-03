using System.Security.Cryptography;

namespace DepoStokTakip.Business.Guvenlik;

/// <summary>PBKDF2 (SHA-256, 100.000 tur) ile şifre özeti. Şifreler asla düz metin saklanmaz.</summary>
public static class SifreServisi
{
    private const int TuzBoyutu = 16;
    private const int OzetBoyutu = 32;
    private const int Tur = 100_000;

    public static (string ozet, string tuz) Ozetle(string sifre)
    {
        var tuz = RandomNumberGenerator.GetBytes(TuzBoyutu);
        var ozet = Rfc2898DeriveBytes.Pbkdf2(sifre, tuz, Tur, HashAlgorithmName.SHA256, OzetBoyutu);
        return (Convert.ToBase64String(ozet), Convert.ToBase64String(tuz));
    }

    public static bool Dogrula(string sifre, string ozet, string tuz)
    {
        var tuzBaytlari = Convert.FromBase64String(tuz);
        var beklenen = Convert.FromBase64String(ozet);
        var hesaplanan = Rfc2898DeriveBytes.Pbkdf2(sifre, tuzBaytlari, Tur, HashAlgorithmName.SHA256, beklenen.Length);
        return CryptographicOperations.FixedTimeEquals(hesaplanan, beklenen);
    }
}
