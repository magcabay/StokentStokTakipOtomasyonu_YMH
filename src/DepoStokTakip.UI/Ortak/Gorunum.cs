using DevExpress.LookAndFeel;
using DevExpress.Utils.Svg;
using DevExpress.Images;
using DepoStokTakip.Entities.Kullanicilar;

namespace DepoStokTakip.UI.Ortak;

/// <summary>
/// Tema, renkler, yazı tipleri ve ikonlar tek yerden yönetilir.
/// Kural: durum renkleri her ekranda aynı anlama gelir (yeşil normal, sarı dikkat, kırmızı kritik, mavi yolda).
/// </summary>
public static class Gorunum
{
    public static TemaTercihi AktifTema { get; private set; } = TemaTercihi.Acik;

    /// <summary>WXI teması (Windows 11 görünümü). Açık: Freshness paleti, koyu: Darkness paleti.</summary>
    public static void TemaUygula(TemaTercihi tema)
    {
        AktifTema = tema;
        UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXI, tema == TemaTercihi.Koyu ? "Darkness" : "Freshness");
    }

    public static bool KoyuMu => AktifTema == TemaTercihi.Koyu;

    // ---- Durum renkleri (açık/koyu temaya göre okunaklı tonlar) ----
    public static Color Normal => KoyuMu ? Color.FromArgb(110, 200, 120) : Color.FromArgb(46, 125, 50);
    public static Color Dikkat => KoyuMu ? Color.FromArgb(240, 190, 80) : Color.FromArgb(178, 106, 0);
    public static Color Kritik => KoyuMu ? Color.FromArgb(240, 110, 110) : Color.FromArgb(198, 40, 40);
    public static Color Yolda => KoyuMu ? Color.FromArgb(110, 170, 240) : Color.FromArgb(21, 101, 192);
    public static Color Pasif => KoyuMu ? Color.FromArgb(150, 150, 150) : Color.FromArgb(110, 110, 110);

    // ---- Yazı tipleri ----
    public static readonly Font BaslikFont = new("Segoe UI Semibold", 15f);
    public static readonly Font AltBaslikFont = new("Segoe UI", 10f);
    public static readonly Font KartDegerFont = new("Segoe UI Semibold", 22f);
    public static readonly Font KartEtiketFont = new("Segoe UI", 9.5f);
    public static readonly Font BolumBaslikFont = new("Segoe UI Semibold", 11f);

    // ---- İkonlar (DevExpress SVG ikon kütüphanesi) ----
    public static SvgImage? Ikon(string ad) => ImageResourceCache.Default.GetSvgImage($"svgimages/icon builder/{ad}.svg");

    public static class Ikonlar
    {
        public const string Pano = "actions_home";
        public const string Stok = "shopping_box";
        public const string Giris = "actions_arrow2down";
        public const string Cikis = "actions_arrow2up";
        public const string Sevkiyat = "travel_ship";
        public const string Depo3B = "travel_map";
        public const string Tahmin = "business_linearchart";
        public const string Rapor = "business_barchart";
        public const string Asistan = "actions_comment";
        public const string Ayarlar = "actions_settings";
        public const string Kullanici = "actions_user";
        public const string Bildirim = "actions_bell";
        public const string Ay = "weather_moon";
        public const string Gunes = "weather_sunny";
        public const string Barkod = "shopping_barcode";
        public const string Ucak = "travel_plane";
        public const string Uyari = "security_warning";
    }
}
