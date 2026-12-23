using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DepoStokTakip.Business.Siparisler;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.Business.Tahmin;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.Entities.Urunler;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Asistan;

/// <summary>Bir aracın çalışırken gördüğü bağlam: soru, sorudan tanınan iplik ve lot.</summary>
public sealed record AracBaglami(DepoDbContext Db, string Soru, IplikUrunu? Urun, string? Lot)
{
    internal static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public string Kucuk => Soru.ToLower(Tr);

    public static async Task<AracBaglami> OlusturAsync(DepoDbContext db, string soru, CancellationToken ct = default)
    {
        var iplikler = await db.Urunler.AsNoTracking().OfType<IplikUrunu>().Where(u => u.AktifMi).ToListAsync(ct);
        var lot = Regex.Match(soru, @"\bP\d{2}-\d+\b", RegexOptions.IgnoreCase);
        return new AracBaglami(db, soru, UrunBul(iplikler, soru.ToLower(Tr)), lot.Success ? lot.Value.ToUpperInvariant() : null);
    }

    /// <summary>Soruda geçen kod, numara (30/1), harman ve eğirme sözcüklerine en çok uyan iplik.</summary>
    private static IplikUrunu? UrunBul(List<IplikUrunu> iplikler, string s)
    {
        var soru = NiyetModeli.Sadelestir(s);
        var sorudakiler = soru.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var adlar = iplikler.ToDictionary(u => u.Id, u => NiyetModeli.Sadelestir(u.Ad).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(k => k.Length > 3).ToHashSet());
        // Yalnız bir iki iplikte geçen sözcük ("siyah", "elastan") tek başına ayırt edicidir
        var yaygin = adlar.Values.SelectMany(k => k).GroupBy(k => k).ToDictionary(g => g.Key, g => g.Count());
        bool Geciyor(string kelime) => sorudakiler.Any(x => x.StartsWith(kelime));
        return iplikler.Select(u => (u, puan:
                (s.Contains(u.Sku.ToLower(Tr)) || s.Contains(u.Barkod) ? 100 : 0)
                // "40" numaralı denye iplik, "40/1" veya "40 kg" ile karışmasın
                + (u.Numara.Contains('/') ? Regex.IsMatch(s, $@"(?<![\d/]){Regex.Escape(u.Numara)}(?![\d/])") ? 10 : 0
                    : Regex.IsMatch(s, $@"(?<![\d/]){Regex.Escape(u.Numara)}\s*(denye|den|dtex)") ? 10 : 0)
                + adlar[u.Id].Where(Geciyor).Sum(k => yaygin[k] <= 2 ? 10 : 1)))
            .Where(x => x.puan >= 10).OrderByDescending(x => x.puan)
            // Eşitlikte adında sorulmayan sözcük az olan: "30/1 penye" deyince "penye siyah" değil sade penye
            .ThenBy(x => adlar[x.u.Id].Count(k => !Geciyor(k))).Select(x => x.u).FirstOrDefault();
    }
}

/// <summary>
/// Asistanın kullanabildiği araç fonksiyonu. Araçlar yalnızca okur; model veritabanına SQL yazamaz,
/// sadece bu fonksiyonları adlarıyla çağırabilir.
/// </summary>
public interface IAsistanAraci
{
    /// <summary>Makine adı (Gemini fonksiyon adı): yalnız a-z, 0-9 ve alt çizgi.</summary>
    string Kod { get; }
    string Aciklama { get; }
    bool Uyar(AracBaglami b);
    /// <summary>Yerel dil modelinin öğrendiği örnek sorular.</summary>
    IReadOnlyList<string> Ornekler { get; }
    /// <summary>Cevabın devamının görülebileceği ekranın anahtarı (yoksa null).</summary>
    string? EkranBul(AracBaglami b);
    Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default);
}

