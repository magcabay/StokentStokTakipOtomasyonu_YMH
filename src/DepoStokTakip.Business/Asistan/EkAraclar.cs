using System.Text;
using DepoStokTakip.Business.Kalite;
using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Pano;
using DepoStokTakip.Business.Siparisler;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.Entities.Sayim;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Asistan;

public class SelamAraci : AsistanAraci
{
    public override string Kod => "selam";
    public override string Aciklama => "Selamlaşma, teşekkür ve asistanın neler yapabildiği.";
    public override IReadOnlyList<string> Ornekler => ["merhaba", "selam", "selamün aleyküm", "iyi günler", "günaydın", "nasılsın", "teşekkürler", "sağ ol", "eyvallah", "sen kimsin", "neler yapabilirsin", "ne işe yararsın", "yardım", "bana yardım et"];

    public override Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var s = NiyetModeli.Sadelestir(b.Soru);
        return Task.FromResult(s.Contains("tesekkur") || s.Contains("sag ol") || s.Contains("sagol") || s.Contains("eyvallah")
            ? "Rica ederim. Başka bir şey sormak isterseniz buradayım."
            : $"Merhaba, ben {Firma.KisaAd} depo asistanıyım. Bu bilgisayarda, depo verisinden çalışırım; hiçbir bilgi dışarı gitmez.\n\n" +
              "Bana stokları, lotları, siparişleri, sevkiyatları, satın almayı, bugünkü durumu veya bir işin programda nasıl yapıldığını sorabilirsiniz.");
    }
}

public class GenelDurumAraci : AsistanAraci
{
    public override string Kod => "genel_durum";
    public override string Aciklama => "Deponun bugünkü özeti: stok, doluluk, kritik ürün, araçlar, bekleyen işler.";
    public override string? Ekran => "pano";
    public override IReadOnlyList<string> Ornekler => ["bugün durum ne", "genel durum nedir", "depo ne durumda", "bana özet ver", "günün özeti", "bugün ne var", "bugün ne yapmam lazım", "neler oluyor", "işler nasıl gidiyor", "günlük rapor ver"];

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var o = await new PanoServisi(b.Db).OzetAsync(ct: ct);
        var stok = new StokHareketServisi(b.Db);
        var toplam = await b.Db.StokKayitlari.SumAsync(s => s.Miktar, ct);
        var siparis = (await new SatisSiparisServisi(b.Db, stok).AcikSiparislerAsync(ct)).Count;
        var kabul = (await new AsnKabulServisi(b.Db, stok).BekleyenlerAsync(ct)).Count;
        var ikmal = (await new IkmalServisi(b.Db, stok).OnerilerAsync(ct)).Count;
        var acil = (await new UyariServisi(b.Db).ListeAsync(ct)).Count(u => u.Seviye == UyariSeviyesi.Kritik);
        return $"Deponun bugünkü durumu:\n• Stok {toplam:N0} kg, gözlerin %{o.DolulukYuzdesi:0.#} kadarı dolu\n• {o.KritikUrunSayisi} iplik asgari stoğun altında\n" +
               $"• {o.YoldakiAracSayisi} araç yolda; bugün {o.BugunGelenAracSayisi} araç geliyor, {o.BugunGidenAracSayisi} araç çıkıyor\n" +
               $"• Bekleyen iş: {siparis} açık sipariş, {kabul} mal kabul, {ikmal} ikmal görevi" + (acil > 0 ? $"\n• {acil} acil uyarı var; önce onlara bakın." : "");
    }
}

public class ToplamStokAraci : AsistanAraci
{
    public override string Kod => "toplam_stok";
    public override string Aciklama => "Depodaki toplam kg, elyaf grubuna göre dağılım ve iplik çeşidi sayısı.";
    public override string? Ekran => "stok";
    public override IReadOnlyList<string> Ornekler => ["toplam stok ne kadar", "depoda kaç kilo iplik var", "kaç ton mal var", "stok miktarı nedir", "kaç çeşit iplik var", "pamuk ne kadar var", "elyaf grubuna göre stok", "stok durumu", "elimizde ne kadar iplik var"];

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var gruplar = await b.Db.StokKayitlari.Where(s => s.Miktar > 0).GroupBy(s => s.Urun!.Kategori!.Ad)
            .Select(g => new { Ad = g.Key, Kg = g.Sum(s => s.Miktar), Cesit = g.Select(s => s.UrunId).Distinct().Count() }).ToListAsync(ct);
        if (gruplar.Count == 0) return "Bu depoda stok yok.";
        var s = NiyetModeli.Sadelestir(b.Soru);
        // "pamuk ne kadar var" gibi tek grup sorusu
        if (gruplar.FirstOrDefault(g => NiyetModeli.Sadelestir(g.Ad).Split(' ').Any(k => k.Length > 3 && s.Contains(k))) is { } tek)
            return $"{tek.Ad} grubunda {tek.Cesit} çeşit iplik, toplam {tek.Kg:N0} kg var.";
        var toplam = gruplar.Sum(g => g.Kg);
        return $"Depoda {gruplar.Sum(g => g.Cesit)} çeşit iplik, toplam {toplam:N0} kg var:\n" +
               string.Join("\n", gruplar.OrderByDescending(g => g.Kg).Select(g => $"• {g.Ad}: {g.Kg:N0} kg (%{100 * g.Kg / toplam:N0})"));
    }
}

