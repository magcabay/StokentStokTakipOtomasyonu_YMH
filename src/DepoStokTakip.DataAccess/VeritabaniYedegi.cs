using System.Diagnostics;
using Npgsql;

namespace DepoStokTakip.DataAccess;

/// <summary>Veritabanının tam yedeğini pg_dump ile tek dosyaya alır (geri yüklemek için pg_restore).</summary>
public static class VeritabaniYedegi
{
    public static async Task<long> AlAsync(string dosya, CancellationToken ct = default)
    {
        var pgDump = AracBul() ?? throw new FileNotFoundException("pg_dump bulunamadı. PostgreSQL araçlarının bu bilgisayarda kurulu olması gerekir.");
        var b = new NpgsqlConnectionStringBuilder(DbBaglanti.BaglantiCumlesi());
        var gecici = dosya + ".yazılıyor";
        var bilgi = new ProcessStartInfo(pgDump) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
        foreach (var p in new[] { "-h", b.Host ?? "localhost", "-p", b.Port.ToString(), "-U", b.Username ?? "postgres", "-w", "-Fc", "-f", gecici, b.Database ?? "" })
            bilgi.ArgumentList.Add(p);
        // Şifre komut satırında görünmesin diye ortam değişkeniyle verilir
        if (!string.IsNullOrEmpty(b.Password)) bilgi.Environment["PGPASSWORD"] = b.Password;
        try
        {
            using var islem = Process.Start(bilgi) ?? throw new InvalidOperationException("pg_dump başlatılamadı.");
            var hata = await islem.StandardError.ReadToEndAsync(ct);
            await islem.WaitForExitAsync(ct);
            if (islem.ExitCode != 0) throw new InvalidOperationException("Yedek alınamadı: " + hata.Trim());
            // Yarım kalan yedek, eldeki sağlam yedeğin üstüne yazılmaz: dosya ancak bitince yerine konur
            File.Move(gecici, dosya, overwrite: true);
            return new FileInfo(dosya).Length;
        }
        finally { if (File.Exists(gecici)) File.Delete(gecici); }
    }

    private static string? AracBul()
    {
        const string ad = "pg_dump.exe";
        var adaylar = new List<string>();
        if (VeritabaniSunucusu.AracKlasoru is { } klasor) adaylar.Add(Path.Combine(klasor, ad));
        adaylar.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).Select(p => Path.Combine(p.Trim('"'), ad)));
        var kurulum = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PostgreSQL");
        if (Directory.Exists(kurulum)) adaylar.AddRange(Directory.GetDirectories(kurulum).OrderDescending().Select(k => Path.Combine(k, "bin", ad)));
        return adaylar.FirstOrDefault(File.Exists);
    }
}