/// <summary>Ortak davranış: anahtar sözcüklerden soruyu tanıma. Alt sınıflar yalnızca sözcükleri ve işi tanımlar.</summary>
public abstract class AsistanAraci : IAsistanAraci
{
    public abstract string Kod { get; }
    public abstract string Aciklama { get; }
    /// <summary>Soruda geçerse aracı öne çıkaran sözcükler (isteğe bağlı).</summary>
    protected virtual string[] Sozcukler => [];
    public virtual IReadOnlyList<string> Ornekler => [];
    public virtual string? Ekran => null;
    public virtual string? EkranBul(AracBaglami b) => Ekran;

    public virtual bool Uyar(AracBaglami b) => Sozcukler.Any(b.Kucuk.Contains);
    public abstract Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default);

    protected static Task<List<UrunTahmini>> TahminlerAsync(DepoDbContext db, CancellationToken ct) =>
        new TahminServisi(db, new HareketliOrtalamaModeli()).HesaplaAsync(ct: ct);
}

public class LotTakibiAraci : AsistanAraci
{
    public override string Kod => "lot_takibi";
    public override string? Ekran => "lot";
    public override IReadOnlyList<string> Ornekler => ["lot nerede", "bu lot kime gitti", "lot takibi", "lotu izle", "lotun geçmişi", "parti nerede"];
    public override string Aciklama => "Bir lotun (ör. P26-0101) depodaki yerini, karantina miktarını, sevk edildiği müşterileri ve ikame lotları verir.";
    protected override string[] Sozcukler => [];
    public override bool Uyar(AracBaglami b) => b.Lot is not null;

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        if (b.Lot is null) return "Lot numarası verilmedi (örnek: P26-0101).";
        var db = b.Db;
        var urunId = await db.StokHareketleri.Where(h => h.LotNo == b.Lot).Select(h => (int?)h.UrunId).FirstOrDefaultAsync(ct);
        if (urunId is null) return $"{b.Lot} numaralı lot kayıtlarda yok.";
        var a = (await new KaliteServisi(db, new StokHareketServisi(db)).LotAnaliziAsync(urunId.Value, b.Lot, ct))!;
        var y = new StringBuilder($"{b.Lot} · {a.UrunAdi}\n");
        y.AppendLine($"• Depoda serbest: {a.Serbest:N0} kg" + (a.Serbest > 0 ? " (gözler: " + string.Join(", ", a.Yerler.Where(x => !x.Karantinada).Select(x => x.GozKodu)) + ")" : ""));
        if (a.Karantinada > 0) y.AppendLine($"• Karantinada: {a.Karantinada:N0} kg");
        y.AppendLine(a.Sevkler.Count == 0 ? "• Bu lottan sevkiyat yapılmamış."
            : "• Sevk edilen: " + string.Join(", ", a.Sevkler.Select(x => $"{x.Musteri} {x.Miktar:N0} kg")));
        y.AppendLine(a.TemizLotlar.Count == 0 ? "• İkame için başka lot yok: tedarikçiden acil değişim isteyin."
            : "• İkame lot: " + string.Join(", ", a.TemizLotlar.Take(3).Select(l => $"{l.LotNo} ({l.Miktar:N0} kg)")));
        if (a.Serbest > 0) y.Append("Öneri: El terminalinden bu lotu karantinaya alın.");
        return y.ToString().TrimEnd();
    }
}

