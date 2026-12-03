using DepoStokTakip.Entities.Stok;
using DepoStokTakip.Entities.Urunler;
using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Stok;

public record ToplamaAdimi(int GozId, string GozKodu, string LotNo, DateOnly? Skt, decimal Miktar);

/// <summary>
/// Bir ürünün istenen miktarını hangi gözlerden alacağını planlar.
/// FEFO: son kullanma tarihi en yakın olan önce çıkar; SKT yoksa FIFO (önce giren önce çıkar).
/// </summary>
public class ToplamaPlanlayici(DepoDbContext db)
{
    public async Task<Sonuc<List<ToplamaAdimi>>> PlanlaAsync(int urunId, decimal miktar, CancellationToken ct = default)
    {
        if (miktar <= 0) return Sonuc<List<ToplamaAdimi>>.Hata("Miktar sıfırdan büyük olmalı.");

        var kayitlar = await db.StokKayitlari
            .Include(s => s.Goz)
            .Where(s => s.UrunId == urunId && s.Miktar > s.RezerveMiktar && !s.Goz!.Kilitli
                        && s.Goz.Raf!.Bolge!.Tip != Entities.Lokasyon.BolgeTipi.Iade)   // karantinadaki mal toplanmaz
            .ToListAsync(ct);

        IEnumerable<StokKaydi> sirali = kayitlar
            .OrderBy(s => s.Skt ?? DateOnly.MaxValue)   // FEFO
            .ThenBy(s => s.OlusturmaTarihi)             // FIFO
            .ThenBy(s => s.Goz!.Tip);                   // eşitse önce toplama gözü

        // İplikte lot karışırsa kumaşta renk/ton farkı (abraj) çıkar: tek lot yetiyorsa sadece o lottan toplanır
        var uyari = "";
        if (await db.Urunler.FirstOrDefaultAsync(u => u.Id == urunId, ct) is IplikUrunu)
        {
            var liste = sirali.ToList();
            var tekLot = liste.GroupBy(s => s.LotNo).FirstOrDefault(g => g.Sum(s => s.KullanilabilirMiktar) >= miktar);
            if (tekLot is not null) sirali = liste.Where(s => s.LotNo == tekLot.Key).OrderBy(s => s.OlusturmaTarihi);
            else
            {
                sirali = liste.OrderBy(s => s.OlusturmaTarihi);
                if (liste.Select(s => s.LotNo).Distinct().Count() > 1) uyari = "Tek lot yetmiyor: farklı lot karışacak.";
            }
        }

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
}
