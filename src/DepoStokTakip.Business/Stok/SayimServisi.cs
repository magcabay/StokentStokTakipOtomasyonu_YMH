using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Sayim;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Stok;

/// <summary>Döngüsel sayım: bir koridorun listesi çıkarılır, sayılan kg girilir, farklar düzeltme hareketi olur.</summary>
public class SayimServisi(DepoDbContext db, StokHareketServisi stok)
{
    public Task<SayimOturumu?> AcikOturumAsync(CancellationToken ct = default) =>
        db.SayimOturumlari.AsNoTracking()
            .Include(o => o.Satirlar).ThenInclude(s => s.Goz)
            .Include(o => o.Satirlar).ThenInclude(s => s.Urun)
            .Where(o => o.Durum == SayimDurumu.Acik).OrderByDescending(o => o.Id).FirstOrDefaultAsync(ct);

    public async Task<Sonuc> BaslatAsync(string koridor, CancellationToken ct = default)
    {
        if (await db.SayimOturumlari.AnyAsync(o => o.Durum == SayimDurumu.Acik, ct))
            return Sonuc.Hata("Açık bir sayım var; önce onu tamamlayın veya iptal edin.");
        var kayitlar = await db.StokKayitlari.Where(s => s.Miktar > 0 && s.Goz!.Raf!.Koridor == koridor).ToListAsync(ct);
        if (kayitlar.Count == 0) return Sonuc.Hata($"{koridor} koridorunda sayılacak stok yok.");

        db.SayimOturumlari.Add(new SayimOturumu
        {
            SayimNo = NumaraUretici.Uret("SAY"), Tip = SayimTipi.Dongusel,
            Satirlar = kayitlar.Select(k => new SayimSatiri { GozId = k.GozId, UrunId = k.UrunId, LotNo = k.LotNo, SistemMiktari = k.Miktar }).ToList()
        });
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{koridor} koridoru için {kayitlar.Count} satırlık sayım açıldı.");
    }

    public async Task<Sonuc> SayAsync(int satirId, decimal miktar, int? kullaniciId, CancellationToken ct = default)
    {
        if (miktar < 0) return Sonuc.Hata("Sayılan miktar eksi olamaz.");
        var satir = await db.SayimSatirlari.Include(s => s.SayimOturumu).FirstOrDefaultAsync(s => s.Id == satirId, ct);
        if (satir?.SayimOturumu?.Durum != SayimDurumu.Acik) return Sonuc.Hata("Açık sayım satırı bulunamadı.");
        satir.SayilanMiktar = miktar;
        satir.SayanKullaniciId = kullaniciId;
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam();
    }

    /// <summary>Sayılmayan satırlara dokunulmaz. Fark, uygulama anındaki stok üzerinden hesaplanır.</summary>
    public async Task<Sonuc> TamamlaAsync(int oturumId, int? kullaniciId, CancellationToken ct = default)
    {
        var satirlar = await db.SayimSatirlari.AsNoTracking()
            .Where(s => s.SayimOturumuId == oturumId && s.SayimOturumu!.Durum == SayimDurumu.Acik).ToListAsync(ct);
        if (!satirlar.Any(s => s.SayilanMiktar is not null)) return Sonuc.Hata("Henüz sayılmış satır yok.");

        var duzeltilen = 0;
        foreach (var s in satirlar.Where(s => s.SayilanMiktar is not null && s.Fark != 0))
        {
            var guncel = await db.StokKayitlari.Where(k => k.UrunId == s.UrunId && k.GozId == s.GozId && k.LotNo == s.LotNo)
                .Select(k => k.Miktar).FirstOrDefaultAsync(ct);
            if (guncel == s.SayilanMiktar) continue;
            var sonuc = await stok.UygulaAsync(new SayimDuzeltmeHareketi
            {
                UrunId = s.UrunId, GozId = s.GozId, LotNo = s.LotNo, SistemMiktari = guncel, SayilanMiktar = s.SayilanMiktar!.Value,
                Miktar = Math.Abs(s.SayilanMiktar!.Value - guncel), SayimOturumuId = oturumId, KullaniciId = kullaniciId
            }, ct);
            if (!sonuc.Basarili) return Sonuc.Hata(sonuc.Mesaj);
            duzeltilen++;
        }
        await KapatAsync(oturumId, SayimDurumu.Tamamlandi, ct);
        return Sonuc.Tamam($"Sayım tamamlandı, {duzeltilen} satırda stok düzeltildi.");
    }

    public async Task KapatAsync(int oturumId, SayimDurumu durum, CancellationToken ct = default)
    {
        var o = await db.SayimOturumlari.FirstAsync(x => x.Id == oturumId, ct);
        o.Durum = durum;
        o.Bitis = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}