public class BozukIplikAraci : AsistanAraci
{
    public override string Kod => "bozuk_iplik_yonergesi";
    public override string? Ekran => "depo";
    public override IReadOnlyList<string> Ornekler => ["iplik bozuk çıkarsa ne yapmalıyım", "hatalı iplik geldi", "abraj çıktı", "ton farkı var", "kalite sorunu", "iplik lekeli", "iplik kopuyor", "iplik nemli geldi", "müşteri kaliteden şikayet etti"];
    public override string Aciklama => "Hatalı/bozuk iplik (abraj, ton farkı, nem, kopuş) çıktığında izlenecek adımlar ve ipliğin lotları.";
    protected override string[] Sozcukler => ["bozuk", "hatalı", "abraj", "ton fark", "kalite", "leke", "kopuş", "nemli", "ıslak"];

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var y = new StringBuilder("Bozuk / hatalı iplik çıkarsa izlenecek yol:\n" +
            "1. Lotu hemen karantinaya alın (El terminali → Karantinaya al).\n" +
            "2. Aynı lottan sevk edilen müşterileri bulup örme/dokumayı durdurmalarını isteyin.\n" +
            "3. Numune alıp laboratuvarda numara, büküm, mukavemet, nem ve renk kontrolü yaptırın.\n" +
            "4. Tutanak ve fotoğrafla tedarikçiye reklamasyon açın.\n" +
            "5. Müşteriye tek ve temiz bir lottan ikame mal gönderin; lotları karıştırmayın.");
        if (b.Urun is { } urun)
        {
            var lotlar = await b.Db.StokKayitlari.Where(k => k.UrunId == urun.Id && k.Miktar > 0)
                .GroupBy(k => k.LotNo).Select(g => new { g.Key, Kg = g.Sum(k => k.Miktar) }).ToListAsync(ct);
            y.Append($"\n\n{urun.Ad} lotları: " + (lotlar.Count == 0 ? "stok yok." : string.Join(", ", lotlar.Select(l => $"{l.Key} ({l.Kg:N0} kg)"))));
        }
        y.Append("\n\nLot numarasını yazarsanız (örnek: P26-0101) o lotun nerede olduğunu ve kime gittiğini çıkarırım.");
        return y.ToString();
    }
}

/// <summary>Son 30 günde en çok çıkan iplikler (hareket özeti).</summary>
public class EnCokCikanlarAraci : AsistanAraci
{
    public override string Kod => "en_cok_cikanlar";
    public override string? Ekran => "rapor";
    public override IReadOnlyList<string> Ornekler => ["en çok çıkan iplikler", "en çok satan ürün", "geçen ay en çok ne çıktı", "en fazla sevk edilen iplik", "en hareketli iplikler", "en popüler iplik"];
    public override string Aciklama => "Son 30 günde depodan en çok çıkan 5 ipliği kg ve çıkış sayısıyla listeler.";
    protected override string[] Sozcukler => ["en çok", "çok çıkan", "çok satan", "en fazla", "hareket özeti", "geçen ay"];

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var baslangic = DateTime.UtcNow.AddDays(-30);
        var adet = Regex.Match(b.Kucuk, @"(?<![\d/])(\d{1,2})\s*(iplik|ürün|çeşit)|(ilk|çıkan|satan)\s+(\d{1,2})(?![\d/])") is { Success: true } m
            ? Math.Clamp(int.Parse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[4].Value), 1, 20) : 5;
        var ozet = await b.Db.StokHareketleri.AsNoTracking().OfType<CikisHareketi>().Where(h => h.Tarih >= baslangic)
            .GroupBy(h => h.UrunId).Select(g => new { UrunId = g.Key, Kg = g.Sum(h => h.Miktar), Adet = g.Count() })
            .OrderByDescending(x => x.Kg).Take(adet).ToListAsync(ct);
        if (ozet.Count == 0) return "Son 30 günde çıkış hareketi yok.";
        var idler = ozet.Select(x => x.UrunId).ToList();
        var adlar = await b.Db.Urunler.AsNoTracking().Where(u => idler.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Ad, ct);
        return "Son 30 günde en çok çıkan iplikler:\n" + string.Join("\n", ozet.Select((x, i) =>
            $"{i + 1}. {adlar.GetValueOrDefault(x.UrunId, "?")}: {x.Kg:N0} kg ({x.Adet} çıkış)"));
    }
}

