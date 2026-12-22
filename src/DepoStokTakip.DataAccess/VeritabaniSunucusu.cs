using System.Diagnostics;

namespace DepoStokTakip.DataAccess;

/// <summary>
/// PostgreSQL Windows servisi olarak kurulu değilse sunucuyu uygulama başlatır, kapanırken de düzgünce durdurur
/// (düzgün durmayan sunucu bir sonraki açılışta kurtarma yapar ve açılışı yavaşlatır).
/// Uygulamanın yanındaki "veritabani-sunucu.txt" dosyasında 1. satır pg_ctl.exe, 2. satır veri klasörüdür;
/// dosya yoksa (sunucu servis olarak çalışıyorsa) hiçbir şey yapılmaz.
/// </summary>
public static class VeritabaniSunucusu
{
    public const string AyarDosyasi = "veritabani-sunucu.txt";
    private static (string PgCtl, string Veri)? _bizBaslattik;

    public static void BaslatGerekirse()
    {
        if (Ayar() is not var (pgCtl, veri)) return;
        if (Calistir(pgCtl, "status", "-D", veri) == 0) return;   // zaten açık

        // Günlük veri klasörünün dışında tutulur; içinde olursa kurtarma sırasında dosya çakışması bekletir
        var gunluk = veri.TrimEnd('\\', '/') + "-sunucu.log";
        if (Calistir(pgCtl, "start", "-D", veri, "-l", gunluk, "-w", "-t", "60") == 0) _bizBaslattik = (pgCtl, veri);
    }

    /// <summary>Sunucuyu uygulama açtıysa kapatır; zaten açıksa dokunmaz.</summary>
    public static void Durdur()
    {
        if (_bizBaslattik is not var (pgCtl, veri)) return;
        Calistir(pgCtl, "stop", "-D", veri, "-m", "fast", "-w", "-t", "20");
        _bizBaslattik = null;
    }

    /// <summary>PostgreSQL araçlarının (pg_dump...) klasörü; ayar dosyası yoksa null.</summary>
    public static string? AracKlasoru => Ayar() is var (pgCtl, _) ? Path.GetDirectoryName(pgCtl) : null;

    private static (string, string)? Ayar()
    {
        var yol = Path.Combine(AppContext.BaseDirectory, AyarDosyasi);
        if (!File.Exists(yol)) return null;
        var s = File.ReadAllLines(yol).Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
        return s.Length >= 2 && File.Exists(s[0]) && Directory.Exists(s[1]) ? (s[0], s[1]) : null;
    }

    private static int Calistir(string program, params string[] parametreler)
    {
        var bilgi = new ProcessStartInfo(program) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var p in parametreler) bilgi.ArgumentList.Add(p);
        using var islem = Process.Start(bilgi);
        if (islem is null || !islem.WaitForExit(70_000)) return -1;
        return islem.ExitCode;
    }
}
