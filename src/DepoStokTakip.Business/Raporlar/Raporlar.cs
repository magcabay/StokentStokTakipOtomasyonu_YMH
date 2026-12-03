using System.Data;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Raporlar;

/// <summary>Tüm raporların ortak tabanı. Yeni rapor eklemek için bundan türetmek yeterli.</summary>
public abstract class Rapor
{
    public abstract string Ad { get; }
    public abstract string Aciklama { get; }
    public abstract Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default);

    protected static DataTable Tablo(params (string Ad, Type Tip)[] sutunlar)
    {
        var t = new DataTable();
        foreach (var (ad, tip) in sutunlar) t.Columns.Add(ad, tip);
        return t;
    }
}

public class StokDurumRaporu : Rapor
{
    public override string Ad => "Stok durumu";
    public override string Aciklama => "Ürün bazında miktar, minimum seviye ve stok değeri.";

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var t = Tablo(("SKU", typeof(string)), ("Ürün", typeof(string)), ("Kategori", typeof(string)),
            ("Miktar", typeof(decimal)), ("Minimum", typeof(decimal)), ("Değer (₺)", typeof(decimal)), ("Durum", typeof(string)));
        foreach (var s in await new StokSorguServisi(db).ListeAsync(ct))
            t.Rows.Add(s.Sku, s.Ad, s.Kategori, s.Miktar, s.MinStok, s.Deger,
                s.Durum switch { StokDurumu.Tukendi => "Tükendi", StokDurumu.Kritik => "Kritik", StokDurumu.Azaliyor => "Azalıyor", _ => "Normal" });
        return t;
    }
}

public class HareketRaporu : Rapor
{
    public override string Ad => "Hareket dökümü";
    public override string Aciklama => "Son 30 günün tüm stok hareketleri.";

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var baslangic = DateTime.UtcNow.AddDays(-30);
        var hareketler = await db.StokHareketleri.AsNoTracking().Include(h => h.Urun)
            .Where(h => h.Tarih >= baslangic).OrderByDescending(h => h.Tarih).ToListAsync(ct);
        var t = Tablo(("Tarih", typeof(DateTime)), ("Hareket no", typeof(string)), ("İşlem", typeof(string)),
            ("Ürün", typeof(string)), ("Miktar", typeof(decimal)));
        foreach (var h in hareketler)
            t.Rows.Add(h.Tarih.ToLocalTime(), h.HareketNo, h.Tur.ToString(), h.Urun?.Ad, h.Miktar);
        return t;
    }
}

/// <summary>Çıkış değerine göre: ilk %80 A, sonraki %15 B, kalanı C sınıfı.</summary>
public class AbcRaporu : Rapor
{
    public override string Ad => "ABC analizi";
    public override string Aciklama => "Son 30 günde en çok ciro yapan ürünler (A en önemli).";

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var baslangic = DateTime.UtcNow.AddDays(-30);
        var cikislar = await db.StokHareketleri.AsNoTracking().OfType<CikisHareketi>().Include(h => h.Urun)
            .Where(h => h.Tarih >= baslangic).ToListAsync(ct);
        var urunler = cikislar.GroupBy(h => h.UrunId)
            .Select(g => (g.First().Urun!.Ad, Miktar: g.Sum(h => h.Miktar), Deger: g.Sum(h => h.Miktar * h.Urun!.BirimFiyat)))
            .OrderByDescending(u => u.Deger).ToList();

        var t = Tablo(("Sınıf", typeof(string)), ("Ürün", typeof(string)), ("Çıkan miktar", typeof(decimal)),
            ("Çıkış değeri (₺)", typeof(decimal)), ("Pay (%)", typeof(decimal)));
        var toplam = urunler.Sum(u => u.Deger);
        decimal birikim = 0;
        foreach (var u in urunler)
        {
            t.Rows.Add(Sinif(toplam == 0 ? 1 : birikim / toplam), u.Ad, u.Miktar, u.Deger,
                toplam == 0 ? 0 : Math.Round(100 * u.Deger / toplam, 1));
            birikim += u.Deger;
        }
        return t;
    }

    /// <summary>Üründen ÖNCEKİ birikimli paya göre sınıf.</summary>
    public static string Sinif(decimal oncekiPay) => oncekiPay < 0.80m ? "A" : oncekiPay < 0.95m ? "B" : "C";
}