/// <summary>Koridor bazında ağırlık doluluğu (kg / göz taşıma sınırı).</summary>
public class KoridorDolulukAraci : AsistanAraci
{
    public override string Kod => "koridor_dolulugu";
    public override string? Ekran => "depo3b";
    public override IReadOnlyList<string> Ornekler => ["koridor doluluğu", "depo ne kadar dolu", "boş göz var mı", "boş yer var mı", "kaç göz boş", "A koridoru dolu mu", "depo kapasitesi", "yer kaldı mı"];
    public override string Aciklama => "Aktif depodaki koridorların doluluk yüzdesini ve boş göz sayısını verir; soruda koridor harfi varsa yalnız onu.";
    protected override string[] Sozcukler => ["koridor", "doluluk", "ne kadar dolu", "boş göz", "boş yer", "kapasite"];

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var gozler = await b.Db.Gozler.AsNoTracking().Where(g => g.Raf!.Bolge!.Tip != BolgeTipi.Iade)
            .Select(g => new { g.Id, g.Raf!.Koridor, g.MaxAgirlikKg }).ToListAsync(ct);
        if (gozler.Count == 0) return "Bu depoda göz tanımlı değil.";
        var stok = await b.Db.StokKayitlari.AsNoTracking().Where(k => k.Miktar > 0)
            .GroupBy(k => k.GozId).Select(g => new { GozId = g.Key, Kg = g.Sum(k => k.Miktar) }).ToDictionaryAsync(x => x.GozId, x => x.Kg, ct);

        var koridorlar = gozler.GroupBy(g => g.Koridor).OrderBy(g => g.Key).Select(g => new
        {
            Koridor = g.Key,
            Yuzde = g.Sum(x => x.MaxAgirlikKg) <= 0 ? 0 : Math.Min(100, 100 * g.Sum(x => stok.GetValueOrDefault(x.Id)) / g.Sum(x => x.MaxAgirlikKg)),
            Bos = g.Count(x => !stok.ContainsKey(x.Id)),
            Toplam = g.Count()
        }).ToList();

        var harf = Regex.Match(b.Soru, @"\b([A-ZÇĞİÖŞÜ])\s*koridor", RegexOptions.IgnoreCase);
        var secili = harf.Success ? koridorlar.Where(k => k.Koridor.Equals(harf.Groups[1].Value, StringComparison.OrdinalIgnoreCase)).ToList() : koridorlar;
        if (secili.Count == 0) return $"{harf.Groups[1].Value.ToUpperInvariant()} koridoru bu depoda yok. Koridorlar: {string.Join(", ", koridorlar.Select(k => k.Koridor))}.";
        return "Koridor doluluğu (ağırlığa göre):\n" + string.Join("\n", secili.Select(k =>
            $"• {k.Koridor} koridoru: %{k.Yuzde:N0} dolu, {k.Bos}/{k.Toplam} göz boş"));
    }
}

/// <summary>Çok çıkan iplik üst katta ya da arkadaysa alt kattaki öndeki boş göze alınmasını önerir.</summary>
public class YerlesimOnerisiAraci : AsistanAraci
{
    public override string Kod => "yerlesim_onerisi";
    public override string? Ekran => "depo";
    public override IReadOnlyList<string> Ornekler => ["yerleşim önerisi", "yerleşimi nasıl iyileştiririz", "çok çıkanları kapıya yakın alalım", "depoyu daha verimli yapalım", "hangi iplikleri taşıyalım"];
    public override string Aciklama => "Çok çıkan iplikleri sevkiyata yakın, alt kattaki boş gözlere taşıma önerileri üretir.";
    protected override string[] Sozcukler => ["yerleşim", "yerleştirme", "kapıya", "yakın göz", "iyileştir", "verimli", "taşıyalım"];

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var db = b.Db;
        var baslangic = DateTime.UtcNow.AddDays(-60);
        var hizli = await db.StokHareketleri.AsNoTracking().OfType<CikisHareketi>().Where(h => h.Tarih >= baslangic)
            .GroupBy(h => h.UrunId).Select(g => new { UrunId = g.Key, Kg = g.Sum(h => h.Miktar) })
            .OrderByDescending(x => x.Kg).Take(8).ToListAsync(ct);
        if (hizli.Count == 0) return "Son 60 günde çıkış yok; yerleşim önerisi için hareket verisi gerekli.";

