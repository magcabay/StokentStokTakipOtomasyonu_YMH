using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.DataAccess;

/// <summary>
/// Kayıt, okunduktan sonra başka bir kullanıcı tarafından değiştirildi (xmin tuttu ama eşleşmedi).
/// Mesaj Türkçedir ve iç istisna taşımaz: ekranlar GetBaseException().Message ile doğrudan gösterebilir.
/// </summary>
public class EszamanliDegisiklikException(DbUpdateConcurrencyException kaynak)
    : DbUpdateConcurrencyException(MesajUret(kaynak), Array.Empty<Microsoft.EntityFrameworkCore.Update.IUpdateEntry>())
{
    private static string MesajUret(DbUpdateConcurrencyException ex)
    {
        var tur = ex.Entries.FirstOrDefault()?.Metadata.ClrType.Name switch
        {
            "StokKaydi" => "stok satırı",
            "SatisSiparisi" or "SatinAlmaSiparisi" => "sipariş",
            _ => "kayıt"
        };
        return $"Bu {tur} siz işlem yaparken başka bir kullanıcı tarafından değiştirildi. İşleminiz kaydedilmedi; ekranı yenileyip tekrar deneyin.";
    }
}