/// <summary>Bir dönemde giren ve çıkan mal: bugün, dün, bu hafta, bu ay.</summary>
public class DonemHareketAraci : AsistanAraci
{
    public override string Kod => "donem_hareketleri";
    public override string Aciklama => "Bugün, dün, son 7 gün veya bu ay depoya giren ve çıkan kg ile hareket sayısı.";
    public override string? Ekran => "rapor";
    public override IReadOnlyList<string> Ornekler => ["bugün ne kadar çıkış yapıldı", "bugün kaç kilo girdi", "dün ne kadar mal çıktı", "bu hafta ne kadar sevk ettik", "bu ay giriş çıkış ne kadar", "bugünkü hareketler", "bugün mal geldi mi", "bu ay kaç kilo çıktı"];

    /// <summary>Sorudaki dönem sözcüğünü Türkiye takvimine göre tarih aralığına çevirir.</summary>
    public static (string Ad, DateTime Bas, DateTime Son) Donem(string soru, DateTime simdiUtc)
    {
        var tz = PanoServisi.TurkiyeSaati();
        var bugun = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(simdiUtc, DateTimeKind.Utc), tz).Date;
        DateTime Utc(DateTime d) => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(d, DateTimeKind.Unspecified), tz);
        var s = $" {NiyetModeli.Sadelestir(soru)} ";
        if (s.Contains(" dun")) return ("Dün", Utc(bugun.AddDays(-1)), Utc(bugun));
        if (s.Contains("gecen ay")) { var ay = new DateTime(bugun.Year, bugun.Month, 1); return ("Geçen ay", Utc(ay.AddMonths(-1)), Utc(ay)); }
        if (s.Contains(" ay")) return ("Bu ay", Utc(new DateTime(bugun.Year, bugun.Month, 1)), simdiUtc);
        if (s.Contains("hafta")) return ("Son 7 gün", Utc(bugun.AddDays(-6)), simdiUtc);
        return ("Bugün", Utc(bugun), simdiUtc);
    }

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var (ad, bas, son) = Donem(b.Soru, DateTime.UtcNow);
        var sorgu = b.Db.StokHareketleri.AsNoTracking().Where(h => h.Tarih >= bas && h.Tarih < son);
        if (b.Urun is { } u) sorgu = sorgu.Where(h => h.UrunId == u.Id);
        var giris = await sorgu.OfType<GirisHareketi>().GroupBy(_ => 1).Select(g => new { Kg = g.Sum(h => h.Miktar), Adet = g.Count() }).FirstOrDefaultAsync(ct);
        var cikis = await sorgu.OfType<CikisHareketi>().GroupBy(_ => 1).Select(g => new { Kg = g.Sum(h => h.Miktar), Adet = g.Count() }).FirstOrDefaultAsync(ct);
        var konu = b.Urun is null ? "" : $" · {b.Urun.Ad}";
        if (giris is null && cikis is null) return $"{ad}{konu}: giriş veya çıkış hareketi yok.";
        return $"{ad}{konu}:\n• Giriş: {giris?.Kg ?? 0:N0} kg ({giris?.Adet ?? 0} hareket)\n• Çıkış: {cikis?.Kg ?? 0:N0} kg ({cikis?.Adet ?? 0} hareket)\n• Fark: {(giris?.Kg ?? 0) - (cikis?.Kg ?? 0):+#,##0;-#,##0;0} kg";
    }
}

