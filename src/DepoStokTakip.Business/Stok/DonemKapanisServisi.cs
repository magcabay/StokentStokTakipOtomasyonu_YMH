using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Raporlar;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Sayim;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Stok;

/// <summary>
/// Ay sonu kapanışı: dönem envanterini arşive yazar ve kapanış tarihinden önceye hareket girişini kilitler.
/// Kapanış aktif depo için yapılır; tüm depolar görünümünde şirket geneli kapanır.
/// </summary>
public class DonemKapanisServisi(DepoDbContext db)
{
    /// <summary>Bir dönem kapandığında haber verir (ör. uyarı ve işlem günlüğü için).</summary>
    public event EventHandler<DonemKapanisi>? Kapandi;

    public Task<List<DonemKapanisi>> KapanislarAsync(CancellationToken ct = default) =>
        db.DonemKapanislari.AsNoTracking().OrderByDescending(k => k.Yil).ThenByDescending(k => k.Ay).ToListAsync(ct);

    /// <summary>Bu depoya (veya şirket geneline) uygulanan en son kapanış tarihi; yoksa null.</summary>
    public static async Task<DateTime?> KilitTarihiAsync(DepoDbContext db, int? depoId, CancellationToken ct = default) =>
        await db.DonemKapanislari.IgnoreQueryFilters().Where(k => k.DepoId == null || k.DepoId == depoId)
            .Select(k => (DateTime?)k.Bitis).MaxAsync(ct);

    /// <summary>Kapatılabilecek ilk ay: son kapanıştan sonraki ay, hiç kapanış yoksa geçen ay.</summary>
    public async Task<(int Yil, int Ay)> SiradakiDonemAsync(DateTime simdi, CancellationToken ct = default)
    {
        var son = await KilitTarihiAsync(db, db.AktifDepoId, ct);
        var ay = son is { } s ? s.ToLocalTime() : new DateTime(simdi.Year, simdi.Month, 1).AddMonths(-1);
        return (ay.Year, ay.Month);
    }

    public async Task<Sonuc<DonemKapanisi>> KapatAsync(int yil, int ay, int? kullaniciId, DateTime? simdi = null, CancellationToken ct = default)
    {
        if (ay is < 1 or > 12) return Sonuc<DonemKapanisi>.Hata("Ay 1 ile 12 arasında olmalı.");
        var baslangic = new DateTime(yil, ay, 1, 0, 0, 0, DateTimeKind.Local);
        var bitis = baslangic.AddMonths(1);
        if (bitis > (simdi ?? DateTime.Now)) return Sonuc<DonemKapanisi>.Hata($"{ay:00}.{yil} henüz bitmedi; yalnız biten aylar kapatılabilir.");

        var depoId = db.AktifDepoId;
        var kilit = await KilitTarihiAsync(db, depoId, ct);
        if (kilit is { } k && bitis.ToUniversalTime() <= k)
            return Sonuc<DonemKapanisi>.Hata($"{ay:00}.{yil} zaten kapalı (son kapanış {k.ToLocalTime().AddDays(-1):MM.yyyy}).");
        if (kilit is { } k2 && baslangic.ToUniversalTime() > k2)
            return Sonuc<DonemKapanisi>.Hata($"Dönemler sırayla kapatılır: önce {k2.ToLocalTime():MM.yyyy} kapatılmalı.");
        if (await db.SayimOturumlari.AnyAsync(o => o.Durum == SayimDurumu.Acik && o.Baslangic < bitis.ToUniversalTime(), ct))
            return Sonuc<DonemKapanisi>.Hata("Bu döneme ait açık sayım var; önce sayımı tamamlayın veya iptal edin.");

        var kapanis = new DonemKapanisi
        {
            DepoId = depoId, Yil = yil, Ay = ay, Baslangic = baslangic.ToUniversalTime(), Bitis = bitis.ToUniversalTime(),
            KapatanKullaniciId = kullaniciId,
            Satirlar = await DonemRaporu.HesaplaAsync(db, baslangic.ToUniversalTime(), bitis.ToUniversalTime(), ct)
        };
        db.DonemKapanislari.Add(kapanis);
        await db.SaveChangesAsync(ct);
        Kapandi?.Invoke(this, kapanis);
        return Sonuc<DonemKapanisi>.Tamam(kapanis,
            $"{kapanis.Ad} dönemi kapatıldı: {kapanis.Satirlar.Count} iplik arşivlendi, bu tarihten önceye hareket girilemez.");
    }
}
