using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DepoStokTakip.Business.Siparisler;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.Business.Tahmin;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Urunler;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Asistan;

/// <summary>Asistan stratejisi: cevabı kimin ürettiği (yerel kurallar veya Gemini) ekrandan bağımsızdır.</summary>
public interface IAsistan
{
    string Ad { get; }
    Task<string> CevaplaAsync(string soru, CancellationToken ct = default);
}

/// <summary>İnternet gerektirmez: soruyu anahtar kelimelerden tanır, cevabı veritabanındaki gerçek veriden kurar.</summary>
public class YerelAsistan(DepoDbContext db) : IAsistan
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public string Ad => "Yerel asistan";

    public async Task<string> CevaplaAsync(string soru, CancellationToken ct = default)
    {
        var s = soru.ToLower(Tr);
        var iplikler = await db.Urunler.AsNoTracking().OfType<IplikUrunu>().Where(u => u.AktifMi).ToListAsync(ct);
        var urun = UrunBul(iplikler, s);
        var lot = Regex.Match(soru, @"\bP\d{2}-\d+\b", RegexOptions.IgnoreCase);

        if (lot.Success) return await LotSenaryosuAsync(lot.Value.ToUpperInvariant(), ct);
        if (Var(s, "bozuk", "hatalı", "abraj", "ton fark", "kalite", "leke", "kopuş", "nemli", "ıslak"))
            return await BozukIplikAsync(urun, ct);
        if (Var(s, "bit", "tüken", "kritik", "azal", "kalmad", "sipariş ver", "satın al")) return await StokBiterseAsync(urun, ct);
        if (Var(s, "gecik", "sevkiyat", "yolda", "gemi", "tır", "uçak", "gümrük")) return await SevkiyatAsync(ct);
        if (Var(s, "sipariş", "toplama", "müşteri")) return await SiparisAsync(ct);
        if (urun is not null) return await UrunDurumuAsync(urun, ct);

        return "Şunları sorabilirsiniz:\n• \"Hangi iplikler bitmek üzere?\"\n• \"Ne 30/1 penye biterse ne olur?\"\n" +
               "• \"İplik bozuk çıkarsa ne yapmalıyım?\" veya lot numarasıyla: \"P26-0101 lotu hatalı\"\n" +
               "• \"Geciken sevkiyat var mı?\"\n• \"Açık siparişleri karşılayabiliyor muyuz?\"";
    }

    private static bool Var(string s, params string[] sozcukler) => sozcukler.Any(s.Contains);

    /// <summary>Soruda geçen kod, numara (30/1), harman ve eğirme sözcüklerine en çok uyan iplik.</summary>
    private static IplikUrunu? UrunBul(List<IplikUrunu> iplikler, string s) =>
        iplikler.Select(u => (u, puan:
                (s.Contains(u.Sku.ToLower(Tr)) || s.Contains(u.Barkod) ? 100 : 0)
                + (Regex.IsMatch(s, $@"(?<!\d){Regex.Escape(u.Numara)}(?!\d)") ? 10 : 0)
                + u.Ad.ToLower(Tr).Split(' ').Count(k => k.Length > 3 && s.Contains(k))))
            .Where(x => x.puan >= 10).OrderByDescending(x => x.puan).Select(x => x.u).FirstOrDefault();

    private Task<List<UrunTahmini>> TahminlerAsync(CancellationToken ct) =>
        new TahminServisi(db, new HareketliOrtalamaModeli()).HesaplaAsync(ct: ct);

    private async Task<string> StokBiterseAsync(IplikUrunu? urun, CancellationToken ct)
    {
        var tahminler = await TahminlerAsync(ct);
        var y = new StringBuilder();
        if (urun is null)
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

    private async Task<string> BozukIplikAsync(IplikUrunu? urun, CancellationToken ct)
    {
        var y = new StringBuilder("Bozuk / hatalı iplik çıkarsa izlenecek yol:\n" +
            "1. Lotu hemen karantinaya alın (El terminali → Karantinaya al).\n" +
            "2. Aynı lottan sevk edilen müşterileri bulup örme/dokumayı durdurmalarını isteyin.\n" +
            "3. Numune alıp laboratuvarda numara, büküm, mukavemet, nem ve renk kontrolü yaptırın.\n" +
            "4. Tutanak ve fotoğrafla tedarikçiye reklamasyon açın.\n" +
            "5. Müşteriye tek ve temiz bir lottan ikame mal gönderin; lotları karıştırmayın.");
        if (urun is not null)
        {
            var lotlar = await db.StokKayitlari.Where(k => k.UrunId == urun.Id && k.Miktar > 0)
                .GroupBy(k => k.LotNo).Select(g => new { g.Key, Kg = g.Sum(k => k.Miktar) }).ToListAsync(ct);
            y.Append($"\n\n{urun.Ad} lotları: " + (lotlar.Count == 0 ? "stok yok." : string.Join(", ", lotlar.Select(l => $"{l.Key} ({l.Kg:N0} kg)"))));
        }
        y.Append("\n\nLot numarasını yazarsanız (örnek: P26-0101) o lotun nerede olduğunu ve kime gittiğini çıkarırım.");
        return y.ToString();
    }

    private async Task<string> LotSenaryosuAsync(string lotNo, CancellationToken ct)
    {
        var urunId = await db.StokHareketleri.Where(h => h.LotNo == lotNo).Select(h => (int?)h.UrunId).FirstOrDefaultAsync(ct);
        if (urunId is null) return $"{lotNo} numaralı lot kayıtlarda yok.";
        var a = (await new KaliteServisi(db, new StokHareketServisi(db)).LotAnaliziAsync(urunId.Value, lotNo, ct))!;
        var y = new StringBuilder($"{lotNo} · {a.UrunAdi}\n");
        y.AppendLine($"• Depoda serbest: {a.Serbest:N0} kg" + (a.Serbest > 0 ? " (gözler: " + string.Join(", ", a.Yerler.Where(x => !x.Karantinada).Select(x => x.GozKodu)) + ")" : ""));
        if (a.Karantinada > 0) y.AppendLine($"• Karantinada: {a.Karantinada:N0} kg");
        y.AppendLine(a.Sevkler.Count == 0 ? "• Bu lottan sevkiyat yapılmamış."
            : "• Sevk edilen: " + string.Join(", ", a.Sevkler.Select(x => $"{x.Musteri} {x.Miktar:N0} kg")));
        y.AppendLine(a.TemizLotlar.Count == 0 ? "• İkame için başka lot yok: tedarikçiden acil değişim isteyin."
            : "• İkame lot: " + string.Join(", ", a.TemizLotlar.Take(3).Select(l => $"{l.LotNo} ({l.Miktar:N0} kg)")));
        if (a.Serbest > 0) y.Append("Öneri: El terminalinden bu lotu karantinaya alın.");
        return y.ToString().TrimEnd();
    }

    private async Task<string> SevkiyatAsync(CancellationToken ct)
    {
        var acik = await db.Sevkiyatlar.AsNoTracking().Include(x => x.Cari)
            .Where(x => x.Durum != SevkiyatDurumu.Tamamlandi && x.Durum != SevkiyatDurumu.Iptal)
            .OrderBy(x => x.TahminiVaris).ToListAsync(ct);
        if (acik.Count == 0) return "Açık sevkiyat yok.";
        return "Açık sevkiyatlar:\n" + string.Join("\n", acik.Select(x =>
            $"• {x.SevkiyatNo} {x.Cari?.Unvan}: {x.Durum}, tahmini varış {x.TahminiVaris.ToLocalTime():dd.MM HH:mm}"));
    }

    private async Task<string> SiparisAsync(CancellationToken ct)
    {
        var servis = new SatisSiparisServisi(db, new StokHareketServisi(db));
        var siparisler = await servis.AcikSiparislerAsync(ct);
        if (siparisler.Count == 0) return "Açık satış siparişi yok.";
        var y = new StringBuilder("Açık siparişler:\n");
        foreach (var o in siparisler)
        {
            var plan = await servis.ToplamaListesiAsync(o.Id, ct);
            var durum = !plan.Basarili ? plan.Mesaj
                : plan.Veri!.Eksikler.Count > 0 ? "stok yetersiz"
                : plan.Veri.Uyarilar.Count > 0 ? "karşılanır ama lot karışacak" : "tek lottan karşılanır";
            y.AppendLine($"• {o.SiparisNo} {o.Cari?.Unvan}: {durum}");
        }
        return y.ToString().TrimEnd();
    }

    private async Task<string> UrunDurumuAsync(IplikUrunu u, CancellationToken ct)
    {
        var yerler = await db.StokKayitlari.Where(k => k.UrunId == u.Id && k.Miktar > 0)
            .Select(k => new { k.Goz!.Kod, k.LotNo, k.Miktar }).ToListAsync(ct);
        var toplam = yerler.Sum(x => x.Miktar);
        return $"{u.Ad}\n{u.Ozet}\nStok: {toplam:N0} kg · {u.BobinSayisi(toplam):N0} bobin · minimum {u.MinStok:N0} kg\n" +
               string.Join("\n", yerler.OrderByDescending(x => x.Miktar).Take(8).Select(x => $"• {x.Kod}  lot {x.LotNo}  {x.Miktar:N0} kg"));
    }
}