public class UyariAraci : AsistanAraci
{
    public override string Kod => "uyarilar";
    public override string Aciklama => "Açık uyarıları (kritik stok, geciken sipariş/sevkiyat, dolu göz) listeler.";
    public override string? Ekran => "uyari";
    public override IReadOnlyList<string> Ornekler => ["uyarılar neler", "sorun var mı", "acil bir şey var mı", "dikkat etmem gereken ne var", "bildirimler", "problem var mı", "aksayan iş var mı"];

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var liste = await new UyariServisi(b.Db).ListeAsync(ct);
        if (liste.Count == 0) return "Açık uyarı yok, her şey yolunda.";
        return $"{liste.Count} uyarı var:\n" + string.Join("\n", liste.Take(8).Select(u => $"• {(u.Seviye == UyariSeviyesi.Kritik ? "ACİL · " : "")}{u.Tur}: {u.Mesaj}")) +
               (liste.Count > 8 ? $"\n… ve {liste.Count - 8} uyarı daha." : "");
    }
}

public class SatinAlmaAraci : AsistanAraci
{
    public override string Kod => "satin_alma";
    public override string Aciklama => "Satın alma önerilerini (hangi iplik, kaç kg, hangi tedarikçiden) ve açık satın alma siparişlerini verir.";
    public override string? Ekran => "satinalma";
    public override IReadOnlyList<string> Ornekler => ["ne sipariş vermeliyim", "hangi iplikleri satın almalıyız", "satın alma önerisi", "tedarikçiye ne sipariş edelim", "açık satın alma siparişleri", "tedarikçiden ne bekliyoruz", "ne almamız lazım"];

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var servis = new SatinAlmaServisi(b.Db);
        var oneriler = await servis.OnerilerAsync(ct);
        var acik = await servis.ListeAsync(yalnizAcik: true, ct);
        var y = new StringBuilder(oneriler.Count == 0 ? "Şu an yeni satın alma gerekmiyor.\n" : "Satın alınması önerilen iplikler:\n");
        foreach (var o in oneriler.Take(8))
            y.AppendLine($"• {o.Urun}: {o.Miktar:N0} kg" + (o.KalanGun is { } g ? $", stok {g} gün yeter" : "") + (o.TedarikciId is null ? "" : $" → {o.Tedarikci}"));
        if (acik.Count > 0) y.Append($"\nAçık satın alma siparişi: {string.Join(", ", acik.Take(5).Select(s => $"{s.SiparisNo} ({s.Cari?.Unvan})"))}");
        return y.ToString().TrimEnd();
    }
}

public class StokYasiAraci : AsistanAraci
{
    public override string Kod => "stok_yasi";
    public override string Aciklama => "Depoda en uzun süredir bekleyen lotları gün ve kg olarak listeler.";
    public override string? Ekran => "lot";
    public override IReadOnlyList<string> Ornekler => ["en eski lotlar hangisi", "uzun süredir bekleyen mal var mı", "hareketsiz stok", "ölü stok var mı", "depoda en çok bekleyen iplik", "stok yaşlandırma", "hangi mallar eskidi"];

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var lotlar = (await new LotIzlemeServisi(b.Db).LotlarAsync(ct)).Where(l => l.YasGun != null).OrderByDescending(l => l.YasGun).Take(6).ToList();
        return lotlar.Count == 0 ? "Giriş tarihi bilinen lot yok." : "En uzun süredir bekleyen lotlar:\n" +
            string.Join("\n", lotlar.Select(l => $"• {l.LotNo} · {l.Urun}: {l.YasGun} gündür depoda, {l.Kg:N0} kg")) + "\nToplamada \"az kalanı bitir\" veya FIFO stratejisi bu lotları öne alır.";
    }
}

public class RampaAraci : AsistanAraci
{
    public override string Kod => "bugunku_rampalar";
    public override string Aciklama => "Bugünkü rampa randevuları: saat, rampa, araç, yön.";
    public override string? Ekran => "rampa";
    public override IReadOnlyList<string> Ornekler => ["bugün hangi tırlar geliyor", "rampa randevuları", "rampa boş mu", "bugün kaçta araç var", "rampa takvimi", "hangi rampada ne var"];

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var liste = await new PanoServisi(b.Db).BugunkuRampalarAsync(ct: ct);
        if (liste.Count == 0) return "Bugün için rampa randevusu yok.";
        var tz = PanoServisi.TurkiyeSaati();
        return "Bugünkü rampa randevuları:\n" + string.Join("\n", liste.Select(r =>
            $"• {TimeZoneInfo.ConvertTime(r.Baslangic, tz):HH:mm} {r.RampaKodu}: {r.AracTanimi} ({(r.Yon == Entities.Lojistik.SevkiyatYonu.Gelen ? "gelen" : "giden")}, {r.SevkiyatNo})"));
    }
}

