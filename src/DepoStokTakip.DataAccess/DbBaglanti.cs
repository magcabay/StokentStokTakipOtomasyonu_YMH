using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DepoStokTakip.DataAccess;

/// <summary>
/// Bağlantı cümlesi şu sırayla aranır:
/// 1) Uygulama klasöründeki "baglanti.txt" dosyası (kurulum programı yazar; bu kopyaya özeldir)
/// 2) DEPOSTOKTAKIP_DB ortam değişkeni
/// 3) Varsayılan: bu bilgisayardaki PostgreSQL
/// baglanti.txt Git'e gönderilmez (.gitignore).
/// </summary>
public static class DbBaglanti
{
    public const string OrtamDegiskeni = "DEPOSTOKTAKIP_DB";
    public const string DosyaAdi = "baglanti.txt";

    public static string BaglantiCumlesi()
    {
        var dosya = Path.Combine(AppContext.BaseDirectory, DosyaAdi);
        if (File.Exists(dosya))
        {
            var icerik = File.ReadAllText(dosya).Trim();
            if (icerik.Length > 0) return icerik;
        }

        // Uygulamayı başlatan program eski bir ortamla açılmışsa değişken süreçte görünmez; kullanıcı ayarından da okunur
        var ortam = Environment.GetEnvironmentVariable(OrtamDegiskeni)
                    ?? Environment.GetEnvironmentVariable(OrtamDegiskeni, EnvironmentVariableTarget.User);
        if (!string.IsNullOrWhiteSpace(ortam)) return ortam.Trim();

        return $"Host=localhost;Port=5432;Database=depostoktakip;Username={Environment.UserName}";
    }

    public static DbContextOptions<DepoDbContext> Secenekler(string? baglanti = null) =>
        new DbContextOptionsBuilder<DepoDbContext>()
            .UseNpgsql(baglanti ?? BaglantiCumlesi())
            .Options;

    /// <summary>Uygulamada seçili depo; oluşturulan her bağlam bununla süzülür.</summary>
    public static int? AktifDepoId { get; set; }

    public static DepoDbContext Olustur(string? baglanti = null) => new(Secenekler(baglanti)) { AktifDepoId = AktifDepoId };

    /// <summary>Şirket geneli (genel merkez) sorguları için süzgeçsiz bağlam.</summary>
    public static DepoDbContext TumDepolar() => new(Secenekler());
}

/// <summary>"dotnet ef migrations" komutlarının DbContext'i oluşturabilmesi için.</summary>
public class TasarimZamaniFabrikasi : IDesignTimeDbContextFactory<DepoDbContext>
{
    public DepoDbContext CreateDbContext(string[] args) => DbBaglanti.Olustur();
}
