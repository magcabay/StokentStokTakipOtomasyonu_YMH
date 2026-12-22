using DepoStokTakip.DataAccess;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Örnek verinin tarihlerini bugüne taşır: son stok hareketi bugüne denk gelecek kadar gün, işlem tablolarındaki bütün
/// tarihlere eklenir. Miktarlar ve kayıtlar değişmez; günler arasındaki farklar korunur.
/// </summary>
static class TarihKaydirma
{
    private static readonly string[] Tablolar = ["StokHareketleri", "StokKayitlari", "StokRezervasyonlari", "Siparisler", "SiparisKalemleri",
        "Sevkiyatlar", "SevkiyatKalemleri", "SevkiyatDurumKayitlari", "RampaRandevulari", "DepoTransferleri", "SayimOturumlari", "SayimSatirlari"];

    public static async Task CalistirAsync(DepoDbContext db)
    {
        if (await db.DonemKapanislari.IgnoreQueryFilters().AnyAsync())
        {
            Console.WriteLine("Kapatılmış dönem var; kapanan ayların kaydı bozulmasın diye tarihler kaydırılmadı.");
            return;
        }
        var son = await db.StokHareketleri.IgnoreQueryFilters().MaxAsync(h => (DateTime?)h.Tarih);
        var saat = DepoStokTakip.Business.Pano.PanoServisi.TurkiyeSaati();   // gün, Türkiye saatine göre sayılır
        var gun = son is null ? 0 : (TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, saat).Date - TimeZoneInfo.ConvertTimeFromUtc(son.Value, saat).Date).Days;
        if (gun <= 0) { Console.WriteLine("Veri zaten güncel, tarih kaydırılmadı."); return; }

        await using var islem = await db.Database.BeginTransactionAsync();
        var alanlar = await db.Database.SqlQuery<string>($"""
            SELECT table_name || '.' || column_name AS "Value" FROM information_schema.columns
            WHERE table_schema = 'public' AND (data_type = 'date' OR data_type LIKE 'timestamp%') AND table_name = ANY({Tablolar})
            """).ToListAsync();
        foreach (var tablo in alanlar.Select(a => a.Split('.')).GroupBy(a => a[0], a => a[1]))
        {
            // Tablo ve sütun adları veritabanı kataloğundan gelir, kullanıcı girdisi değildir
            var sql = $"UPDATE \"{tablo.Key}\" SET " + string.Join(", ", tablo.Select(s => $"\"{s}\" = \"{s}\" + {gun} * INTERVAL '1 day'"));
            await db.Database.ExecuteSqlRawAsync(sql);
        }
        await islem.CommitAsync();
        Console.WriteLine($"Örnek verinin tarihleri {gun} gün ileri alındı; son hareket artık bugün.");
    }
}