public class SayimAraci : AsistanAraci
{
    public override string Kod => "sayim_durumu";
    public override string Aciklama => "Açık sayımlar ve son tamamlanan sayımın doğruluk oranı.";
    public override string? Ekran => "sayim";
    public override IReadOnlyList<string> Ornekler => ["son sayım ne zaman yapıldı", "sayım farkı var mı", "sayım doğruluğu kaç", "açık sayım var mı", "envanter tutuyor mu", "sayım durumu"];

    public override async Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default)
    {
        var oturumlar = await b.Db.SayimOturumlari.AsNoTracking().Include(o => o.Satirlar).OrderByDescending(o => o.Id).Take(20).ToListAsync(ct);
        if (oturumlar.Count == 0) return "Bu depoda henüz sayım yapılmamış.";
        var y = new StringBuilder();
        var acik = oturumlar.Where(o => o.Durum != SayimDurumu.Tamamlandi).ToList();
        y.AppendLine(acik.Count == 0 ? "Açık sayım yok." : $"Açık sayım: {string.Join(", ", acik.Select(o => o.SayimNo))}");
        if (oturumlar.FirstOrDefault(o => o.Durum == SayimDurumu.Tamamlandi) is { } son)
        {
            var sayilan = son.Satirlar.Where(s => s.SayilanMiktar != null).ToList();
            var tutan = sayilan.Count(s => s.Fark == 0);
            y.Append($"Son sayım {son.SayimNo} ({(son.Bitis ?? son.Baslangic).ToLocalTime():dd.MM.yyyy}): {sayilan.Count} satır sayıldı" +
                     (sayilan.Count > 0 ? $", %{100m * tutan / sayilan.Count:0.#} tuttu, net fark {sayilan.Sum(s => s.Fark ?? 0):+#,##0.##;-#,##0.##;0} kg." : "."));
        }
        return y.ToString().TrimEnd();
    }
}

/// <summary>"Nasıl yapılır" soruları: programdaki adımlar. Hangi konunun sorulduğunu ikinci bir niyet modeli bulur.</summary>
public class RehberAraci : AsistanAraci
{
    private sealed record Konu(string Kod, string Ekran, string Adimlar, params string[] Sorular);

