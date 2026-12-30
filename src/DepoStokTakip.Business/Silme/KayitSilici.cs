using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Ortak;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Silme;

public record PasifKayit(int Id, string Ad);

/// <summary>Arayüzün gördüğü ortak yüz: ne silindiğini bilmeden sorar, siler ve geri alır.</summary>
public interface IKayitSilici
{
    Task<Sonuc> SilmeSorusuAsync(int id, CancellationToken ct = default);
    Task<Sonuc> SilAsync(int id, CancellationToken ct = default);
    Task<List<PasifKayit>> PasiflerAsync(CancellationToken ct = default);
    Task<Sonuc> GeriAlAsync(int id, CancellationToken ct = default);
}

/// <summary>
/// Yanlış girilen veya artık kullanılmayan kaydı kaldırır (şablon metot).
/// Hiç kullanılmamış kayıt gerçekten silinir; geçmişi olan kayıt pasife alınır, böylece eski hareketler bozulmaz.
/// Alt sınıflar yalnız kendi kuralını anlatır: adı ne, silinmesine engel var mı, daha önce kullanıldı mı?
/// </summary>
public abstract class KayitSilici<T>(DepoDbContext db) : IKayitSilici where T : BaseEntity
{
    protected DepoDbContext Db { get; } = db;

    protected abstract string Ad(T kayit);
    protected abstract Task<string?> EngelAsync(T kayit, CancellationToken ct);
    protected abstract Task<bool> KullanildiMiAsync(T kayit, CancellationToken ct);

    protected virtual IQueryable<T> Kapsam => Db.Set<T>();
    protected virtual Task<string?> GeriAlmaEngeliAsync(T kayit, CancellationToken ct) => Task.FromResult<string?>(null);
    protected virtual string PasifAciklamasi => "Geçmiş kaydı olduğu için pasife alınacak; listelerden çıkar, eski işlemleri korunur.";
    protected virtual string PasifSonucu => "pasife alındı";
    protected virtual Task KaldirAsync(T kayit, CancellationToken ct) { Db.Set<T>().Remove(kayit); return Task.CompletedTask; }

    /// <summary>Kullanıcıya sorulacak metin: silme mi, pasife alma mı olacağı önceden söylenir.</summary>
    public async Task<Sonuc> SilmeSorusuAsync(int id, CancellationToken ct = default)
    {
        var k = await BulAsync(id, ct);
        if (k is null) return Sonuc.Hata("Kayıt bulunamadı.");
        if (await EngelAsync(k, ct) is { } engel) return Sonuc.Hata(engel);
        return Sonuc.Tamam(await KullanildiMiAsync(k, ct)
            ? $"{Ad(k)}\n\n{PasifAciklamasi}\n\nDevam edilsin mi?"
            : $"{Ad(k)}\n\nHiç kullanılmamış; kalıcı olarak silinecek ve geri alınamaz.\n\nSilinsin mi?");
    }

    public async Task<Sonuc> SilAsync(int id, CancellationToken ct = default)
    {
        var k = await BulAsync(id, ct);
        if (k is null) return Sonuc.Hata("Kayıt bulunamadı.");
        if (await EngelAsync(k, ct) is { } engel) return Sonuc.Hata(engel);
        var ad = Ad(k);
        if (!await KullanildiMiAsync(k, ct))
        {
            try
            {
                await KaldirAsync(k, ct);
                new LogServisi(Db).Ekle(null, "Kayıt silindi", ad);
                await Db.SaveChangesAsync(ct);
                return Sonuc.Tamam($"{ad} silindi.");
            }
            catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
            {
                // Tam bu sırada kullanılmaya başlandı: veritabanı silmeye izin vermez, pasife alınır
                Db.ChangeTracker.Clear();
                k = await BulAsync(id, ct);
                if (k is null) return Sonuc.Hata("Kayıt bulunamadı.");
            }
        }
        k.PasifeAl();
        k.GuncellemeTarihi = DateTime.UtcNow;
        new LogServisi(Db).Ekle(null, "Kayıt pasife alındı", ad);
        await Db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{ad} {PasifSonucu}.");
    }

    public async Task<List<PasifKayit>> PasiflerAsync(CancellationToken ct = default) =>
        (await Kapsam.AsNoTracking().Where(k => !k.AktifMi).ToListAsync(ct))
            .Select(k => new PasifKayit(k.Id, Ad(k))).OrderBy(k => k.Ad).ToList();

    public async Task<Sonuc> GeriAlAsync(int id, CancellationToken ct = default)
    {
        var k = await Kapsam.FirstOrDefaultAsync(x => x.Id == id && !x.AktifMi, ct);
        if (k is null) return Sonuc.Hata("Pasif kayıt bulunamadı.");
        if (await GeriAlmaEngeliAsync(k, ct) is { } engel) return Sonuc.Hata(engel);
        k.AktifEt();
        k.GuncellemeTarihi = DateTime.UtcNow;
        new LogServisi(Db).Ekle(null, "Kayıt geri alındı", Ad(k));
        await Db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{Ad(k)} yeniden etkin.");
    }

    private Task<T?> BulAsync(int id, CancellationToken ct) => Kapsam.FirstOrDefaultAsync(x => x.Id == id && x.AktifMi, ct);
}
