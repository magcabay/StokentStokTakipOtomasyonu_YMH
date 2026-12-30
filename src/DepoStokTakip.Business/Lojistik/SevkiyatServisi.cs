using DepoStokTakip.Entities.Stok;
using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Lojistik;

public record YeniSevkiyat(SevkiyatYonu Yon, int AracId, int? CariId, string Cikis, string Varis, decimal MesafeKm, DateTime CikisZamani,
    string? AsnNo, string? Notlar, IReadOnlyList<(int UrunId, decimal Kg)> Kalemler);

/// <summary>Sevkiyat listesi, durum geçişleri ve gecikme bildirimi.</summary>
public class SevkiyatServisi(DepoDbContext db)
{
    /// <summary>Bir sevkiyat gecikince tetiklenir (Observer): bildirim ve tahmin yenileme buna bağlanır.</summary>
    public event EventHandler<Sevkiyat>? SevkiyatGecikti;

    private IQueryable<Sevkiyat> Sorgu() => db.Sevkiyatlar
        .Include(s => s.TasimaAraci)
        .Include(s => s.Cari)
        .Include(s => s.Kalemler).ThenInclude(k => k.Urun)
        .Include(s => s.DurumGecmisi);

    public async Task<Sonuc> AracEkleAsync(TasimaAraci arac, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(arac.TasiyiciFirma) || arac.Tanim.Trim(' ', '/', '(', ')').Length == 0 || arac.Tanim.Trim() == "(AWB )")
            return Sonuc.Hata("Taşıyıcı firma ve araç bilgisi gerekli.");
        db.TasimaAraclari.Add(arac);
        new LogServisi(db).Ekle(null, "Taşıma aracı", arac.Tanim);
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{arac.Tanim} kaydedildi.");
    }

    /// <summary>Yeni sevkiyat; tahmini varışı aracın türü hesaplar (çok biçimlilik) ve yük kapasitesi denetlenir.</summary>
    public async Task<Sonuc> OlusturAsync(YeniSevkiyat y, CancellationToken ct = default)
    {
        var arac = await db.TasimaAraclari.FirstOrDefaultAsync(a => a.Id == y.AracId && a.AktifMi, ct);
        if (arac is null) return Sonuc.Hata("Araç seçin.");
        if (string.IsNullOrWhiteSpace(y.Cikis) || string.IsNullOrWhiteSpace(y.Varis) || y.MesafeKm <= 0) return Sonuc.Hata("Çıkış, varış ve mesafe gerekli.");
        if (y.Kalemler.Count == 0) return Sonuc.Hata("En az bir kalem ekleyin.");
        var toplam = y.Kalemler.Sum(k => k.Kg);
        if (toplam > arac.MaxYukKg) return Sonuc.Hata($"Yük {toplam:N0} kg; bu araç en fazla {arac.MaxYukKg:N0} kg taşır.");
        var cikisZamani = y.CikisZamani.ToUniversalTime();
        var varis = arac.TahminiVarisHesapla(cikisZamani, y.MesafeKm);
        var s = new Sevkiyat
        {
            SevkiyatNo = NumaraUretici.Uret("SVK")[..19], Yon = y.Yon, TasimaAraciId = arac.Id, CariId = y.CariId, CikisNoktasi = y.Cikis.Trim(),
            VarisNoktasi = y.Varis.Trim(), MesafeKm = y.MesafeKm, PlanlananCikis = cikisZamani, PlanlananVaris = varis, TahminiVaris = varis,
            AsnNo = string.IsNullOrWhiteSpace(y.AsnNo) ? null : y.AsnNo.Trim(), Notlar = y.Notlar,
            Kalemler = y.Kalemler.Select(k => new SevkiyatKalemi { UrunId = k.UrunId, BeklenenMiktar = k.Kg }).ToList()
        };
        db.Sevkiyatlar.Add(s);
        new LogServisi(db).Ekle(null, "Sevkiyat", $"{s.SevkiyatNo} oluşturuldu · {toplam:0.##} kg");
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{s.SevkiyatNo} oluşturuldu. Tahmini varış: {varis.ToLocalTime():dd.MM.yyyy HH:mm}");
    }

    /// <summary>Toplanmış siparişin mallarını bir araca yükleme planına bağlar (giden sevkiyat).</summary>
    public async Task<Sonuc> SiparistenAsync(string siparisNo, int aracId, string varis, decimal km, DateTime cikisZamani, CancellationToken ct = default)
    {
        var siparis = await db.Siparisler.AsNoTracking().FirstOrDefaultAsync(x => x.SiparisNo == siparisNo, ct);
        if (siparis is null) return Sonuc.Hata("Sipariş bulunamadı.");
        var not = $"Sipariş {siparisNo}";
        if (await db.Sevkiyatlar.AnyAsync(s => s.Notlar == not && s.Durum != SevkiyatDurumu.Iptal, ct))
            return Sonuc.Hata("Bu sipariş zaten bir sevkiyata bağlı.");
        var cikislar = await db.StokHareketleri.OfType<CikisHareketi>().Where(h => h.SiparisId == siparis.Id).ToListAsync(ct);
        if (cikislar.Count == 0) return Sonuc.Hata("Sipariş henüz toplanmadı.");
        var kalemler = cikislar.GroupBy(h => h.UrunId).Select(g => (g.Key, g.Sum(h => h.Miktar))).ToList();
        var cikisYeri = await db.DepoBinalari.Where(d => d.Id == db.AktifDepoId).Select(d => d.Ad).FirstOrDefaultAsync(ct) ?? Firma.Ad;
        return await OlusturAsync(new YeniSevkiyat(SevkiyatYonu.Giden, aracId, siparis.CariId, cikisYeri, varis, km, cikisZamani, null, not, kalemler), ct);
    }

    public Task<List<Sevkiyat>> ListeAsync(CancellationToken ct = default) =>
        Sorgu().AsNoTracking().Where(s => s.AktifMi).OrderBy(s => s.TahminiVaris).ToListAsync(ct);

    public async Task<Sonuc> DurumDegistirAsync(int sevkiyatId, SevkiyatDurumu yeni, int? kullaniciId, CancellationToken ct = default)
    {
        var s = await Sorgu().FirstOrDefaultAsync(x => x.Id == sevkiyatId, ct);
        if (s is null) return Sonuc.Hata("Sevkiyat bulunamadı.");
        if (!s.GecebilirMi(yeni)) return Sonuc.Hata("Bu durum geçişine izin verilmiyor.");

        s.DurumDegistir(yeni, DateTime.UtcNow, kullaniciId);
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{s.SevkiyatNo} güncellendi.");
    }

    public async Task<Sonuc> GecikmeBildirAsync(int sevkiyatId, TimeSpan ekSure, string? neden = null, CancellationToken ct = default)
    {
        if (ekSure <= TimeSpan.Zero) return Sonuc.Hata("Gecikme süresi sıfırdan büyük olmalı.");
        var s = await Sorgu().FirstOrDefaultAsync(x => x.Id == sevkiyatId, ct);
        if (s is null) return Sonuc.Hata("Sevkiyat bulunamadı.");
        if (s.Durum is SevkiyatDurumu.Tamamlandi or SevkiyatDurumu.Iptal)
            return Sonuc.Hata("Kapanmış sevkiyata gecikme girilemez.");

        s.GecikmeBildir(ekSure, neden);
        await db.SaveChangesAsync(ct);
        SevkiyatGecikti?.Invoke(this, s);
        BildirimMerkezi.Yayinla(this, $"{s.SevkiyatNo} gecikti: yeni tahmini varış {s.TahminiVaris.ToLocalTime():dd.MM HH:mm}");
        return Sonuc.Tamam($"{s.SevkiyatNo} için yeni tahmini varış kaydedildi.");
    }
}
