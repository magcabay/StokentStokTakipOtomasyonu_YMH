using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Kameralar;

/// <summary>Rampadaki aracın plakasını okur. Gerçek bir plaka tanıma sistemi bu arayüzle takılır (Strategy).</summary>
public interface IPlakaOkuyucu
{
    string Ad { get; }
    Task<string?> OkuAsync(RampaKamerasi kamera, CancellationToken ct = default);
}

/// <summary>Donanım olmadığı için plaka, o rampanın bugünkü randevusundaki tırdan alınır.</summary>
public class BenzetimPlakaOkuyucu(DepoDbContext db) : IPlakaOkuyucu
{
    public string Ad => "Benzetim (randevudan)";

    public async Task<string?> OkuAsync(RampaKamerasi kamera, CancellationToken ct = default) =>
        (await new KameraServisi(db).BugunBeklenenAsync(ct)).FirstOrDefault(b => b.RampaId == kamera.RampaId)?.Plaka;
}

public record BeklenenArac(int RampaId, string Rampa, int SevkiyatId, string SevkiyatNo, string Plaka, DateTime Saat, string Durum);

public class KameraServisi(DepoDbContext db)
{
    public static string PlakaSade(string plaka) => new string(plaka.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

    /// <summary>Aktif deponun kameraları; hiç yoksa her rampaya bir, ayrıca iki forklift kamerası tanımlanır.</summary>
    public async Task<List<Kamera>> ListeAsync(CancellationToken ct = default)
    {
        if (db.AktifDepoId is null) return [];
        if (!await db.Kameralar.AnyAsync(ct))
        {
            var rampalar = await db.Rampalar.AsNoTracking().Where(r => r.AktifMi).OrderBy(r => r.Kod).ToListAsync(ct);
            db.Kameralar.AddRange(rampalar.Select(r => new RampaKamerasi { Ad = $"{r.Kod} rampa kapısı", RampaId = r.Id }));
            db.Kameralar.AddRange(new[] { 1, 2 }.Select(n => new ForkliftKamerasi { Ad = $"Forklift {n}", ForkliftNo = $"FL-{n:00}" }));
            await db.SaveChangesAsync(ct);
        }
        var liste = await db.Kameralar.AsNoTracking().OrderBy(k => k.Id).ToListAsync(ct);
        // Rampa kameraları önce gelir (en sık kullanılan)
        return liste.OrderBy(k => k is RampaKamerasi ? 0 : 1).ThenBy(k => k.Id).ToList();
    }

    public async Task<Sonuc> KaynakAyarlaAsync(int kameraId, GoruntuKaynagi kaynak, string? adres, CancellationToken ct = default)
    {
        var k = await db.Kameralar.FirstOrDefaultAsync(x => x.Id == kameraId, ct);
        if (k is null) return Sonuc.Hata("Kamera bulunamadı.");
        if (kaynak == GoruntuKaynagi.AgKamerasi
            && !(Uri.TryCreate(adres?.Trim(), UriKind.Absolute, out var u) && u.Scheme is "http" or "https"))
            return Sonuc.Hata("Ağ kamerası için http:// veya https:// ile başlayan anlık görüntü adresi yazın.");
        k.Kaynak = kaynak;
        k.Adres = kaynak == GoruntuKaynagi.AgKamerasi ? adres!.Trim() : null;
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{k.Ad} görüntü kaynağı kaydedildi.");
    }

    /// <summary>Bugün rampa randevusu olan ve henüz boşaltılıp yüklenmemiş tırlar.</summary>
    public async Task<List<BeklenenArac>> BugunBeklenenAsync(CancellationToken ct = default)
    {
        var bas = DateTime.Today.ToUniversalTime();
        var son = bas.AddDays(1);
        var randevular = await db.RampaRandevulari.AsNoTracking().Include(r => r.Rampa)
            .Include(r => r.Sevkiyat).ThenInclude(s => s!.TasimaAraci)
            .Where(r => r.AktifMi && r.Baslangic >= bas && r.Baslangic < son).OrderBy(r => r.Baslangic).ToListAsync(ct);
        return randevular.Where(r => r.Sevkiyat?.TasimaAraci is Tir
                && r.Sevkiyat.Durum is not (SevkiyatDurumu.Bosaltildi or SevkiyatDurumu.Tamamlandi or SevkiyatDurumu.Iptal))
            .Select(r => new BeklenenArac(r.RampaId, r.Rampa!.Kod, r.SevkiyatId, r.Sevkiyat!.SevkiyatNo,
                ((Tir)r.Sevkiyat.TasimaAraci!).Plaka, r.Baslangic.ToLocalTime(), Lojistik.SevkiyatDurumAdi.Bul(r.Sevkiyat.Durum))).ToList();
    }

    /// <summary>Okunan plaka bu rampada bekleniyorsa sevkiyat "rampada" durumuna alınır; değilse uyarı kaydedilir.</summary>
    public async Task<Sonuc> PlakaIsleAsync(int rampaId, string plaka, int? kullaniciId, CancellationToken ct = default)
    {
        var sade = PlakaSade(plaka);
        if (sade.Length < 5) return Sonuc.Hata("Geçerli bir plaka yazın.");
        var beklenen = (await BugunBeklenenAsync(ct)).Where(b => PlakaSade(b.Plaka) == sade).ToList();
        var log = new LogServisi(db);
        var burada = beklenen.FirstOrDefault(b => b.RampaId == rampaId);
        if (burada is null)
        {
            var mesaj = beklenen.Count > 0 ? $"{plaka} bu rampada değil, {beklenen[0].Rampa} rampasında bekleniyor." : $"{plaka} için bugün randevu yok: beklenmeyen araç!";
            log.Ekle(kullaniciId, "Kamera uyarısı", mesaj);
            await db.SaveChangesAsync(ct);
            return Sonuc.Hata(mesaj);
        }
        var s = await db.Sevkiyatlar.FirstAsync(x => x.Id == burada.SevkiyatId, ct);
        if (s.Durum == SevkiyatDurumu.Rampada) return Sonuc.Tamam($"{plaka} doğrulandı; {s.SevkiyatNo} zaten rampada.");
        if (!s.GecebilirMi(SevkiyatDurumu.Rampada) && s.GecebilirMi(SevkiyatDurumu.DepoKapisinda))
            s.DurumDegistir(SevkiyatDurumu.DepoKapisinda, DateTime.UtcNow, kullaniciId, "kamera");
        if (!s.GecebilirMi(SevkiyatDurumu.Rampada))
            return Sonuc.Hata($"{plaka} beklenen araç ({s.SevkiyatNo}) ama sevkiyat '{Lojistik.SevkiyatDurumAdi.Bul(s.Durum)}' durumunda; rampaya alınamaz.");
        s.DurumDegistir(SevkiyatDurumu.Rampada, DateTime.UtcNow, kullaniciId, "kamera plaka okuma");
        log.Ekle(kullaniciId, "Araç rampaya alındı", $"{plaka} · {s.SevkiyatNo} · {burada.Rampa}");
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{plaka} doğrulandı: {s.SevkiyatNo} {burada.Rampa} rampasına alındı.");
    }

    /// <summary>Forkliftin konumu (benzetim): son stok hareketlerinin gözleri forkliftlere paylaştırılır.</summary>
    public async Task<string> ForkliftKonumuAsync(string forkliftNo, CancellationToken ct = default)
    {
        var sira = int.TryParse(forkliftNo.Split('-').Last(), out var n) ? Math.Max(0, n - 1) : 0;
        var h = await db.StokHareketleri.AsNoTracking().OfType<CikisHareketi>().OrderByDescending(x => x.Tarih).Skip(sira).FirstOrDefaultAsync(ct);
        if (h is null) return "Beklemede";
        var goz = await db.Gozler.AsNoTracking().Where(g => g.Id == h.KaynakGozId).Select(g => g.Kod).FirstOrDefaultAsync(ct);
        return $"Son görev: {goz} gözünden {h.Miktar:#,##0} kg";
    }
}
