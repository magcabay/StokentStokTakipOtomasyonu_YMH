using System.Diagnostics;

namespace DepoStokTakip.DataAccess;

/// <summary>
/// PostgreSQL Windows servisi olarak kurulu değilse sunucuyu uygulama başlatır.
/// Uygulamanın yanındaki "veritabani-sunucu.txt" dosyasında 1. satır pg_ctl.exe, 2. satır veri klasörüdür;
/// dosya yoksa (sunucu servis olarak çalışıyorsa) hiçbir şey yapılmaz.
/// </summary>
public static class VeritabaniSunucusu
{
    public const string AyarDosyasi = "veritabani-sunucu.txt";

    public static void BaslatGerekirse()
    {
        var yol = Path.Combine(AppContext.BaseDirectory, AyarDosyasi);
        if (!File.Exists(yol)) return;
        var satirlar = File.ReadAllLines(yol).Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
        if (satirlar.Length < 2 || !File.Exists(satirlar[0]) || !Directory.Exists(satirlar[1])) return;
        var (pgCtl, veri) = (satirlar[0], satirlar[1]);

        if (Calistir(pgCtl, "status", "-D", veri) == 0) return;   // zaten açık
        // Günlük veri klasörünün dışında tutulur; içinde olursa kurtarma sırasında dosya çakışması bekletir
        var gunluk = veri.TrimEnd('\\', '/') + "-sunucu.log";
        Calistir(pgCtl, "start", "-D", veri, "-l", gunluk, "-w", "-t", "60");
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
