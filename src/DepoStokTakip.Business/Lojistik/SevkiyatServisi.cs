using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Lojistik;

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
