using DepoStokTakip.Entities.Stok;
using DepoStokTakip.Entities.Urunler;
using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Stok;

public record ToplamaAdimi(int GozId, string GozKodu, string LotNo, DateOnly? Skt, decimal Miktar);

/// <summary>
/// Bir ürünün istenen miktarını hangi gözlerden alacağını planlar. Sıralamayı seçilen
/// <see cref="LotSecimStratejisi"/> verir (varsayılan FEFO). İplikte iki kural daha uygulanır:
/// tek lot yetiyorsa yalnız o lottan toplanır (abraj), müşterinin önceki boya partisi varsa o lot önce gelir.
/// </summary>
public class ToplamaPlanlayici(DepoDbContext db, LotSecimStratejisi? strateji = null)
{
    public LotSecimStratejisi Strateji { get; } = strateji ?? LotSecimStratejisi.Secili;

    /// <param name="tercihLot">Müşterinin daha önce aldığı lot (boya partisi devamlılığı); yoksa null.</param>
    public async Task<Sonuc<List<ToplamaAdimi>>> PlanlaAsync(int urunId, decimal miktar, CancellationToken ct = default, string? tercihLot = null)
    {
        if (miktar <= 0) return Sonuc<List<ToplamaAdimi>>.Hata("Miktar sıfırdan büyük olmalı.");

        var kayitlar = await db.StokKayitlari
            .Include(s => s.Goz).ThenInclude(g => g!.Raf)
            .Where(s => s.UrunId == urunId && s.Miktar > s.RezerveMiktar && !s.Goz!.Kilitli
                        && s.Goz.Raf!.Bolge!.Tip != Entities.Lokasyon.BolgeTipi.Iade)   // karantinadaki mal toplanmaz
            .ToListAsync(ct);

        IEnumerable<StokKaydi> sirali = Strateji.Sirala(kayitlar);
        var uyari = "";
        if (await db.Urunler.FirstOrDefaultAsync(u => u.Id == urunId, ct) is IplikUrunu)
            (sirali, uyari) = LotKurali(sirali.ToList(), miktar, tercihLot);

        var plan = new List<ToplamaAdimi>();
        var kalan = miktar;
        foreach (var s in sirali)
        {
            if (kalan <= 0) break;
            var al = Math.Min(kalan, s.KullanilabilirMiktar);
            plan.Add(new ToplamaAdimi(s.GozId, s.Goz!.Kod, s.LotNo, s.Skt, al));
            kalan -= al;
        }

        return kalan > 0
            ? Sonuc<List<ToplamaAdimi>>.Hata($"Yetersiz stok: {miktar - kalan} karşılanabiliyor, {kalan} eksik.")
            : Sonuc<List<ToplamaAdimi>>.Tamam(plan, uyari);
    }

    /// <summary>Müşterinin bu üründen en son aldığı lot (boya partisi devamlılığı için); hiç almadıysa null.</summary>
    public static Task<string?> OncekiLotAsync(DepoDbContext db, int? musteriId, int urunId, CancellationToken ct = default) =>
        musteriId is null ? Task.FromResult<string?>(null)
            : db.StokHareketleri.AsNoTracking().OfType<CikisHareketi>()
                .Where(h => h.MusteriId == musteriId && h.UrunId == urunId && h.LotNo != "")
                .OrderByDescending(h => h.Tarih).Select(h => (string?)h.LotNo).FirstOrDefaultAsync(ct);

    /// <summary>
    /// İplikte lot karışırsa kumaşta renk/ton farkı (abraj) çıkar. Sıra: müşterinin önceki boya partisi yetiyorsa o;
    /// yoksa strateji sırasında ilk yeten tek lot; hiçbiri yetmiyorsa en az sayıda lot karışsın diye büyük lotlar önce.
    /// </summary>
    public static (IEnumerable<StokKaydi> Sira, string Uyari) LotKurali(List<StokKaydi> sirali, decimal miktar, string? tercihLot)
    {
        var lotlar = sirali.GroupBy(s => s.LotNo).ToList();   // GroupBy ilk görülme sırasını korur: strateji sırası
        decimal Toplam(IGrouping<string, StokKaydi> g) => g.Sum(s => s.KullanilabilirMiktar);

        if (!string.IsNullOrEmpty(tercihLot) && lotlar.FirstOrDefault(g => g.Key == tercihLot) is { } onceki)
        {
            if (Toplam(onceki) >= miktar) return (onceki, $"Boya partisi devam: müşterinin önceki lotu {tercihLot}.");
            // Önceki lot yetmiyor: önce o bitirilir, kalanı en büyük lotlardan
            var sira = onceki.Concat(lotlar.Where(g => g.Key != tercihLot).OrderByDescending(Toplam).SelectMany(g => g));
            return (sira, $"Müşterinin önceki boya partisi ({tercihLot}) yetmiyor: {Toplam(onceki):0.##} kg var, kalan farklı lottan gidecek. Müşteriye bildirin.");
        }
        var tekLot = lotlar.FirstOrDefault(g => Toplam(g) >= miktar);
        if (tekLot is not null)
        {
            var not = !string.IsNullOrEmpty(tercihLot) ? $"Müşterinin önceki lotu ({tercihLot}) stokta yok: yeni boya partisi {tekLot.Key} gidecek." : "";
            return (tekLot, not);
        }
        var karisik = lotlar.OrderByDescending(Toplam).SelectMany(g => g);
        return (karisik, lotlar.Count > 1 ? "Tek lot yetmiyor: farklı lot karışacak." : "");
    }
}
