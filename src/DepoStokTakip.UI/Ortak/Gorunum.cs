using DevExpress.LookAndFeel;
using DevExpress.Utils.Svg;
using DepoStokTakip.Entities.Kullanicilar;

namespace DepoStokTakip.UI.Ortak;

/// <summary>
/// Tema, renkler, yazı tipleri ve ikonlar tek yerden yönetilir.
/// Kural: durum renkleri her ekranda aynı anlama gelir (yeşil normal, sarı dikkat, kırmızı kritik, mavi yolda).
/// </summary>
public static class Gorunum
{
    public static TemaTercihi AktifTema { get; private set; } = TemaTercihi.Acik;

    /// <summary>WXI teması (Windows 11 görünümü). Açık: varsayılan palet, koyu: Darkness paleti.</summary>
    public static void TemaUygula(TemaTercihi tema)
    {
        AktifTema = tema;
        UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXI, tema == TemaTercihi.Koyu ? "Darkness" : "DefaultSkinPalette");
        foreach (var (ad, ata) in _bagliIkonlar) ata(Ikon(ad));   // ikon renkleri temaya uysun
    }

    public static bool KoyuMu => AktifTema == TemaTercihi.Koyu;

    // ---- Durum renkleri (açık/koyu temaya göre okunaklı tonlar) ----
    public static Color Normal => KoyuMu ? Color.FromArgb(110, 200, 120) : Color.FromArgb(46, 125, 50);
    public static Color Dikkat => KoyuMu ? Color.FromArgb(240, 190, 80) : Color.FromArgb(178, 106, 0);
    public static Color Kritik => KoyuMu ? Color.FromArgb(240, 110, 110) : Color.FromArgb(198, 40, 40);
    public static Color Yolda => KoyuMu ? Color.FromArgb(110, 170, 240) : Color.FromArgb(21, 101, 192);
    public static Color Pasif => KoyuMu ? Color.FromArgb(150, 150, 150) : Color.FromArgb(110, 110, 110);

    // ---- Yüzey ve metin renkleri ----
    public static Color Metin => KoyuMu ? Color.FromArgb(235, 235, 238) : Color.FromArgb(28, 33, 40);
    public static Color Ikincil => KoyuMu ? Color.FromArgb(160, 166, 176) : Color.FromArgb(96, 105, 118);
    public static Color KartZemin => KoyuMu ? Color.FromArgb(44, 44, 48) : Color.White;
    public static Color SayfaZemin => KoyuMu ? Color.FromArgb(32, 32, 36) : Color.FromArgb(241, 244, 249);
    public static Color Cizgi => KoyuMu ? Color.FromArgb(66, 66, 72) : Color.FromArgb(228, 231, 236);
    public static Color SekmeVurgu => KoyuMu ? Color.FromArgb(96, 165, 250) : Color.FromArgb(37, 99, 235);
    /// <summary>Tabloda seçili satırın zemini.</summary>
    public static Color SeciliSatir => KoyuMu ? Color.FromArgb(48, 58, 82) : Color.FromArgb(232, 240, 254);
    public static Color UzerindekiSatir => KoyuMu ? Color.FromArgb(52, 52, 58) : Color.FromArgb(246, 248, 252);
    public static Color GirisRengi => Color.FromArgb(37, 120, 230);
    public static Color CikisRengi => Color.FromArgb(245, 142, 40);
    public static Color Mor => Color.FromArgb(124, 90, 220);

    /// <summary>96 DPI'ya göre verilen ölçüyü ekran ölçeğine çevirir (yazılar büyürken kutular da büyüsün).</summary>
    public static int O(int px) => (int)Math.Round(px * Olcek);
    private static readonly float Olcek = OlcekOku();
    private static float OlcekOku()
    {
        using var g = Graphics.FromHwnd(IntPtr.Zero);
        return g.DpiX / 96f;
    }

    public static System.Drawing.Drawing2D.GraphicsPath Yuvarlak(Rectangle r, int yaricap)
    {
        var yol = new System.Drawing.Drawing2D.GraphicsPath();
        var c = Math.Max(1, yaricap * 2);
        yol.AddArc(r.X, r.Y, c, c, 180, 90);
        yol.AddArc(r.Right - c, r.Y, c, c, 270, 90);
        yol.AddArc(r.Right - c, r.Bottom - c, c, c, 0, 90);
        yol.AddArc(r.X, r.Bottom - c, c, c, 90, 90);
        yol.CloseFigure();
        return yol;
    }

    // ---- Yazı tipleri ----
    public static readonly Font BaslikFont = new("Segoe UI Semibold", 17f);
    public static readonly Font AltBaslikFont = new("Segoe UI", 10f);
    public static readonly Font KartDegerFont = new("Segoe UI Semibold", 22f);
    public static readonly Font KartEtiketFont = new("Segoe UI", 9.5f);
    public static readonly Font BolumBaslikFont = new("Segoe UI Semibold", 11f);

    // ---- İkonlar: projeye gömülü kendi SVG setimiz (Ikonlar/*.svg) ----
    public static Color IkonRengi => KoyuMu ? Color.FromArgb(230, 230, 230) : Color.FromArgb(55, 55, 55);
    public static readonly Color Vurgu = Color.FromArgb(15, 108, 189);

    private static readonly Dictionary<string, string> _sablonlar = new();
    private static readonly List<(string Ad, Action<SvgImage?> Ata)> _bagliIkonlar = new();

    /// <summary>İkonu verilen renkte (varsayılan: temanın yazı rengi) üretir.</summary>
    public static SvgImage? Ikon(string ad, Color? renk = null)
    {
        if (!_sablonlar.TryGetValue(ad, out var sablon))
        {
            using var akis = typeof(Gorunum).Assembly.GetManifestResourceStream($"Ikon.{ad}.svg");
            if (akis is null) return null;
            using var okuyucu = new StreamReader(akis);
            _sablonlar[ad] = sablon = okuyucu.ReadToEnd();
        }
        var c = renk ?? IkonRengi;
        var svg = sablon.Replace("{r}", $"#{c.R:X2}{c.G:X2}{c.B:X2}");
        using var bellek = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svg));
        return SvgImage.FromStream(bellek);
    }

    public static void IkonBaglariniTemizle() => _bagliIkonlar.Clear();

    /// <summary>İkonu atar ve tema değişince yeni renkle yeniden atanmasını sağlar.</summary>
    public static void IkonBagla(string ad, Action<SvgImage?> ata)
    {
        ata(Ikon(ad));
        _bagliIkonlar.Add((ad, ata));
    }

    /// <summary>Yalnızca SVG ikon gösteren etiket (PictureEdit SVG'de "No image data" yazabiliyor).</summary>
    public static DevExpress.XtraEditors.LabelControl IkonEtiketi(string ad, int boyut)
    {
        var l = new DevExpress.XtraEditors.LabelControl
        {
            AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None,
            Size = new Size(boyut, boyut),
            Text = "",
            BackColor = Color.Transparent
        };
        l.ImageOptions.SvgImage = ad == Ikonlar.Logo ? Ikon(ad, Vurgu) : Ikon(ad);
        l.ImageOptions.SvgImageSize = new Size(boyut, boyut);
        l.ImageAlignToText = DevExpress.XtraEditors.ImageAlignToText.None;
        l.Appearance.ImageAlign = ContentAlignment.MiddleCenter;
        return l;
    }

    public static class Ikonlar
    {
        public const string Logo = "logo";
        public const string Pano = "pano";
        public const string Stok = "stok";
        public const string Giris = "giris";
        public const string Cikis = "cikis";
        public const string Sevkiyat = "sevkiyat";
        public const string Kamera = "kamera";
        public const string Depo3B = "depo3b";
        public const string Depo = "depo";
        public const string Tahmin = "tahmin";
        public const string Rapor = "rapor";
        public const string Asistan = "asistan";
        public const string Ayarlar = "ayarlar";
        public const string Kullanici = "kullanici";
        public const string Bildirim = "bildirim";
        public const string Ay = "ay";
        public const string Gunes = "gunes";
        public const string Barkod = "barkod";
        public const string Ucak = "ucak";
        public const string Uyari = "uyari";
        public const string CikisYap = "cikisyap";
        public const string Ara = "ara";
    }
}