    private static readonly Konu[] Konular =
    [
        new("kabul", "giris", "Mal kabul:\n1. Mal kabul ekranında gelen sevkiyatı seçin (yoksa sevkiyatsız devam edin).\n2. İplik barkodunu okutup Enter'a basın.\n3. Sağlam ve hasarlı kg ile lot numarasını yazın.\n4. \"Kabul et ve yerleştir\" deyin; sistem uygun gözü kendisi seçer.\n5. Bitince \"Mal kabulü bitir\" ile sevkiyatı kapatın.",
            "mal kabul nasıl yapılır", "gelen malı nasıl kaydederim", "depoya giriş nasıl yapılır", "stok girişi nasıl yaparım"),
        new("satinalma", "satinalma", "Satın alma:\n1. Satın alma ekranında önerileri işaretleyip \"Seçilenlerden sipariş aç\" deyin veya \"Yeni sipariş\" ile elle girin.\n2. Taslağı kontrol edip onaylayın.\n3. Tedarikçi malı yola çıkarınca \"Yola çıktı\" ile sevkiyatı açın.\n4. Mal gelince Mal kabul ekranında bu sevkiyatı seçin; sipariş kendiliğinden kapanır.",
            "satın alma siparişi nasıl açılır", "tedarikçiye nasıl sipariş veririm", "satın alma nasıl yapılır"),
        new("toplama", "cikis", "Sipariş ve toplama:\n1. Sipariş ve toplama ekranında \"Yeni sipariş\" ile müşteriyi ve kalemleri girin.\n2. Siparişi seçin; toplama listesi hangi gözden kaç kg alınacağını gösterir.\n3. Malı topladıktan sonra toplamayı onaylayın.\n4. Paketleme ekranında kolileri okutup araca yükleyin.",
            "sipariş nasıl oluşturulur", "müşteri siparişi nasıl girilir", "toplama nasıl yapılır", "mal çıkışı nasıl yapılır", "sipariş nasıl hazırlanır"),
        new("transfer", "depo", "Transfer:\n• Aynı depo içinde: Depo → Depo işlemleri; ipliği, kaynak ve hedef gözü seçin.\n• Başka depoya: Depo → Depolar arası transfer; ipliği, nereden, nereye ve kg'yi girin. Mal yola çıkar, karşı depo teslim alınca biter.",
            "transfer nasıl yapılır", "malı başka göze nasıl taşırım", "başka depoya nasıl gönderirim", "ürünün yerini nasıl değiştiririm"),
        new("sayim", "sayim", "Sayım:\n1. Stok → Sayım, iade, fire ekranında aylık, yıllık veya koridor sayımı başlatın.\n2. Gözleri sayıp miktarları girin (el terminalinden de olur). Sistemdeki miktar gösterilmez.\n3. Büyük fark varsa ikinci sayım istenir.\n4. Sayımı tamamlayınca stok düzeltilir.",
            "sayım nasıl yapılır", "sayım nasıl başlatılır", "envanter sayımı nasıl"),
        new("iade", "sayim", "İade ve fire:\n• Müşteri iadesi: Stok → Sayım, iade, fire ekranından girilir, mal önce karantinaya düşer. Kalite kararı (stoğa al, tedarikçiye iade, imha) Depo işlemleri ekranında verilir.\n• Fire: aynı ekranda gözü, miktarı ve nedeni seçin.",
            "iade nasıl alınır", "fire nasıl düşülür", "hasarlı ürün nasıl düşülür", "müşteri iadesi nasıl girilir"),
        new("karantina", "lot", "Lotu geri çağırma:\n1. Stok → Lot izleme ekranında lotu bulun.\n2. Sağda lotun geçmişini ve gittiği müşterileri görün.\n3. \"Karantinaya al\" ile depodaki kalan malı ayırın.\n4. Müşteri listesini yazdırıp bilgi verin.",
            "lot nasıl karantinaya alınır", "geri çağırma nasıl yapılır", "lot nasıl izlenir", "hatalı lotu nasıl ayırırım"),
        new("rapor", "rapor", "Rapor:\n1. Raporlar ekranında listeden raporu seçin.\n2. \"Excel'e aktar\", \"PDF'e aktar\" veya \"Önizle ve yazdır\" düğmesini kullanın.",
            "rapor nasıl alınır", "excele nasıl aktarırım", "nasıl yazdırırım", "pdf nasıl alırım"),
        new("kullanici", "ayarlar", "Kullanıcılar: Yönetim → Ayarlar ekranında yönetici yeni kullanıcı ekler veya kapatır. Şifrenizi de buradan değiştirirsiniz.",
            "kullanıcı nasıl eklenir", "şifremi nasıl değiştiririm", "yeni personel nasıl eklenir"),
        new("yedek", "ayarlar", "Yedek: Yönetim → Ayarlar ekranında yönetici \"Veritabanını yedekle\" ile tüm veriyi tek dosyaya alır.",
            "yedek nasıl alınır", "veritabanı nasıl yedeklenir"),
        new("terminal", "terminal", "El terminali: sol menüden El terminali'ni açıp kullanıcı seçin, sonra işlem türünü seçin. Ekranda istenen gözü ve ürünü okutun; barkod okuyucu yoksa örnek okutma düğmesi kullanılır.",
            "el terminali nasıl kullanılır", "barkod nasıl okutulur"),
        new("urunkart", "iplikkart", "İplik kartı: Yönetim → İplik kartları ekranından yeni iplik eklenir. Çok sayıda iplik için CSV'den içe aktarabilirsiniz.",
            "yeni iplik nasıl eklenir", "ürün kartı nasıl açılır", "yeni ürün nasıl tanımlanır")
    ];

    private static readonly NiyetModeli Model = new(Konular.SelectMany(k => k.Sorular.Select(s => (k.Kod, s))).ToList());

    public override string Kod => "nasil_yapilir";
    public override string Aciklama => "Programda bir işin (mal kabul, sipariş, transfer, sayım, iade, rapor, yedek...) nasıl yapıldığını adım adım anlatır.";
    public override IReadOnlyList<string> Ornekler { get; } = Konular.SelectMany(k => k.Sorular).ToList();
    /// <summary>Yalnız "nasıl" diye soran cümle rehberliktir; "nasıl gidiyor" gibi kalıpları model ayırır.</summary>
    public override bool Uyar(AracBaglami b) => b.Kucuk.Contains("nasıl") || b.Kucuk.Contains("nasil") || b.Kucuk.Contains("nereden yap");

    private static Konu Bul(string soru) => Konular.First(k => k.Kod == Model.Tahmin(soru)[0].Kod);
    public override string? EkranBul(AracBaglami b) => Bul(b.Soru).Ekran;
    public override Task<string> CalistirAsync(AracBaglami b, CancellationToken ct = default) => Task.FromResult(Bul(b.Soru).Adimlar);
}
