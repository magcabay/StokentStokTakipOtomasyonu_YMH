using DepoStokTakip.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Lokasyon;

public record Goz3B(string Kod, decimal X, decimal Y, decimal Z, decimal En, decimal Boy, decimal Derinlik,
    decimal Doluluk, bool Kritik, bool Soguk, List<string> Icerik);

/// <summary>3D sahne için her gözün konumu (metre), doluluğu ve içeriği.</summary>
public class Depo3BServisi(DepoDbContext db)
{
    public async Task<List<Goz3B>> GozlerAsync(CancellationToken ct = default)
    {
        var gozler = await db.Gozler.AsNoTracking().Include(g => g.Raf).ThenInclude(r => r!.Bolge)
            .Where(g => g.AktifMi).ToListAsync(ct);
        var kayitlar = (await db.StokKayitlari.AsNoTracking().Include(s => s.Urun).Where(s => s.Miktar > 0).ToListAsync(ct))
            .ToLookup(s => s.GozId);
        var toplamlar = kayitlar.SelectMany(g => g).GroupBy(s => s.UrunId).ToDictionary(g => g.Key, g => g.Sum(s => s.Miktar));

        return gozler.Select(g =>
        {
            var r = g.Raf!;
            var icerik = kayitlar[g.Id].ToList();
            var hacim = icerik.Sum(s => s.Miktar * s.Urun!.HacimDm3);
            return new Goz3B(g.Kod,
                r.KonumX + (g.Sira - 1) * r.GozGenislikM, (g.Kat - 1) * r.KatYukseklikM, r.KonumY,
                r.GozGenislikM, r.KatYukseklikM, r.DerinlikM,
                g.KapasiteDm3 <= 0 ? 0 : Math.Min(1, Math.Round(hacim / g.KapasiteDm3, 3)),
                icerik.Any(s => s.Urun!.MinStok > 0 && toplamlar[s.UrunId] < s.Urun.MinStok),
                r.Bolge?.Tip == Entities.Lokasyon.BolgeTipi.Soguk,
                icerik.Select(s => $"{s.Urun!.Ad}: {s.Miktar:0.##} {s.Urun.Birim}" + (s.LotNo.Length > 0 ? $" · lot {s.LotNo}" : "")).ToList());
        }).ToList();
    }
}
