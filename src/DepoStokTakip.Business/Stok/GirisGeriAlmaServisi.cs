using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Stok;

public record GeriAlinabilirGiris(int Id, string HareketNo, DateTime Tarih, string Urun, string LotNo, decimal Miktar);

/// <summary>
/// Yanlış yapılan mal girişini düzeltir. Stok hareketi silinmez: aynı göze ters yönde düzeltme hareketi yazılır,
/// böylece hem stok doğru olur hem de kimin neyi geri aldığı izlenir.
/// </summary>
public class GirisGeriAlmaServisi(DepoDbContext db, StokHareketServisi stok)
{
    private const int GunSiniri = 30;

    /// <summary>Son 30 günün, henüz geri alınmamış ve sevkiyata bağlı olmayan girişleri.</summary>
    public async Task<List<GeriAlinabilirGiris>> ListeAsync(CancellationToken ct = default)
    {
        var sinir = DateTime.UtcNow.AddDays(-GunSiniri);
        return await db.StokHareketleri.AsNoTracking().OfType<GirisHareketi>()
            .Where(h => h.Tarih >= sinir && h.SevkiyatId == null
                && !db.StokHareketleri.OfType<SayimDuzeltmeHareketi>().Any(d => d.BelgeNo == h.HareketNo))
            .OrderByDescending(h => h.Tarih).Take(200)
            .Select(h => new GeriAlinabilirGiris(h.Id, h.HareketNo, h.Tarih, h.Urun!.Ad, h.LotNo, h.Miktar)).ToListAsync(ct);
    }

    public async Task<Sonuc> GeriAlAsync(int hareketId, int? kullaniciId, CancellationToken ct = default)
    {
        var giris = await db.StokHareketleri.AsNoTracking().OfType<GirisHareketi>().FirstOrDefaultAsync(h => h.Id == hareketId, ct);
        if (giris is null) return Sonuc.Hata("Mal girişi bulunamadı.");
        if (giris.SevkiyatId is not null)
            return Sonuc.Hata("Bu giriş bir sevkiyata bağlı. Farkı sayım ekranından düzeltin.");
        if (await db.StokHareketleri.OfType<SayimDuzeltmeHareketi>().AnyAsync(d => d.BelgeNo == giris.HareketNo, ct))
            return Sonuc.Hata("Bu giriş zaten geri alınmış.");

        var kayit = await db.StokKayitlari.FirstOrDefaultAsync(s => s.UrunId == giris.UrunId && s.GozId == giris.HedefGozId && s.LotNo == giris.LotNo, ct);
        if (kayit is null || kayit.KullanilabilirMiktar < giris.Miktar)
            return Sonuc.Hata("Bu girişteki malın bir kısmı taşınmış, çıkmış veya siparişe ayrılmış. Farkı sayım ekranından düzeltin.");

        var sonuc = await stok.UygulaAsync(new SayimDuzeltmeHareketi
        {
            UrunId = giris.UrunId, GozId = giris.HedefGozId, LotNo = giris.LotNo, Skt = giris.Skt, Miktar = giris.Miktar,
            SistemMiktari = kayit.Miktar, SayilanMiktar = kayit.Miktar - giris.Miktar, KullaniciId = kullaniciId,
            BelgeNo = giris.HareketNo, Aciklama = "Yanlış giriş geri alındı"
        }, ct);
        return sonuc.Basarili ? Sonuc.Tamam($"{giris.HareketNo} geri alındı: {giris.Miktar:#,##0.##} kg stoktan düşüldü.") : Sonuc.Hata(sonuc.Mesaj);
    }
}
