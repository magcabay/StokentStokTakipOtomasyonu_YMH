using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Lojistik;

public record HaritaSevki(string No, string Tur, string Firma, string Arac, string Durum, bool Gelen, bool Gecikmeli,
    double[] Cikis, double[] Varis, double Ilerleme, string Eta);

/// <summary>Haritadaki araç konumları gerçek GPS değil, çıkış ve tahmini varış zamanından hesaplanan benzetimdir.</summary>
public class HaritaServisi(DepoDbContext db)
{
    private static readonly Dictionary<string, double[]> Noktalar = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Bursa"] = [40.26, 29.02], ["Kahramanmaraş"] = [37.58, 36.93], ["Gaziantep"] = [37.06, 37.38], ["Uşak"] = [38.68, 29.41],
        ["Denizli"] = [37.78, 29.09], ["İstanbul"] = [41.01, 28.97], ["Köln"] = [50.94, 6.96], ["Ahmedabad"] = [23.03, 72.57],
        ["Mundra"] = [22.84, 69.72], ["Gemlik"] = [40.43, 29.15]
    };

    /// <summary>"Yumak İplik Bursa Deposu" gibi metinlerde geçen şehri bulur.</summary>
    public static double[]? Konum(string metin) =>
        Noktalar.FirstOrDefault(n => metin.Contains(n.Key, StringComparison.OrdinalIgnoreCase)).Value;

    public static double Ilerleme(Sevkiyat s, DateTime simdi)
    {
        if (s.Durum is SevkiyatDurumu.Planlandi or SevkiyatDurumu.Hazirlaniyor) return 0;
        if (s.Durum is SevkiyatDurumu.DepoKapisinda or SevkiyatDurumu.Rampada or SevkiyatDurumu.Bosaltildi or SevkiyatDurumu.Tamamlandi) return 1;
        var sure = (s.TahminiVaris - s.PlanlananCikis).TotalMinutes;
        return sure <= 0 ? 0 : Math.Clamp((simdi - s.PlanlananCikis).TotalMinutes / sure, 0, 0.97);
    }

    public async Task<List<HaritaSevki>> ListeAsync(CancellationToken ct = default)
    {
        var sevkiyatlar = await db.Sevkiyatlar.AsNoTracking().Include(s => s.TasimaAraci).Include(s => s.Cari)
            .Where(s => s.AktifMi && s.Durum != SevkiyatDurumu.Tamamlandi && s.Durum != SevkiyatDurumu.Iptal)
            .OrderBy(s => s.TahminiVaris).ToListAsync(ct);
        return sevkiyatlar.Select(s => (s, a: Konum(s.CikisNoktasi), b: Konum(s.VarisNoktasi)))
            .Where(x => x.a is not null && x.b is not null)
            .Select(x => new HaritaSevki(x.s.SevkiyatNo, x.s.TasimaAraci switch { Gemi => "gemi", Ucak => "ucak", _ => "tir" },
                x.s.Cari?.Unvan ?? "", x.s.TasimaAraci?.Tanim ?? "", x.s.Durum.ToString(), x.s.Yon == SevkiyatYonu.Gelen, x.s.GecikmeliMi,
                x.a!, x.b!, Ilerleme(x.s, DateTime.UtcNow), x.s.TahminiVaris.ToLocalTime().ToString("dd.MM HH:mm")))
            .ToList();
    }
}
