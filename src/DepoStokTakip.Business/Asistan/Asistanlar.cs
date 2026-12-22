using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Urunler;

namespace DepoStokTakip.Business.Asistan;

/// <summary>Asistanın cevabı: metin, devamı için açılabilecek ekran ve sorulabilecek sonraki sorular.</summary>
public record AsistanCevabi(string Metin, string? Ekran = null, IReadOnlyList<string>? Oneriler = null);

/// <summary>Asistan stratejisi: cevabı kimin ürettiği (yerel model veya Gemini) ekrandan bağımsızdır.</summary>
public interface IAsistan
{
    string Ad { get; }
    Task<string> CevaplaAsync(string soru, CancellationToken ct = default);
    /// <summary>Ekran önerisiyle birlikte cevap; bunu üretemeyen asistan yalnız metin verir.</summary>
    async Task<AsistanCevabi> YanitlaAsync(string soru, CancellationToken ct = default) => new(await CevaplaAsync(soru, ct));
}

/// <summary>Bir sohbet boyunca hatırlananlar: "peki o nerede?" sorusu son konuşulan iplik veya lotla tamamlanır.</summary>
public class SohbetHafizasi
{
    public IplikUrunu? SonUrun { get; private set; }
    public string? SonLot { get; private set; }
    /// <summary>"Peki ya X?" gibi yalnız ipliği değişen soruda önceki soru türü sürer.</summary>
    public string? SonArac { get; private set; }

    internal void Kaydet(AracBaglami b, string arac)
    {
        if (b.Lot is not null) { SonLot = b.Lot; SonUrun = b.Urun; }
        else if (b.Urun is not null) { SonUrun = b.Urun; SonLot = null; }
        SonArac = arac;
    }
}

/// <summary>
/// İnternet gerektirmez: soruyu yerel niyet modeliyle (<see cref="NiyetModeli"/>) bir araca eşler, aracı depo verisi üzerinde çalıştırır.
/// Lot numarası her şeyden önce gelir; model emin değilse tahmin yürütmek yerine yakın soruları önerir.
/// </summary>
public class YerelAsistan(DepoDbContext db, SohbetHafizasi? hafiza = null) : IAsistan
{
    /// <summary>Bu benzerliğin altında soru anlaşılmamış sayılır.</summary>
    private const double Esik = 0.34;
    private const double SozcukKatkisi = 0.2;
    private const string IplikKonumu = "iplik_stok_ve_konum";

    public static IReadOnlyList<IAsistanAraci> Araclar { get; } =
    [
        new LotTakibiAraci(), new RehberAraci(), new BozukIplikAraci(), new EnCokCikanlarAraci(), new KoridorDolulukAraci(),
        new YerlesimOnerisiAraci(), new SatinAlmaAraci(), new StokRiskiAraci(), new SevkiyatAraci(), new SiparisDurumuAraci(), new UrunKonumuAraci(),
        new GenelDurumAraci(), new ToplamStokAraci(), new DonemHareketAraci(), new UyariAraci(), new StokYasiAraci(), new RampaAraci(),
        new SayimAraci(), new SelamAraci()
    ];

    private static readonly NiyetModeli Model = new(Araclar.SelectMany(a => a.Ornekler.Select(o => (a.Kod, o))).ToList());

    private static readonly string[] Devam = ["Bugün durum ne?", "Hangi iplikler bitmek üzere?", "Açık siparişleri karşılayabiliyor muyuz?"];

    public DepoDbContext Db => db;
    public string Ad => "Yerel asistan";

    public async Task<string> CevaplaAsync(string soru, CancellationToken ct = default) => (await YanitlaAsync(soru, ct)).Metin;

    public async Task<AsistanCevabi> YanitlaAsync(string soru, CancellationToken ct = default)
    {
        var baglam = Tamamla(await AracBaglami.OlusturAsync(db, soru, ct));
        var (arac, yakinlar) = AracSec(baglam);
        if (arac is null)
            return new AsistanCevabi("Bunu tam anlayamadım. Depo verisi ve programın kullanımı hakkında sorabilirsiniz; aşağıdakilerden birini mi demek istediniz?",
                Oneriler: yakinlar.Select(k => Araclar.First(a => a.Kod == k).Ornekler[0]).Select(Cumle).ToList());

        var cevap = await arac.CalistirAsync(baglam, ct);
        hafiza?.Kaydet(baglam, arac.Kod);
        return new AsistanCevabi(cevap, arac.EkranBul(baglam), SonrakiSorular(arac.Kod, baglam));
    }

