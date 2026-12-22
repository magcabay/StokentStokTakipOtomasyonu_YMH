using System.Security.Cryptography;
using DepoStokTakip.Business.Lojistik;
using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Tahmin;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Siparisler;

/// <summary>Tahminden gelen satın alma önerisi. Acik = verilmiş ama henüz yola çıkmamış sipariş miktarı.</summary>
public record SatinAlmaOnerisi(int UrunId, string Urun, decimal Stok, decimal Yoldaki, decimal Acik, int? KalanGun, decimal Miktar,
    int? TedarikciId, string Tedarikci, string Tasima);

/// <summary>
/// Satın alma döngüsü: öneri → sipariş (taslak) → onay → tedarikçi sevkiyatı (ASN) → mal kabul → kapanış.
/// Sevkiyat siparişe ASN numarasıyla bağlanır; mal kabul yapıldıkça siparişin karşılanan miktarı artar.
/// </summary>
public class SatinAlmaServisi(DepoDbContext db)
{
    private static readonly SiparisDurumu[] AcikDurumlar = [SiparisDurumu.Taslak, SiparisDurumu.Onaylandi, SiparisDurumu.KismenKarsilandi];

    public Task<List<SatinAlmaSiparisi>> ListeAsync(bool yalnizAcik = false, CancellationToken ct = default) =>
        db.Siparisler.OfType<SatinAlmaSiparisi>().AsNoTracking().Include(s => s.Cari).Include(s => s.Kalemler).ThenInclude(k => k.Urun)
            .Where(s => !yalnizAcik || AcikDurumlar.Contains(s.Durum)).OrderByDescending(s => s.Id).ToListAsync(ct);

    /// <summary>Stok, yoldaki mal ve açık siparişler düşüldükten sonra hâlâ gerekli olan alımlar.</summary>
    public async Task<List<SatinAlmaOnerisi>> OnerilerAsync(CancellationToken ct = default)
    {
        var tahminler = (await new TahminServisi(db, new HareketliOrtalamaModeli()).HesaplaAsync(ct: ct)).Where(t => t.OnerilenMiktar > 0).ToList();
        if (tahminler.Count == 0) return [];

        var yoldaAsn = await AcikSevkiyatlar().Where(s => s.AsnNo != null).Select(s => s.AsnNo!).ToListAsync(ct);
        var acik = (await ListeAsync(yalnizAcik: true, ct)).Where(s => !yoldaAsn.Contains(s.SiparisNo))
            .SelectMany(s => s.Kalemler).GroupBy(k => k.UrunId).ToDictionary(g => g.Key, g => g.Sum(k => Math.Max(0, k.KalanMiktar)));

        var idler = tahminler.Select(t => t.UrunId).ToList();
        // Her ipliğin en son hangi tedarikçiden alındığı
        var sonAlim = (await db.StokHareketleri.AsNoTracking().OfType<GirisHareketi>()
                .Where(h => h.TedarikciId != null && idler.Contains(h.UrunId))
                .GroupBy(h => new { h.UrunId, h.TedarikciId }).Select(g => new { g.Key.UrunId, g.Key.TedarikciId, Son = g.Max(h => h.Tarih) }).ToListAsync(ct))
            .GroupBy(x => x.UrunId).ToDictionary(g => g.Key, g => g.MaxBy(x => x.Son)!.TedarikciId);
        var tedarikciler = await db.Tedarikciler.AsNoTracking().Where(t => t.AktifMi).ToDictionaryAsync(t => t.Id, t => t.Unvan, ct);

        return tahminler.Select(t =>
            {
                var bekleyen = acik.GetValueOrDefault(t.UrunId);
                var tedarikci = sonAlim.GetValueOrDefault(t.UrunId) is { } id && tedarikciler.ContainsKey(id) ? id : (int?)null;
                return new SatinAlmaOnerisi(t.UrunId, t.UrunAdi, t.Stok, t.Yoldaki, bekleyen, t.KalanGun, Math.Max(0, t.OnerilenMiktar - bekleyen),
                    tedarikci, tedarikci is { } x ? tedarikciler[x] : "(seçilmemiş)", t.TasimaOnerisi);
            }).Where(o => o.Miktar > 0).ToList();
    }

