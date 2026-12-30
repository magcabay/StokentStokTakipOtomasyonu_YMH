using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Lojistik;

public record HaritaSevki(string No, string Tur, string Firma, string Arac, string Durum, bool Gelen, bool Gecikmeli,
    double[] Cikis, double[] Varis, double Ilerleme, string Eta, bool Bugun, bool Yolda);

/// <summary>Haritadaki araç konumları gerçek GPS değil, çıkış ve tahmini varış zamanından hesaplanan benzetimdir.</summary>
public class HaritaServisi(DepoDbContext db)
{
    private static readonly Dictionary<string, double[]> Noktalar = new()
    {
        ["Bursa"] = [40.26, 29.02], ["Kahramanmaraş"] = [37.58, 36.93], ["Gaziantep"] = [37.06, 37.38], ["Uşak"] = [38.68, 29.41],
        ["Denizli"] = [37.78, 29.09], ["İstanbul"] = [41.01, 28.97], ["Köln"] = [50.94, 6.96], ["Ahmedabad"] = [23.03, 72.57],
        ["Mundra"] = [22.84, 69.72], ["Gemlik"] = [40.43, 29.15],
        ["Tekirdağ"] = [40.98, 27.51], ["Kocaeli"] = [40.77, 29.94], ["İzmir"] = [38.42, 27.14], ["Manisa"] = [38.61, 27.43],
        ["Ankara"] = [39.93, 32.86], ["Kayseri"] = [38.73, 35.48], ["Konya"] = [37.87, 32.49], ["Eskişehir"] = [39.78, 30.52],
        ["Adana"] = [37.00, 35.32], ["Mersin"] = [36.81, 34.64], ["Antalya"] = [36.90, 30.70], ["Malatya"] = [38.35, 38.31],
        ["Diyarbakır"] = [37.91, 40.24], ["Şanlıurfa"] = [37.16, 38.80], ["Samsun"] = [41.29, 36.33], ["Trabzon"] = [41.00, 39.72],
        ["Tokat"] = [40.31, 36.55], ["Erzurum"] = [39.90, 41.27],
        ["Adıyaman"] = [37.76, 38.28], ["Afyonkarahisar"] = [38.76, 30.54], ["Ağrı"] = [39.72, 43.05], ["Aksaray"] = [38.37, 34.04],
        ["Amasya"] = [40.65, 35.83], ["Ardahan"] = [41.11, 42.70], ["Artvin"] = [41.18, 41.82], ["Aydın"] = [37.85, 27.85],
        ["Balıkesir"] = [39.65, 27.89], ["Bartın"] = [41.64, 32.34], ["Batman"] = [37.88, 41.13], ["Bayburt"] = [40.26, 40.22],
        ["Bilecik"] = [40.14, 29.98], ["Bingöl"] = [38.88, 40.50], ["Bitlis"] = [38.40, 42.11], ["Bolu"] = [40.74, 31.61],
        ["Burdur"] = [37.72, 30.29], ["Çanakkale"] = [40.15, 26.41], ["Çankırı"] = [40.60, 33.61], ["Çorum"] = [40.55, 34.95],
        ["Düzce"] = [40.84, 31.16], ["Edirne"] = [41.68, 26.56], ["Elazığ"] = [38.67, 39.22], ["Erzincan"] = [39.75, 39.49],
        ["Giresun"] = [40.91, 38.39], ["Gümüşhane"] = [40.46, 39.48], ["Hakkari"] = [37.57, 43.74], ["Hatay"] = [36.20, 36.16],
        ["Iğdır"] = [39.92, 44.04], ["Isparta"] = [37.76, 30.55], ["Karabük"] = [41.20, 32.63], ["Karaman"] = [37.18, 33.22],
        ["Kars"] = [40.60, 43.10], ["Kastamonu"] = [41.38, 33.78], ["Kırıkkale"] = [39.85, 33.51], ["Kırklareli"] = [41.73, 27.22],
        ["Kırşehir"] = [39.15, 34.17], ["Kilis"] = [36.72, 37.12], ["Kütahya"] = [39.42, 29.98], ["Mardin"] = [37.31, 40.74],
        ["Muğla"] = [37.21, 28.36], ["Muş"] = [38.74, 41.49], ["Nevşehir"] = [38.62, 34.71], ["Niğde"] = [37.97, 34.68],
        ["Ordu"] = [40.98, 37.88], ["Osmaniye"] = [37.07, 36.25], ["Rize"] = [41.02, 40.52], ["Sakarya"] = [40.76, 30.40],
        ["Siirt"] = [37.93, 41.94], ["Sinop"] = [42.03, 35.15], ["Sivas"] = [39.75, 37.02], ["Şırnak"] = [37.52, 42.46],
        ["Tunceli"] = [39.11, 39.55], ["Van"] = [38.50, 43.38], ["Yalova"] = [40.65, 29.27], ["Yozgat"] = [39.82, 34.81],
        ["Zonguldak"] = [41.45, 31.79]
    };

    /// <summary>Tabloda il olmayan yerler: ilçe ve yurt dışı şehirleri.</summary>
    private static readonly string[] IlOlmayanlar = ["Gemlik", "Köln", "Ahmedabad", "Mundra"];

    /// <summary>Alfabetik 81 il; depo ekranlarındaki açılır liste bunu kullanır.</summary>
    public static readonly IReadOnlyList<string> Iller = Noktalar.Keys.Except(IlOlmayanlar)
        .Order(StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), false)).ToList();

    /// <summary>"Yumak İplik Bursa Deposu" gibi metinlerde geçen şehri bulur.</summary>
    public static double[]? Konum(string metin) => SehirBul(metin) is { } sehir ? Noktalar[sehir] : null;

    /// <summary>Metindeki şehrin düzgün yazılmış adı ("elazığ" → "Elazığ"); bulunamazsa null.</summary>
    public static string? SehirBul(string metin)
    {
        var sade = Sadelestir(metin);
        var kelimeler = sade.Split([' ', ',', '.', '-', '/', '(', ')', '\'', '’']);
        // Önce tam kelime aranır: "Van" gibi kısa adlar başka bir kelimenin içinde geçebilir
        foreach (var ad in Noktalar.Keys)
            if (kelimeler.Contains(Sadelestir(ad))) return ad;
        foreach (var ad in Noktalar.Keys)
            if (ad.Length >= 5 && sade.Contains(Sadelestir(ad))) return ad;
        return null;
    }

    /// <summary>Büyük/küçük harf ve Türkçe harf farkını kaldırır: "ELAZIĞ" ile "elazig" aynı sayılır.</summary>
    private static string Sadelestir(string metin) => metin.Trim().ToLower(new System.Globalization.CultureInfo("tr-TR"))
        .Replace('ı', 'i').Replace('ğ', 'g').Replace('ş', 's').Replace('ç', 'c').Replace('ö', 'o').Replace('ü', 'u').Replace('â', 'a');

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
                x.a!, x.b!, Ilerleme(x.s, DateTime.UtcNow), x.s.TahminiVaris.ToLocalTime().ToString("dd.MM HH:mm"),
                x.s.Yon == SevkiyatYonu.Gelen && x.s.TahminiVaris.ToLocalTime().Date == DateTime.Today, Ilerleme(x.s, DateTime.UtcNow) is > 0 and < 1))
            .ToList();
    }
}