        var gozler = await db.Gozler.AsNoTracking().Where(g => !g.Kilitli && g.Raf!.Bolge!.Tip == BolgeTipi.Normal)
            .Select(g => new { g.Id, g.Kod, g.Kat, g.Raf!.RafNo, g.Raf.Koridor, DepoId = g.Raf.Bolge!.DepoBinasiId }).ToListAsync(ct);
        var doluGozler = (await db.StokKayitlari.AsNoTracking().Where(k => k.Miktar > 0).Select(k => k.GozId).Distinct().ToListAsync(ct)).ToHashSet();
        // Hedef her zaman aynı depodaki boş, alt kat ve öndeki göz
        var bosOnde = gozler.Where(g => !doluGozler.Contains(g.Id) && g.Kat == 1).GroupBy(g => g.DepoId)
            .ToDictionary(g => g.Key, g => new Queue<string>(g.OrderBy(x => x.RafNo).ThenBy(x => x.Koridor).Select(x => x.Kod)));
        var kodlar = gozler.ToDictionary(g => g.Id);
        var ortaRaf = gozler.Count == 0 ? 0 : gozler.Select(g => g.RafNo).OrderBy(r => r).ElementAt(gozler.Count / 2);

        var idler = hizli.Select(x => x.UrunId).ToList();
        var adlar = await db.Urunler.AsNoTracking().Where(u => idler.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Ad, ct);
        var yerler = await db.StokKayitlari.AsNoTracking().Where(k => idler.Contains(k.UrunId) && k.Miktar > 0)
            .Select(k => new { k.UrunId, k.GozId, k.Miktar }).ToListAsync(ct);

        var y = new StringBuilder();
        foreach (var h in hizli)
        {
            var yer = yerler.Where(x => x.UrunId == h.UrunId && kodlar.ContainsKey(x.GozId)).OrderByDescending(x => x.Miktar).FirstOrDefault();
            if (yer is null) continue;
            var goz = kodlar[yer.GozId];
            if (goz.Kat == 1 && goz.RafNo <= ortaRaf) continue; // zaten iyi yerde
            if (!bosOnde.TryGetValue(goz.DepoId, out var kuyruk) || !kuyruk.TryDequeue(out var hedef)) continue;
            y.AppendLine($"• {adlar.GetValueOrDefault(h.UrunId)} ({h.Kg:N0} kg/60 gün): {goz.Kod} → {hedef}" +
                         (goz.Kat > 1 ? " (alt kat, forklift gerekmez)" : " (sevkiyata daha yakın)"));
        }
        return y.Length == 0 ? "Çok çıkan iplikler zaten alt katta ve öndeki gözlerde; taşıma önerim yok."
            : "Yerleşim önerileri (Depo işlemleri → Depo içi transfer ile uygulanır):\n" + y.ToString().TrimEnd();
    }
}

public class StokRiskiAraci : AsistanAraci
{
    public override string Kod => "stok_riski";
    public override string? Ekran => "tahmin";
    public override IReadOnlyList<string> Ornekler => ["hangi iplikler bitmek üzere", "ne zaman biter", "kritik stok", "stok tükeniyor mu", "azalan iplikler", "kaç gün yeter", "stok ne zaman tükenir", "minimumun altındaki ürünler", "ne kadar süre idare eder"];
    public override string Aciklama => "Kritik/bitmek üzere olan iplikleri ve satın alma önerisini verir; iplik belirtilirse o ipliğin tükenme senaryosunu, etkilenen siparişleri ve muadilleri.";
    protected override string[] Sozcukler => ["bit", "tüken", "kritik", "azal", "kalmad", "sipariş ver", "satın al"];

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var db = b.Db;
        var tahminler = await TahminlerAsync(db, ct);
        var y = new StringBuilder();
        if (b.Urun is not { } urun)
        {
            var riskli = tahminler.Where(t => t.Stok < t.MinStok || t.KalanGun <= 15).Take(6).ToList();
            if (riskli.Count == 0) return "Şu an minimum altında veya 15 gün içinde bitecek iplik görünmüyor.";
            y.AppendLine("Risk altındaki iplikler:");
            foreach (var t in riskli)
                y.AppendLine($"• {t.UrunAdi}: {t.Stok:N0} kg" + (t.KalanGun is { } g ? $", yaklaşık {g} gün yeter" : "") +
                             (t.OnerilenMiktar > 0 ? $" → {t.OnerilenMiktar:N0} kg sipariş önerilir" : t.Yoldaki > 0 ? $" → {t.Yoldaki:N0} kg yolda" : ""));
            return y.ToString().TrimEnd();
        }