    public async Task<Sonuc<SatinAlmaSiparisi>> OlusturAsync(int tedarikciId, IReadOnlyList<(int UrunId, decimal Kg)> kalemler,
        DateTime? istenenTarih = null, string? aciklama = null, CancellationToken ct = default)
    {
        if (!await db.Tedarikciler.AnyAsync(t => t.Id == tedarikciId && t.AktifMi, ct)) return Sonuc<SatinAlmaSiparisi>.Hata("Tedarikçi seçin.");
        if (kalemler.Count == 0 || kalemler.Any(k => k.Kg <= 0)) return Sonuc<SatinAlmaSiparisi>.Hata("Her kalemde sıfırdan büyük miktar olmalı.");
        var idler = kalemler.Select(k => k.UrunId).Distinct().ToList();
        var fiyatlar = await db.Urunler.Where(u => idler.Contains(u.Id) && u.AktifMi).ToDictionaryAsync(u => u.Id, u => u.BirimFiyat, ct);
        if (fiyatlar.Count != idler.Count) return Sonuc<SatinAlmaSiparisi>.Hata("Listede bulunamayan veya pasif ürün var.");

        var s = new SatinAlmaSiparisi
        {
            SiparisNo = $"SA-{DateTime.UtcNow:yyMMdd}-{RandomNumberGenerator.GetInt32(0x100000):X5}", CariId = tedarikciId,
            IstenenTarih = istenenTarih?.ToUniversalTime(), Aciklama = aciklama,
            // Aynı iplik iki kez eklendiyse tek kalemde toplanır
            Kalemler = kalemler.GroupBy(k => k.UrunId).Select(g => new SiparisKalemi { UrunId = g.Key, Miktar = g.Sum(k => k.Kg), BirimFiyat = fiyatlar[g.Key] }).ToList()
        };
        db.Siparisler.Add(s);
        new LogServisi(db).Ekle(null, "Satın alma", $"{s.SiparisNo} oluşturuldu · {s.Kalemler.Sum(k => k.Miktar):0.##} kg");
        await db.SaveChangesAsync(ct);
        return Sonuc<SatinAlmaSiparisi>.Tamam(s, $"{s.SiparisNo} taslak olarak kaydedildi.");
    }

    /// <summary>Seçilen önerileri tedarikçiye göre gruplayıp her tedarikçiye bir taslak sipariş açar.</summary>
    public async Task<Sonuc> OnerilerdenOlusturAsync(IReadOnlyList<SatinAlmaOnerisi> oneriler, CancellationToken ct = default)
    {
        var uygun = oneriler.Where(o => o.TedarikciId != null && o.Miktar > 0).ToList();
        if (uygun.Count == 0) return Sonuc.Hata("Seçilen önerilerde tedarikçi belli değil; \"Yeni sipariş\" ile elle oluşturun.");
        var nolar = new List<string>();
        foreach (var g in uygun.GroupBy(o => o.TedarikciId!.Value))
        {
            var sonuc = await OlusturAsync(g.Key, g.Select(o => (o.UrunId, o.Miktar)).ToList(), aciklama: "Stok tahmini önerisi", ct: ct);
            if (!sonuc.Basarili) return sonuc;
            nolar.Add(sonuc.Veri!.SiparisNo);
        }
        var atlanan = oneriler.Count - uygun.Count;
        return Sonuc.Tamam($"{nolar.Count} taslak sipariş açıldı: {string.Join(", ", nolar)}" + (atlanan > 0 ? $" · tedarikçisi belli olmayan {atlanan} öneri atlandı." : ""));
    }

    public async Task<Sonuc> OnaylaAsync(int id, CancellationToken ct = default)
    {
        var s = await BulAsync(id, ct);
        if (s is null) return Sonuc.Hata("Sipariş bulunamadı.");
        if (s.Durum != SiparisDurumu.Taslak) return Sonuc.Hata("Yalnız taslak sipariş onaylanır.");
        s.Durum = SiparisDurumu.Onaylandi;
        new LogServisi(db).Ekle(null, "Satın alma", $"{s.SiparisNo} onaylandı");
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{s.SiparisNo} onaylandı; tedarikçiye gönderilebilir.");
    }

