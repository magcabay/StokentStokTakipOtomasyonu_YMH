using System.Globalization;
using System.Text;

namespace DepoStokTakip.Business.Asistan;

public readonly record struct NiyetTahmini(string Kod, double Benzerlik);

/// <summary>
/// İnternetsiz çalışan küçük dil modeli: her niyetin örnek cümlelerini üç harflik parçalara (trigram) ayırıp
/// TF-IDF ile ağırlıklandırır; soruyu en çok benzediği örneğin niyetine atar (kosinüs benzerliği).
/// Parçalar harf düzeyinde olduğu için ekler ("stoğu / stokta") ve küçük yazım hataları sonucu bozmaz.
/// </summary>
public class NiyetModeli
{
    private readonly Dictionary<string, double> _idf = new();
    private readonly List<(string Kod, Dictionary<string, double> Vektor)> _ornekler = new();
    private readonly HashSet<string> _kelimeler;

    /// <summary>Her konuda geçebilen soru ve zaman sözcükleri; konuyu tek başına belirlemezler.</summary>
    private static readonly HashSet<string> Genel = ["ne", "neler", "nedir", "nasil", "nerede", "hangi", "hangisi", "kac", "kim", "kime", "neden", "var", "yok", "mi", "mu",
        "bugun", "yarin", "dun", "simdi", "olacak", "oldu", "olur", "bir", "bu", "su", "o", "ve", "ile", "icin", "kadar", "zaman", "cok", "en", "acaba", "bana", "lutfen"];

    public NiyetModeli(IReadOnlyCollection<(string Kod, string Ornek)> ornekler)
    {
        var liste = ornekler.Select(o => (o.Kod, Parcalar: Parcala(o.Ornek))).Where(o => o.Parcalar.Count > 0).ToList();
        foreach (var g in liste.SelectMany(o => o.Parcalar.Keys).GroupBy(p => p))
            _idf[g.Key] = Math.Log((1.0 + liste.Count) / (1 + g.Count())) + 1;
        _kelimeler = ornekler.SelectMany(o => Kelimeler(o.Ornek)).Where(k => !Genel.Contains(k)).Select(Kok).ToHashSet();
        foreach (var (kod, parcalar) in liste) _ornekler.Add((kod, Agirlikla(parcalar)));
    }

    /// <summary>Niyetler benzerliğe göre sıralı; her niyet en iyi örneğiyle temsil edilir (0–1).</summary>
    public List<NiyetTahmini> Tahmin(string soru)
    {
        var v = Agirlikla(Parcala(soru));
        return _ornekler.GroupBy(o => o.Kod).Select(g => new NiyetTahmini(g.Key, g.Max(o => Carp(v, o.Vektor))))
            .OrderByDescending(t => t.Benzerlik).ToList();
    }

    /// <summary>
    /// Soruda depo konusundan tanıdık en az bir sözcük var mı? "Hava yarın nasıl olacak" gibi yalnız kalıbı benzeyen sorular elenir.
    /// Tümü genel sözcüklerden oluşan kısa sorularda ("ne var?") karar benzerliğe kalır.
    /// </summary>
    public bool Tanidik(string soru)
    {
        var konu = Kelimeler(soru).Where(k => !Genel.Contains(k)).ToList();
        return konu.Count == 0 || konu.Any(k => _kelimeler.Contains(Kok(k)));
    }

    private static string[] Kelimeler(string metin) => Sadelestir(metin).Split(' ', StringSplitOptions.RemoveEmptyEntries);
    /// <summary>Türkçe sondan eklemeli olduğu için ilk dört harf çoğu zaman kökü verir.</summary>
    private static string Kok(string kelime) => kelime.Length <= 4 ? kelime : kelime[..4];

    /// <summary>Türkçe küçük harf + Türkçe karakterlerin sade hali: "ŞİŞLİ" ve "sisli" aynı görünür.</summary>
    public static string Sadelestir(string metin)
    {
        var sb = new StringBuilder(metin.Length);
        foreach (var c in metin.ToLower(CultureInfo.GetCultureInfo("tr-TR")))
            sb.Append(c switch { 'ç' => 'c', 'ğ' => 'g', 'ı' => 'i', 'ö' => 'o', 'ş' => 's', 'ü' => 'u', 'â' => 'a', 'î' => 'i', 'û' => 'u',
                _ => char.IsLetterOrDigit(c) || c is '/' or '%' ? c : ' ' });
        return sb.ToString();
    }

    private static Dictionary<string, double> Parcala(string metin)
    {
        var p = new Dictionary<string, double>();
        foreach (var kelime in Sadelestir(metin).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var k = $"^{kelime}$";
            if (k.Length <= 3) { p[k] = p.GetValueOrDefault(k) + 1; continue; }
            for (var i = 0; i + 3 <= k.Length; i++) { var u = k.Substring(i, 3); p[u] = p.GetValueOrDefault(u) + 1; }
        }
        return p;
    }

    private Dictionary<string, double> Agirlikla(Dictionary<string, double> parcalar)
    {
        // Hiçbir örnekte geçmeyen parça da vektörün boyunu uzatır: alakasız sorunun benzerliği düşük kalır
        var bilinmeyen = Math.Log(1.0 + Math.Max(1, _ornekler.Count)) + 1;
        var v = parcalar.ToDictionary(p => p.Key, p => (1 + Math.Log(p.Value)) * _idf.GetValueOrDefault(p.Key, bilinmeyen));
        var boy = Math.Sqrt(v.Values.Sum(x => x * x));
        return boy == 0 ? v : v.ToDictionary(p => p.Key, p => p.Value / boy);
    }

    private static double Carp(Dictionary<string, double> a, Dictionary<string, double> b) =>
        a.Sum(p => b.TryGetValue(p.Key, out var y) ? p.Value * y : 0);
}
