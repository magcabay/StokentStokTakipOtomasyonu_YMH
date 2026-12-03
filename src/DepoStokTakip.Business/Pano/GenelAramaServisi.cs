using DepoStokTakip.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Pano;

public enum AramaSonucTuru { Urun = 1, Goz = 2, Sevkiyat = 3, Cari = 4 }

public record AramaSonucu(AramaSonucTuru Tur, int Id, string Baslik, string Aciklama);

/// <summary>Üst çubuktaki tek arama kutusu (Ctrl+K): ürün, göz, sevkiyat ve cari aynı anda aranır.</summary>
public class GenelAramaServisi(DepoDbContext db)
{
    public async Task<List<AramaSonucu>> AraAsync(string metin, int turBasinaEnFazla = 5, CancellationToken ct = default)
    {
        metin = (metin ?? "").Trim();
        if (metin.Length < 2) return [];
        var desen = $"%{metin}%";
        var n = turBasinaEnFazla;

        var urunler = await db.Urunler.Where(u => u.AktifMi &&
                (EF.Functions.ILike(u.Ad, desen) || EF.Functions.ILike(u.Sku, desen) || u.Barkod == metin))
            .Take(n).Select(u => new AramaSonucu(AramaSonucTuru.Urun, u.Id, u.Ad, u.Sku)).ToListAsync(ct);

        var gozler = await db.Gozler.Where(g => g.AktifMi && (EF.Functions.ILike(g.Kod, desen) || g.Barkod == metin))
            .Take(n).Select(g => new AramaSonucu(AramaSonucTuru.Goz, g.Id, g.Kod, "Göz")).ToListAsync(ct);

        var sevkiyatlar = await db.Sevkiyatlar.Where(s => s.AktifMi &&
                (EF.Functions.ILike(s.SevkiyatNo, desen) || (s.AsnNo != null && EF.Functions.ILike(s.AsnNo, desen))))
            .Take(n).Select(s => new AramaSonucu(AramaSonucTuru.Sevkiyat, s.Id, s.SevkiyatNo, s.CikisNoktasi + " → " + s.VarisNoktasi))
            .ToListAsync(ct);

        var cariler = await db.Cariler.Where(c => c.AktifMi && (EF.Functions.ILike(c.Unvan, desen) || EF.Functions.ILike(c.Kod, desen)))
            .Take(n).Select(c => new AramaSonucu(AramaSonucTuru.Cari, c.Id, c.Unvan, c.Kod)).ToListAsync(ct);

        return [.. urunler, .. gozler, .. sevkiyatlar, .. cariler];
    }
}
