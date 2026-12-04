using System.Globalization;
using DepoStokTakip.Entities.Ortak;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace DepoStokTakip.DataAccess;

/// <summary>
/// İşlem izi: <see cref="IDenetlenir"/> varlıklardaki değişiklikler kaydetme anında yakalanır,
/// kayıt yazıldıktan sonra (yeni kayıtların Id'si belli olunca) eski/yeni değerleriyle eklenir.
/// Servislerin ayrıca bir şey yapması gerekmez.
/// </summary>
public partial class DepoDbContext
{
    /// <summary>İşlemi yapan kullanıcı (arayüz girişte yazar).</summary>
    public static int? IslemYapanKullaniciId { get; set; }

    /// <summary>Toplu örnek veri kurulumunda kapatılır; binlerce "eklendi" satırı yazılmasın.</summary>
    public bool DenetimAcik { get; set; } = true;

    /// <summary>Şifre ve teknik alanlar ize yazılmaz.</summary>
    private static readonly string[] GizliAlanlar = ["Sifre", "Tuz", "Ozet", nameof(BaseEntity.GuncellemeTarihi), nameof(BaseEntity.OlusturmaTarihi), nameof(ISurumlu.Surum)];

    private sealed record Iz(EntityEntry Kayit, DegisiklikTuru Tur, string Ad, List<(string Alan, string? Eski, string? Yeni)> Alanlar);

    private List<Iz> DenetimTopla()
    {
        var liste = new List<Iz>();
        if (!DenetimAcik) return liste;
        foreach (var k in ChangeTracker.Entries().Where(k => k.Entity is IDenetlenir))
        {
            switch (k.State)
            {
                case EntityState.Added:
                    liste.Add(new Iz(k, DegisiklikTuru.Ekleme, "", []));
                    break;
                case EntityState.Deleted:
                    liste.Add(new Iz(k, DegisiklikTuru.Silme, KayitAdi(k.Entity), []));
                    break;
                case EntityState.Modified:
                    var alanlar = k.Properties
                        .Where(p => p.IsModified && !p.Metadata.IsShadowProperty() && !Gizli(p.Metadata.Name))
                        .Select(p => (p.Metadata.Name, Yazi(p.OriginalValue), Yazi(p.CurrentValue)))
                        .Where(a => a.Item2 != a.Item3).ToList();
                    if (alanlar.Count > 0) liste.Add(new Iz(k, DegisiklikTuru.Guncelleme, KayitAdi(k.Entity), alanlar));
                    break;
            }
        }
        return liste;
    }

    /// <summary>Toplanan izleri tabloya ekler; eklenecek bir şey varsa true döner (çağıran bir kez daha kaydeder).</summary>
    private bool DenetimYaz(List<Iz> izler)
    {
        if (izler.Count == 0) return false;
        foreach (var iz in izler)
        {
            var id = iz.Kayit.Entity is BaseEntity b ? b.Id : 0;
            var varlik = iz.Kayit.Entity.GetType().Name;
            var ad = iz.Tur == DegisiklikTuru.Ekleme ? KayitAdi(iz.Kayit.Entity) : iz.Ad;
            if (iz.Alanlar.Count == 0)
                DegisiklikKayitlari.Add(Satir(varlik, id, ad, iz.Tur, "", iz.Tur == DegisiklikTuru.Silme ? ad : null, iz.Tur == DegisiklikTuru.Ekleme ? ad : null));
            foreach (var (alan, eski, yeni) in iz.Alanlar)
                DegisiklikKayitlari.Add(Satir(varlik, id, ad, iz.Tur, alan, eski, yeni));
        }
        return true;
    }

    private static DegisiklikKaydi Satir(string varlik, int id, string ad, DegisiklikTuru tur, string alan, string? eski, string? yeni) => new()
    {
        KullaniciId = IslemYapanKullaniciId, Varlik = varlik, KayitId = id, KayitAdi = Kes(ad, 200),
        Tur = tur, Alan = alan, EskiDeger = Kes(eski, 500), YeniDeger = Kes(yeni, 500)
    };

    private static bool Gizli(string alan) => GizliAlanlar.Any(g => alan.Contains(g, StringComparison.OrdinalIgnoreCase));

    /// <summary>Kaydın okunur adı: ilk dolu olan kod / no / ad alanı.</summary>
    public static string KayitAdi(object varlik)
    {
        foreach (var ad in new[] { "SiparisNo", "SevkiyatNo", "Sku", "Kod", "KullaniciAdi" })
            if (varlik.GetType().GetProperty(ad)?.GetValue(varlik) is string { Length: > 0 } kod)
            {
                var uzun = varlik.GetType().GetProperty("Ad")?.GetValue(varlik) as string ?? varlik.GetType().GetProperty("Unvan")?.GetValue(varlik) as string;
                return uzun is { Length: > 0 } ? $"{kod} · {uzun}" : kod;
            }
        return varlik.GetType().GetProperty("Ad")?.GetValue(varlik) as string ?? (varlik as BaseEntity)?.Id.ToString() ?? "";
    }

    private static string? Yazi(object? deger) => deger switch
    {
        null => null,
        DateTime t => (t.Kind == DateTimeKind.Utc ? t.ToLocalTime() : t).ToString("dd.MM.yyyy HH:mm", CultureInfo.GetCultureInfo("tr-TR")),
        bool b => b ? "Evet" : "Hayır",
        decimal d => d.ToString("0.###", CultureInfo.GetCultureInfo("tr-TR")),
        IFormattable f => f.ToString(null, CultureInfo.GetCultureInfo("tr-TR")),
        _ => deger.ToString()
    };

    private static string? Kes(string? s, int n) => s is null || s.Length <= n ? s : s[..n];
}