    /// <summary>Soruda iplik/lot yoksa ve "peki, o, bunun" gibi bir gönderme varsa hafızadaki konu kullanılır.</summary>
    private AracBaglami Tamamla(AracBaglami b)
    {
        if (hafiza is null || b.Urun is not null || b.Lot is not null) return b;
        var gonderme = NiyetModeli.Sadelestir(b.Soru).Split(' ').Any(k => k is "peki" or "o" or "onu" or "onun" or "ondan" or "bu" or "bunu" or "bunun" or "bundan" or "ayni");
        // "bu ay", "bu hafta" konuya değil zamana gönderir
        var zaman = System.Text.RegularExpressions.Regex.IsMatch(NiyetModeli.Sadelestir(b.Soru), @"\bbu (ay|hafta|gun|yil)");
        return gonderme && !zaman ? b with { Urun = hafiza.SonUrun, Lot = hafiza.SonLot } : b;
    }

    private (IAsistanAraci? Arac, List<string> Yakinlar) AracSec(AracBaglami b)
    {
        if (b.Lot is not null) return (Araclar[0], []);
        // İpliğin adı soru türünü gölgelemesin diye benzerlik, ad çıkarılmış cümleyle ölçülür
        var metin = b.Soru;
        if (b.Urun is { } u)
        {
            var ad = NiyetModeli.Sadelestir($"{u.Ad} {u.Sku}").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            metin = string.Join(' ', NiyetModeli.Sadelestir(b.Soru).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(k => !ad.Any(k.StartsWith)));
            if (metin.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(k => k is "peki" or "ya" or "iplik" or "ipligi"))
                return (Araclar.First(a => a.Kod == (hafiza?.SonArac is "stok_riski" or "donem_hareketleri" ? hafiza.SonArac : IplikKonumu)), []);
        }
        var puanlar = Model.Tahmin(metin).Select(t => (Arac: Araclar.First(a => a.Kod == t.Kod), t.Benzerlik))
            .Select(x => (x.Arac, x.Benzerlik, Puan: x.Benzerlik + (x.Arac.Kod != IplikKonumu && x.Arac.Uyar(b) ? SozcukKatkisi : 0)))
            // İplik sorulmadan konum aracı cevap veremez
            .Where(x => x.Arac.Kod != IplikKonumu || b.Urun is not null)
            .OrderByDescending(x => x.Puan).ToList();
        if (puanlar[0].Puan >= Esik && (b.Urun is not null || Model.Tanidik(metin))) return (puanlar[0].Arac, []);
        return b.Urun is not null ? (Araclar.First(a => a.Kod == IplikKonumu), [])
            : (null, puanlar.Where(p => p.Arac.Kod != "selam" && p.Arac.Ornekler.Count > 0).Take(3).Select(p => p.Arac.Kod).ToList());
    }

    private static List<string> SonrakiSorular(string kod, AracBaglami b) => (b.Urun, kod) switch
    {
        ({ } u, IplikKonumu) => [$"{u.Ad} ne zaman biter?", $"{u.Ad} bu ay ne kadar çıktı?"],
        ({ } u, _) => [$"{u.Ad} nerede?", "Ne sipariş vermeliyim?"],
        (_, "stok_riski") => ["Ne sipariş vermeliyim?", "Yolda ne var?"],
        (_, "genel_durum") => ["Uyarılar neler?", "Bugün hangi tırlar geliyor?", "Hangi iplikler bitmek üzere?"],
        (_, "acik_siparisler") => ["Sipariş nasıl hazırlanır?", "Bu hafta ne kadar sevk ettik?"],
        (_, "toplam_stok") => ["Boş göz var mı?", "En eski lotlar hangisi?"],
        _ => Devam.ToList()
    };

    private static string Cumle(string s) => char.ToUpper(s[0], AracBaglami.Tr) + s[1..] + "?";

    /// <summary>Gemini'nin çağırdığı araç: ad ile bulunur, parametre metni bağlama çevrilir.</summary>
    public async Task<string> AracCalistirAsync(string kod, string? parametre, string soru, CancellationToken ct = default)
    {
        var arac = Araclar.FirstOrDefault(a => a.Kod == kod);
        if (arac is null) return $"'{kod}' adında araç yok.";
        return await arac.CalistirAsync(await AracBaglami.OlusturAsync(db, string.IsNullOrWhiteSpace(parametre) ? soru : parametre + " " + soru, ct), ct);
    }
}