    public async Task<Sonuc> IptalAsync(int id, CancellationToken ct = default)
    {
        var s = await BulAsync(id, ct);
        if (s is null) return Sonuc.Hata("Sipariş bulunamadı.");
        if (!AcikDurumlar.Contains(s.Durum)) return Sonuc.Hata("Kapanmış sipariş iptal edilemez.");
        if (s.Kalemler.Any(k => k.KarsilananMiktar > 0)) return Sonuc.Hata("Bir kısmı teslim alınmış sipariş iptal edilemez.");
        if (await AcikSevkiyatlar().AnyAsync(x => x.AsnNo == s.SiparisNo, ct)) return Sonuc.Hata("Siparişin yolda sevkiyatı var; önce sevkiyatı iptal edin.");
        s.Durum = SiparisDurumu.Iptal;
        new LogServisi(db).Ekle(null, "Satın alma", $"{s.SiparisNo} iptal edildi");
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{s.SiparisNo} iptal edildi.");
    }

    /// <summary>Tedarikçi malı yola çıkardı: kalan miktarlarla gelen sevkiyat (ASN) açılır, mal kabul ekranında beklenir.</summary>
    public async Task<Sonuc> SevkiyatOlusturAsync(int id, int aracId, decimal km, DateTime cikis, CancellationToken ct = default)
    {
        var s = await BulAsync(id, ct);
        if (s is null) return Sonuc.Hata("Sipariş bulunamadı.");
        if (s.Durum is not (SiparisDurumu.Onaylandi or SiparisDurumu.KismenKarsilandi)) return Sonuc.Hata("Sevkiyat için sipariş önce onaylanmalı.");
        if (await AcikSevkiyatlar().AnyAsync(x => x.AsnNo == s.SiparisNo, ct)) return Sonuc.Hata("Bu sipariş için zaten açık bir sevkiyat var.");
        var kalan = s.Kalemler.Where(k => k.KalanMiktar > 0).Select(k => (k.UrunId, k.KalanMiktar)).ToList();
        var depo = await db.DepoBinalari.Where(d => d.Id == (s.DepoId ?? db.AktifDepoId)).Select(d => d.Ad).FirstOrDefaultAsync(ct) ?? Firma.Ad;
        return await new SevkiyatServisi(db).OlusturAsync(new YeniSevkiyat(SevkiyatYonu.Gelen, aracId, s.CariId,
            string.IsNullOrWhiteSpace(s.Cari?.Sehir) ? s.Cari?.Unvan ?? "Tedarikçi" : s.Cari.Sehir, depo, km, cikis, s.SiparisNo, $"Satın alma {s.SiparisNo}", kalan), ct);
    }

    /// <summary>
    /// Mal kabulden çağrılır: sağlam gelen miktarı siparişe işler (hasarlı mal karşılanmış sayılmaz).
    /// Kaydetmeyi çağıran servis yapar; sevkiyat bir satın almaya bağlı değilse null döner.
    /// </summary>
    internal async Task<string?> KabulIsleAsync(string? asnNo, int urunId, decimal saglam, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(asnNo) || saglam <= 0) return null;
        var s = await db.Siparisler.OfType<SatinAlmaSiparisi>().Include(x => x.Kalemler).FirstOrDefaultAsync(x => x.SiparisNo == asnNo, ct);
        if (s?.Kalemler.FirstOrDefault(k => k.UrunId == urunId) is not { } kalem) return null;
        kalem.KarsilananMiktar += saglam;
        s.Durum = s.TamamenKarsilandiMi ? SiparisDurumu.Tamamlandi : SiparisDurumu.KismenKarsilandi;
        return s.Durum == SiparisDurumu.Tamamlandi ? $"{s.SiparisNo} siparişi tamamlandı." : $"{s.SiparisNo}: bu iplikten {Math.Max(0, kalem.KalanMiktar):#,##0.##} kg kaldı.";
    }

    private IQueryable<Sevkiyat> AcikSevkiyatlar() =>
        db.Sevkiyatlar.Where(x => x.Yon == SevkiyatYonu.Gelen && x.Durum != SevkiyatDurumu.Iptal && x.Durum != SevkiyatDurumu.Tamamlandi);

    private Task<SatinAlmaSiparisi?> BulAsync(int id, CancellationToken ct) =>
        db.Siparisler.OfType<SatinAlmaSiparisi>().Include(s => s.Kalemler).Include(s => s.Cari).FirstOrDefaultAsync(s => s.Id == id, ct);
}