        var tahmin = tahminler.First(t => t.UrunId == urun.Id);
        y.AppendLine($"{urun.Ad} için senaryo:");
        y.AppendLine($"• Eldeki stok {tahmin.Stok:N0} kg ({urun.BobinSayisi(tahmin.Stok):N0} bobin), günlük tüketim {tahmin.GunlukTuketim:N0} kg.");
        y.AppendLine(tahmin.KalanGun is { } k ? $"• Yeni mal gelmezse yaklaşık {k} gün sonra ({tahmin.TukenmeTarihi:dd.MM.yyyy}) biter." : "• Son 30 günde çıkış yok.");
        y.AppendLine(tahmin.Yoldaki > 0 ? $"• Yolda {tahmin.Yoldaki:N0} kg var, varış {tahmin.YoldakiVaris:dd.MM.yyyy}." : "• Yolda mal yok.");
        if (tahmin.KalanGun is { } kg && kg < tahmin.TedarikSuresiGun)
            y.AppendLine($"• UYARI: tedarik süresi {tahmin.TedarikSuresiGun} gün; bugün sipariş verilse bile stok boşluğu oluşur.");
        if (tahmin.OnerilenMiktar > 0) y.AppendLine($"• Öneri: {tahmin.OnerilenMiktar:N0} kg satın alma siparişi açın.");

        var siparisler = await new SatisSiparisServisi(db, new StokHareketServisi(db)).AcikSiparislerAsync(ct);
        var etkilenen = siparisler.Where(o => o.Kalemler.Any(x => x.UrunId == urun.Id && x.KalanMiktar > 0)).ToList();
        if (etkilenen.Count > 0)
            y.AppendLine("• Etkilenen açık siparişler: " + string.Join(", ", etkilenen.Select(o => $"{o.SiparisNo} ({o.Cari?.Unvan})")));

        var muadil = (await db.Urunler.AsNoTracking().OfType<IplikUrunu>()
                .Where(u => u.Id != urun.Id && u.KategoriId == urun.KategoriId && u.NumaraSistemi == urun.NumaraSistemi).ToListAsync(ct))
            .Where(u => u.Numara == urun.Numara || u.Harman == urun.Harman).Take(3).ToList();
        if (muadil.Count > 0)
            y.AppendLine("• Müşteri onayıyla düşünülebilecek yakın iplikler: " +
                         string.Join(", ", muadil.Select(m => $"{m.Ad} ({tahminler.First(t => t.UrunId == m.Id).Stok:N0} kg)")));
        return y.ToString().TrimEnd();
    }
}

public class SevkiyatAraci : AsistanAraci
{
    public override string Kod => "acik_sevkiyatlar";
    public override string? Ekran => "sevkiyat";
    public override IReadOnlyList<string> Ornekler => ["geciken sevkiyat var mı", "yoldaki araçlar", "gemi nerede", "tır ne zaman gelir", "gümrükteki mal", "açık sevkiyatlar", "mal ne zaman varır", "yolda ne var"];
    public override string Aciklama => "Yoldaki/açık sevkiyatları durum ve tahmini varış zamanıyla listeler.";
    protected override string[] Sozcukler => ["gecik", "sevkiyat", "yolda", "gemi", "tır", "uçak", "gümrük"];

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var acik = await b.Db.Sevkiyatlar.AsNoTracking().Include(x => x.Cari)
            .Where(x => x.Durum != SevkiyatDurumu.Tamamlandi && x.Durum != SevkiyatDurumu.Iptal)
            .OrderBy(x => x.TahminiVaris).ToListAsync(ct);
        if (acik.Count == 0) return "Açık sevkiyat yok.";
        return "Açık sevkiyatlar:\n" + string.Join("\n", acik.Select(x =>
            $"• {x.SevkiyatNo} {x.Cari?.Unvan}: {Lojistik.SevkiyatDurumAdi.Bul(x.Durum)}, tahmini varış {x.TahminiVaris.ToLocalTime():dd.MM HH:mm}"));
    }
}

