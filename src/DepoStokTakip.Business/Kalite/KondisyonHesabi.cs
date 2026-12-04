using System.Globalization;
using System.Text.RegularExpressions;
using DepoStokTakip.Entities.Urunler;

namespace DepoStokTakip.Business.Kalite;

/// <summary>Kondisyon sonucu: tartılan net ağırlık, ölçülen nem ve faturaya esas ticari ağırlık.</summary>
public sealed record KondisyonSonucu(decimal NetKg, decimal OlculenNem, decimal StandartNem, decimal TicariKg)
{
    public decimal Fark => TicariKg - NetKg;
    public string Ozet => $"Net {NetKg:N1} kg · ölçülen nem %{OlculenNem:0.0} · standart %{StandartNem:0.0} → ticari {TicariKg:N1} kg " +
                         (Fark < 0 ? $"({-Fark:N1} kg fazla nem: tedarikçiden düşülür)" : Fark > 0 ? $"(+{Fark:N1} kg, iplik kuru)" : "");
}

/// <summary>
/// İplik ticaretinde ağırlık, standart nem (commercial moisture regain) üzerinden hesaplanır:
/// ticari kg = net kg × (100 + standart nem) / (100 + ölçülen nem). Karışımda standart nem elyaf oranlarıyla ağırlıklandırılır.
/// </summary>
public static class KondisyonHesabi
{
    /// <summary>Ticari nem oranları (%), ISO 6741-4 / BISFA değerleri.</summary>
    public static readonly IReadOnlyDictionary<string, decimal> StandartNemler = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
    {
        ["pamuk"] = 8.5m, ["viskon"] = 13m, ["modal"] = 13m, ["lyocell"] = 13m, ["tencel"] = 13m, ["keten"] = 12m,
        ["yün"] = 17m, ["ipek"] = 11m, ["polyester"] = 0.4m, ["akrilik"] = 2m, ["poliamid"] = 5.75m, ["naylon"] = 5.75m,
        ["elastan"] = 1.3m, ["polipropilen"] = 0m
    };

    /// <summary>"%65 Polyester %35 Pamuk" gibi harman metninden ağırlıklı standart nem. Tanınmayan elyafta null.</summary>
    public static decimal? StandartNem(string harman)
    {
        var parcalar = Regex.Matches(harman, @"%\s*(\d+(?:[.,]\d+)?)\s*([A-Za-zÇĞİÖŞÜçğıöşü]+)");
        if (parcalar.Count == 0) return null;
        decimal toplamOran = 0, toplam = 0;
        foreach (Match p in parcalar)
        {
            var oran = decimal.Parse(p.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
            var elyaf = p.Groups[2].Value.ToLower(CultureInfo.GetCultureInfo("tr-TR"));
            if (!StandartNemler.TryGetValue(elyaf, out var nem)) return null;
            toplamOran += oran;
            toplam += oran * nem;
        }
        return toplamOran <= 0 ? null : Math.Round(toplam / toplamOran, 2);
    }

    public static KondisyonSonucu? Hesapla(IplikUrunu iplik, decimal netKg, decimal olculenNem)
    {
        if (netKg <= 0 || olculenNem is < 0 or > 40 || StandartNem(iplik.Harman) is not { } standart) return null;
        var ticari = Math.Round(netKg * (100 + standart) / (100 + olculenNem), 2);
        return new KondisyonSonucu(netKg, olculenNem, standart, ticari);
    }
}