/// <summary>
/// Google Gemini ile serbest yazışma. Anahtar GEMINI_API_KEY ortam değişkeninden okunur (koda ve Git'e girmez).
/// Modele yalnızca soru ve yerel asistanın ürettiği depo verisi gönderilir.
/// </summary>
public class GeminiAsistan(HttpClient http, string anahtar, string model, YerelAsistan yerel) : IAsistan
{
    public const string VarsayilanModel = "gemini-2.5-flash";

    public string Ad => $"Gemini ({model})";

    public async Task<string> CevaplaAsync(string soru, CancellationToken ct = default)
    {
        var veri = await yerel.CevaplaAsync(soru, ct) + "\n\n" + await yerel.CevaplaAsync("hangi iplikler bitiyor", ct)
                   + "\n\n" + await yerel.CevaplaAsync("sevkiyat", ct);
        var istem = $"Sen {Ortak.Firma.Ad} iplik deposunun asistanısın. Kısa ve Türkçe cevap ver. " +
                    $"Sayıları yalnızca aşağıdaki depo verisinden al; veride yoksa bilmediğini söyle.\n\nDEPO VERİSİ:\n{veri}\n\nSORU: {soru}";

        using var istek = new HttpRequestMessage(HttpMethod.Post,
            $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent")
        {
            Content = JsonContent.Create(new { contents = new[] { new { parts = new[] { new { text = istem } } } } })
        };
        istek.Headers.Add("x-goog-api-key", anahtar);
        using var cevap = await http.SendAsync(istek, ct);
        if (!cevap.IsSuccessStatusCode)
            return $"Gemini cevap vermedi (HTTP {(int)cevap.StatusCode}). Yerel cevap:\n\n{await yerel.CevaplaAsync(soru, ct)}";

        using var json = JsonDocument.Parse(await cevap.Content.ReadAsStringAsync(ct));
        return json.RootElement.TryGetProperty("candidates", out var adaylar) && adaylar.GetArrayLength() > 0
               && adaylar[0].TryGetProperty("content", out var icerik) && icerik.TryGetProperty("parts", out var parcalar)
            ? string.Concat(parcalar.EnumerateArray().Select(p => p.TryGetProperty("text", out var t) ? t.GetString() : ""))
            : "Gemini boş cevap döndürdü.";
    }
}