public class SiparisDurumuAraci : AsistanAraci
{
    public override string Kod => "acik_siparisler";
    public override string? Ekran => "cikis";
    public override IReadOnlyList<string> Ornekler => ["açık siparişler", "siparişleri karşılayabiliyor muyuz", "bekleyen müşteri siparişleri", "toplanacak siparişler", "hangi siparişler bekliyor", "müşteri siparişi durumu"];
    public override string Aciklama => "Açık satış siparişlerini ve stoktan (tek lottan) karşılanıp karşılanamayacağını verir.";
    protected override string[] Sozcukler => ["sipariş", "toplama", "müşteri"];

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var servis = new SatisSiparisServisi(b.Db, new StokHareketServisi(b.Db));
        var siparisler = await servis.AcikSiparislerAsync(ct);
        if (siparisler.Count == 0) return "Açık satış siparişi yok.";
        var y = new StringBuilder("Açık siparişler:\n");
        foreach (var o in siparisler.Take(15))
        {
            var plan = await servis.ToplamaListesiAsync(o.Id, ct);
            var durum = !plan.Basarili ? plan.Mesaj
                : plan.Veri!.Eksikler.Count > 0 ? "stok yetersiz"
                : plan.Veri.Uyarilar.Count > 0 ? "karşılanır ama lot karışacak" : "tek lottan karşılanır";
            y.AppendLine($"• {o.SiparisNo} {o.Cari?.Unvan}: {durum}");
        }
        if (siparisler.Count > 15) y.AppendLine($"… ve {siparisler.Count - 15} sipariş daha.");
        return y.ToString().TrimEnd();
    }
}

/// <summary>"X nerede?" — ipliğin stoğu ve gözleri (asistan ekranı bunu 3D'de gösterebilir).</summary>
public class UrunKonumuAraci : AsistanAraci
{
    public override string Kod => "iplik_stok_ve_konum";
    public override string? Ekran => "stok";
    public override IReadOnlyList<string> Ornekler => ["iplik nerede", "bu iplik hangi gözde", "iplikten ne kadar var", "iplikten kaç kilo var", "iplik stokta var mı", "kaç bobin var", "ürün nerede duruyor", "hangi rafta"];
    public override string Aciklama => "Bir ipliğin özelliklerini, toplam stoğunu (kg/bobin) ve bulunduğu gözleri lotlarıyla verir.";
    protected override string[] Sozcukler => [];
    public override bool Uyar(AracBaglami b) => b.Urun is not null;

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        if (b.Urun is not { } u) return "Hangi iplik? Kodunu veya numarasını (ör. Ne 30/1 penye) yazın.";
        var yerler = await b.Db.StokKayitlari.Where(k => k.UrunId == u.Id && k.Miktar > 0)
            .Select(k => new { k.Goz!.Kod, k.LotNo, k.Miktar }).ToListAsync(ct);
        var toplam = yerler.Sum(x => x.Miktar);
        return $"{u.Ad}\n{u.Ozet}\nStok: {toplam:N0} kg · {u.BobinSayisi(toplam):N0} bobin · minimum {u.MinStok:N0} kg\n" +
               string.Join("\n", yerler.OrderByDescending(x => x.Miktar).Take(8).Select(x => $"• {x.Kod}  lot {x.LotNo}  {x.Miktar:N0} kg"));
    }
}
