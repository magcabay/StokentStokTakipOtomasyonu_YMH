using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Ortak;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Ortak;

public record LogSatiri(DateTime Zaman, string Kullanici, string Islem, string Detay);

/// <summary>Kim, ne zaman, ne yaptı.</summary>
public class LogServisi(DepoDbContext db)
{
    /// <summary>Kayıt, çağıran servisin SaveChanges'i ile birlikte yazılır.</summary>
    public void Ekle(int? kullaniciId, string islem, string detay) =>
        db.IslemLoglari.Add(new IslemLogu { KullaniciId = kullaniciId ?? Oturumdaki, Islem = islem, Detay = detay });

    public async Task YazAsync(int? kullaniciId, string islem, string detay, CancellationToken ct = default)
    {
        Ekle(kullaniciId, islem, detay);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Arayüz giriş yapan kullanıcıyı buraya yazar; servisler ayrıca parametre taşımak zorunda kalmaz.</summary>
    public static int? Oturumdaki { get => DepoDbContext.IslemYapanKullaniciId; set => DepoDbContext.IslemYapanKullaniciId = value; }

    public async Task<List<LogSatiri>> ListeAsync(int adet = 500, CancellationToken ct = default)
    {
        var loglar = await db.IslemLoglari.AsNoTracking().OrderByDescending(l => l.Id).Take(adet).ToListAsync(ct);
        var adlar = await db.Kullanicilar.AsNoTracking().ToDictionaryAsync(k => k.Id, k => k.AdSoyad, ct);
        return loglar.Select(l => new LogSatiri(l.Tarih.ToLocalTime(),
            l.KullaniciId is { } id && adlar.TryGetValue(id, out var ad) ? ad : "-", l.Islem, l.Detay ?? "")).ToList();
    }
}

/// <summary>Observer: iş katmanındaki olaylar (kritik stok, geciken sevkiyat) arayüze buradan duyurulur.</summary>
public static class BildirimMerkezi
{
    public static event EventHandler<string>? Yayinlandi;
    public static void Yayinla(object kaynak, string mesaj) => Yayinlandi?.Invoke(kaynak, mesaj);
}
