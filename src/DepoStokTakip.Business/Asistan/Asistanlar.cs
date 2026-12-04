using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using DepoStokTakip.DataAccess;

namespace DepoStokTakip.Business.Asistan;

/// <summary>Asistan stratejisi: cevabı kimin ürettiği (yerel kurallar veya Gemini) ekrandan bağımsızdır.</summary>
public interface IAsistan
{
    string Ad { get; }
    Task<string> CevaplaAsync(string soru, CancellationToken ct = default);
}

/// <summary>
/// İnternet gerektirmez: soruya uyan ilk aracı seçip çalıştırır (kural tabanlı yedek mod).
/// Araçların sırası önceliktir: lot numarası her şeyden önce gelir, iplik adı en son.
/// </summary>
public class YerelAsistan(DepoDbContext db) : IAsistan
{
    public static IReadOnlyList<IAsistanAraci> Araclar { get; } =
    [
        new LotTakibiAraci(), new BozukIplikAraci(), new EnCokCikanlarAraci(), new KoridorDolulukAraci(),
        new YerlesimOnerisiAraci(), new StokRiskiAraci(), new SevkiyatAraci(), new SiparisDurumuAraci(), new UrunKonumuAraci()
    ];

    public DepoDbContext Db => db;
    public string Ad => "Yerel asistan";

    public async Task<string> CevaplaAsync(string soru, CancellationToken ct = default)
    {
        var baglam = await AracBaglami.OlusturAsync(db, soru, ct);
        var arac = Araclar.FirstOrDefault(a => a.Uyar(baglam));
        if (arac is not null) return await arac.CalistirAsync(baglam, ct);

        return "Şunları sorabilirsiniz:\n• \"Hangi iplikler bitmek üzere?\"\n• \"Ne 30/1 penye nerede?\"\n" +
               "• \"Geçen ay en çok çıkan 5 iplik?\"\n• \"A koridorunun doluluğu ne?\"\n• \"Yerleşimi nasıl iyileştiririz?\"\n" +
               "• \"P26-0101 lotu hatalı\"\n• \"Geciken sevkiyat var mı?\"\n• \"Açık siparişleri karşılayabiliyor muyuz?\"";
    }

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
