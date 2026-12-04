using System.Text.RegularExpressions;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Ortak;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Ortak;

public record DegisiklikSatiri(DateTime Tarih, string Kullanici, string Varlik, string Kayit, string Islem, string Alan, string Eski, string Yeni);

/// <summary>İşlem izini (alan bazında eski → yeni) okur; yazma işini DbContext kendiliğinden yapar.</summary>
public partial class DegisiklikServisi(DepoDbContext db)
{
    private static readonly Dictionary<string, string> VarlikAdlari = new()
    {
        ["Urun"] = "Ürün", ["IplikUrunu"] = "İplik", ["Kategori"] = "Ürün grubu", ["Musteri"] = "Müşteri", ["Tedarikci"] = "Tedarikçi",
        ["Kullanici"] = "Kullanıcı", ["SatisSiparisi"] = "Satış siparişi", ["SatinAlmaSiparisi"] = "Satın alma siparişi",
        ["SiparisKalemi"] = "Sipariş kalemi", ["Sevkiyat"] = "Sevkiyat"
    };

    private static readonly Dictionary<string, string> AlanAdlari = new()
    {
        ["AktifMi"] = "Aktif", ["Unvan"] = "Ünvan", ["Sku"] = "Stok kodu", ["MinStok"] = "Min. stok", ["MaxStok"] = "Maks. stok",
        ["KarsilananMiktar"] = "Karşılanan", ["Oncelik"] = "Öncelik", ["Durum"] = "Durum", ["IstenenTarih"] = "İstenen tarih",
        ["TahminiVaris"] = "Tahmini varış", ["BirimFiyat"] = "Birim fiyat"
    };

    /// <summary>"MinStok" → "Min stok" gibi okunur alan adı.</summary>
    public static string AlanAdi(string alan) =>
        alan.Length == 0 ? "" : AlanAdlari.TryGetValue(alan, out var ad) ? ad : BuyukHarf().Replace(alan, m => " " + m.Value.ToLowerInvariant()).Trim();

    public static string VarlikAdi(string varlik) =>
        VarlikAdlari.TryGetValue(varlik, out var ad) ? ad : varlik.EndsWith("Deposu") || varlik.Contains("Merkez") || varlik.Contains("Antrepo") ? "Depo" : varlik;

    public static string IslemAdi(DegisiklikTuru t) => t switch
    {
        DegisiklikTuru.Ekleme => "Eklendi", DegisiklikTuru.Silme => "Silindi", _ => "Değişti"
    };

    /// <summary>Bir kaydın tüm geçmişi, en yenisi üstte.</summary>
    public Task<List<DegisiklikSatiri>> GecmisAsync(object varlik, CancellationToken ct = default) =>
        varlik is BaseEntity b ? ListeleAsync(db.DegisiklikKayitlari.Where(d => d.Varlik == varlik.GetType().Name && d.KayitId == b.Id), 1000, ct)
                               : Task.FromResult(new List<DegisiklikSatiri>());

    /// <summary>Sınıf adlarından biriyle (ör. Urun ve IplikUrunu) ve kimlikle bir kaydın geçmişi.</summary>
    public Task<List<DegisiklikSatiri>> GecmisAsync(int id, params string[] varliklar) =>
        ListeleAsync(db.DegisiklikKayitlari.Where(d => d.KayitId == id && varliklar.Contains(d.Varlik)), 1000, ct: default);

    public Task<List<DegisiklikSatiri>> SonAsync(int adet = 1000, CancellationToken ct = default) =>
        ListeleAsync(db.DegisiklikKayitlari, adet, ct);

    private async Task<List<DegisiklikSatiri>> ListeleAsync(IQueryable<DegisiklikKaydi> sorgu, int adet, CancellationToken ct)
    {
        var liste = await sorgu.AsNoTracking().OrderByDescending(d => d.Id).Take(adet).ToListAsync(ct);
        var adlar = await db.Kullanicilar.AsNoTracking().ToDictionaryAsync(k => k.Id, k => k.AdSoyad, ct);
        return liste.Select(d => new DegisiklikSatiri(d.Tarih.ToLocalTime(),
            d.KullaniciId is { } id && adlar.TryGetValue(id, out var ad) ? ad : "-",
            VarlikAdi(d.Varlik), d.KayitAdi, IslemAdi(d.Tur), AlanAdi(d.Alan), d.EskiDeger ?? "", d.YeniDeger ?? "")).ToList();
    }

    [GeneratedRegex("(?<!^)[A-ZÇĞİÖŞÜ]")]
    private static partial Regex BuyukHarf();
}
