using DepoStokTakip.Business.Guvenlik;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.Entities.Lokasyon;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Ortak;

/// <summary>Giriş yapmış kullanıcı ve çalıştığı depo. Uygulama boyunca tek bir oturum vardır.</summary>
public static class Oturum
{
    public static Kullanici? Kullanici { get; private set; }
    public static IReadOnlyList<DepoBinasi> Depolar { get; private set; } = [];
    public static DepoBinasi? Depo => Depolar.FirstOrDefault(d => d.Id == DbBaglanti.AktifDepoId);
    public static YetkiProfili Profil => Kullanici is null ? new PersonelProfili(Birim.Genel) : YetkiProfili.Icin(Kullanici);

    /// <summary>Seçili depo değişince açık ekranlar yeniden kurulur (Observer).</summary>
    public static event EventHandler? DepoDegisti;

    public static void Baslat(Kullanici kullanici) => Kullanici = kullanici;

    public static void Kapat()
    {
        Kullanici = null;
        Depolar = [];
        DbBaglanti.AktifDepoId = null;
    }

    /// <summary>Depo listesini okur; kullanıcının kendi deposu, genel merkez için ilk depo seçilir.</summary>
    public static void DepolariYukle()
    {
        using var db = DbBaglanti.TumDepolar();
        Depolar = db.DepoBinalari.AsNoTracking().Where(d => d.AktifMi).OrderBy(d => d.Id).ToList();
        var secili = DbBaglanti.AktifDepoId;
        DbBaglanti.AktifDepoId = !Profil.TumDepolar && Kullanici?.DepoId is { } kendi ? kendi
            : Depolar.Any(d => d.Id == secili) ? secili : Depolar.FirstOrDefault()?.Id;
    }

    /// <summary>Depo bilgileri değiştiyse liste yeniden okunur ve ekranlar tazelenir.</summary>
    public static void DepolarGuncellendi()
    {
        DepolariYukle();
        DepoDegisti?.Invoke(null, EventArgs.Empty);
    }

    public static void DepoSec(int depoId)
    {
        if (!Profil.TumDepolar || depoId == DbBaglanti.AktifDepoId) return;
        DbBaglanti.AktifDepoId = depoId;
        DepoDegisti?.Invoke(null, EventArgs.Empty);
    }

    public static string AdSoyad => Kullanici?.AdSoyad ?? "";
    public static string RolAdi => Kullanici is null ? "" :
        Kullanici.Rol is KullaniciRolu.BirimSefi or KullaniciRolu.Operator && Kullanici.Birim != Birim.Genel
            ? $"{YetkiProfili.BirimAdi(Kullanici.Birim)} {(Kullanici.Rol == KullaniciRolu.BirimSefi ? "şefi" : "personeli")}"
            : YetkiProfili.RolAdi(Kullanici.Rol);

    public static string BasHarfler
    {
        get
        {
            var parcalar = AdSoyad.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parcalar.Length switch
            {
                0 => "?",
                1 => parcalar[0][..1].ToUpper(),
                _ => (parcalar[0][..1] + parcalar[^1][..1]).ToUpper()
            };
        }
    }
}