/// <summary>
/// Google Gemini ile serbest yazışma. Anahtar GEMINI_API_KEY ortam değişkeninden okunur (koda ve Git'e girmez).
/// Model veritabanını görmez: yalnızca yerel asistanın araçlarını (function calling) adıyla çağırabilir; araçlar salt okur.
/// </summary>
public class GeminiAsistan(HttpClient http, string anahtar, string model, YerelAsistan yerel) : IAsistan
{
    public const string VarsayilanModel = "gemini-2.5-flash";
    private const int EnFazlaTur = 4;

    public string Ad => $"Gemini ({model})";

    public async Task<string> CevaplaAsync(string soru, CancellationToken ct = default)
    {
        try { return await SohbetAsync(soru, ct); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException && !ct.IsCancellationRequested)
        {
            return $"Gemini'ye ulaşılamadı ({e.GetType().Name}). Yerel cevap:\n\n{await yerel.CevaplaAsync(soru, ct)}";
        }
    }

    private async Task<string> SohbetAsync(string soru, CancellationToken ct)
    {
        var icerikler = new JsonArray { Parca("user", new JsonObject { ["text"] = soru }) };
        for (var tur = 0; tur < EnFazlaTur; tur++)
        {
            var istek = new JsonObject
            {
                ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray { new JsonObject { ["text"] =
                    $"Sen {Ortak.Firma.Ad} iplik deposunun asistanısın. Kısa ve Türkçe cevap ver. Depo verisini yalnızca araçları " +
                    "çağırarak öğren; araç sonucunda olmayan sayıyı uydurma. Göz kodlarını ve lot numaralarını aynen yaz." } } },
                ["contents"] = icerikler.DeepClone(),
                ["tools"] = new JsonArray { new JsonObject { ["functionDeclarations"] = Bildirimler() } }
            };
            using var mesaj = new HttpRequestMessage(HttpMethod.Post,
                $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent")
            { Content = JsonContent.Create(istek) };
            mesaj.Headers.Add("x-goog-api-key", anahtar);
            using var cevap = await http.SendAsync(mesaj, ct);
            if (!cevap.IsSuccessStatusCode)
                return $"Gemini cevap vermedi (HTTP {(int)cevap.StatusCode}). Yerel cevap:\n\n{await yerel.CevaplaAsync(soru, ct)}";

            var govde = JsonNode.Parse(await cevap.Content.ReadAsStringAsync(ct));
            var icerik = govde?["candidates"]?[0]?["content"];
            if (icerik?["parts"] is not JsonArray parcalar) return "Gemini boş cevap döndürdü.";

            var cagrilar = parcalar.Select(p => p?["functionCall"]).Where(c => c is not null).ToList();
            if (cagrilar.Count == 0)
                return string.Concat(parcalar.Select(p => p?["text"]?.GetValue<string>() ?? "")).Trim();

            // Model araç istedi: çalıştır, sonucu geri ver, cevabı yeniden iste
            icerikler.Add(icerik.DeepClone());
            var sonuclar = new JsonArray();
            foreach (var c in cagrilar)
            {
                var ad = c!["name"]?.GetValue<string>() ?? "";
                var sonuc = await yerel.AracCalistirAsync(ad, c["args"]?["metin"]?.GetValue<string>(), soru, ct);
                sonuclar.Add(new JsonObject { ["functionResponse"] = new JsonObject { ["name"] = ad, ["response"] = new JsonObject { ["sonuc"] = sonuc } } });
            }
            icerikler.Add(new JsonObject { ["role"] = "user", ["parts"] = sonuclar });
        }
        return $"Gemini cevabı tamamlayamadı. Yerel cevap:\n\n{await yerel.CevaplaAsync(soru, ct)}";
    }

    private static JsonObject Parca(string rol, JsonObject parca) => new() { ["role"] = rol, ["parts"] = new JsonArray { parca } };

    private static JsonArray Bildirimler() => new(YerelAsistan.Araclar.Select(a => (JsonNode)new JsonObject
    {
        ["name"] = a.Kod,
        ["description"] = a.Aciklama,
        ["parameters"] = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject { ["metin"] = new JsonObject { ["type"] = "string",
                ["description"] = "İsteğe bağlı: iplik adı/kodu (ör. Ne 30/1 penye), lot numarası (P26-0101) veya koridor harfi." } }
        }
    }).ToArray());
}
