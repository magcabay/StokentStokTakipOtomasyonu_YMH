using DepoStokTakip.Business.Pano;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.UI.Ortak;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace DepoStokTakip.UI.Sayfalar;

public enum Seviye { Normal, Dikkat, Kritik, Yolda, Pasif }

/// <summary>Ana ekran: bugün ne oluyor ve neye dikkat etmeli — tek bakışta.</summary>
public class PanoSayfasi : Sayfa
{
    private readonly LabelControl _selam;
    private readonly LabelControl _ozetCumlesi;
    private readonly KartKontrolu _kritikKart = new("Kritik stok");
    private readonly KartKontrolu _dolulukKart = new("Depo doluluğu");
    private readonly KartKontrolu _yoldaKart = new("Yoldaki araç");
    private readonly KartKontrolu _degerKart = new("Stok değeri");
    private readonly GridControl _rampaIzgara = new();
    private readonly GridView _rampaGorunum;
    private readonly GridControl _tukenmeIzgara = new();
    private readonly GridView _tukenmeGorunum;

    public override string Baslik => "Pano";

    public PanoSayfasi()
    {
        // ---- Üst: selam + özet cümle + yenile ----
        var ust = new PanelControl { Dock = DockStyle.Top, Height = 64, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        _ozetCumlesi = Etiket("", Gorunum.AltBaslikFont, DXSkinColors.ForeColors.DisabledText);
        _selam = Etiket("", Gorunum.BaslikFont);
        var yenile = new SimpleButton { Text = "Yenile", Dock = DockStyle.Right, Width = 96 };
        yenile.ImageOptions.SvgImage = DevExpress.Images.ImageResourceCache.Default.GetSvgImage("svgimages/dashboards/update.svg");
        yenile.ImageOptions.SvgImageSize = new Size(16, 16);
        yenile.Click += async (_, _) => await YenileAsync();
        var yenileKap = new PanelControl { Dock = DockStyle.Right, Width = 96, Padding = new Padding(0, 14, 0, 14), BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        yenileKap.Controls.Add(yenile);
        ust.Controls.Add(_ozetCumlesi);
        ust.Controls.Add(_selam);
        ust.Controls.Add(yenileKap);

        // ---- Kartlar ----
        var kartlar = new TableLayoutPanel { Dock = DockStyle.Top, Height = 118, ColumnCount = 4, RowCount = 1, Padding = new Padding(0, 8, 0, 12) };
        for (var i = 0; i < 4; i++) kartlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        kartlar.Controls.Add(_kritikKart, 0, 0);
        kartlar.Controls.Add(_dolulukKart, 1, 0);
        kartlar.Controls.Add(_yoldaKart, 2, 0);
        kartlar.Controls.Add(_degerKart, 3, 0);
        _degerKart.Margin = new Padding(0);
        _kritikKart.Click += (_, _) => SayfayaGit("stok");
        _yoldaKart.Click += (_, _) => SayfayaGit("sevkiyat");
        _dolulukKart.Click += (_, _) => SayfayaGit("depo3b");

        // ---- Alt: iki liste yan yana ----
        var alt = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        alt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        alt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        _rampaGorunum = IzgaraHazirla(_rampaIzgara);
        _tukenmeGorunum = IzgaraHazirla(_tukenmeIzgara);
        alt.Controls.Add(Bolum("Bugünün rampa takvimi", _rampaIzgara, new Padding(0, 0, 12, 0)), 0, 0);
        alt.Controls.Add(Bolum("Yakında tükenecek", _tukenmeIzgara, new Padding(0)), 1, 0);

        _rampaGorunum.RowCellStyle += (_, e) => SeviyeRengi(e, _rampaGorunum, nameof(RampaGorunumSatiri.Durum));
        _tukenmeGorunum.RowCellStyle += (_, e) => SeviyeRengi(e, _tukenmeGorunum, nameof(TukenmeGorunumSatiri.Kalan));
        _rampaGorunum.DoubleClick += (_, _) => SayfayaGit("sevkiyat");
        _tukenmeGorunum.DoubleClick += (_, _) => SayfayaGit("tahmin");

        Controls.Add(alt);
        Controls.Add(kartlar);
        Controls.Add(ust);
    }

    private static GroupControl Bolum(string baslik, Control icerik, Padding margin)
    {
        var g = new GroupControl { Text = baslik, Dock = DockStyle.Fill, Margin = margin };
        g.AppearanceCaption.Font = Gorunum.BolumBaslikFont;
        icerik.Dock = DockStyle.Fill;
        g.Controls.Add(icerik);
        return g;
    }

    private static GridView IzgaraHazirla(GridControl izgara)
    {
        var v = new GridView(izgara);
        izgara.MainView = v;
        izgara.ViewCollection.Add(v);
        v.OptionsBehavior.Editable = false;
        v.OptionsView.ShowGroupPanel = false;
        v.OptionsView.ShowIndicator = false;
        v.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        v.OptionsView.ShowHorizontalLines = DefaultBoolean.True;
        v.OptionsView.EnableAppearanceEvenRow = false;
        v.OptionsSelection.EnableAppearanceFocusedCell = false;
        v.OptionsCustomization.AllowGroup = false;
        v.OptionsMenu.EnableColumnMenu = false;
        v.FocusRectStyle = DrawFocusRectStyle.None;
        v.RowHeight = 34;
        v.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        return v;
    }

    private static void SeviyeRengi(RowCellStyleEventArgs e, GridView v, string sutun)
    {
        if (e.Column.FieldName != sutun) return;
        if (v.GetRow(e.RowHandle) is not ISeviyeli satir) return;
        e.Appearance.ForeColor = satir.Seviye switch
        {
            Seviye.Kritik => Gorunum.Kritik,
            Seviye.Dikkat => Gorunum.Dikkat,
            Seviye.Yolda => Gorunum.Yolda,
            Seviye.Normal => Gorunum.Normal,
            _ => Gorunum.Pasif
        };
        e.Appearance.Font = new Font(e.Appearance.Font, FontStyle.Bold);
    }

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var servis = new PanoServisi(db);
            var ozet = await servis.OzetAsync();
            var rampalar = await servis.BugunkuRampalarAsync();
            var tukenecek = await servis.YakindaTukenecekAsync(8);

            var saat = TimeZoneInfo.ConvertTime(DateTime.UtcNow, PanoServisi.TurkiyeSaati()).Hour;
            var selam = saat < 12 ? "Günaydın" : saat < 18 ? "İyi günler" : "İyi akşamlar";
            _selam.Text = $"{selam}, {Oturum.AdSoyad}";
            _ozetCumlesi.Text = $"Bugün {ozet.BugunGelenAracSayisi} araç geliyor, {ozet.BugunGidenAracSayisi} araç çıkıyor";

            _kritikKart.Ayarla(ozet.KritikUrunSayisi.ToString(), "minimumun altında ürün",
                ozet.KritikUrunSayisi > 0 ? Gorunum.Kritik : Gorunum.Normal);
            _dolulukKart.Ayarla($"%{ozet.DolulukYuzdesi:0.#}", "dolu göz oranı",
                ozet.DolulukYuzdesi >= 90 ? Gorunum.Kritik : ozet.DolulukYuzdesi >= 75 ? Gorunum.Dikkat : null);
            _yoldaKart.Ayarla(ozet.YoldakiAracSayisi.ToString(), "tır, gemi ve uçak", Gorunum.Yolda);
            _degerKart.Ayarla($"₺{ozet.ToplamStokDegeri:N0}", "toplam stok değeri");

            _rampaIzgara.DataSource = rampalar.Select(RampaGorunumSatiri.Olustur).ToList();
            SutunlariAyarla(_rampaGorunum, ("Saat", 60), ("Rampa", 60), ("Arac", 0), ("Durum", 130));
            _rampaGorunum.Columns["Arac"].Caption = "Araç";

            _tukenmeIzgara.DataSource = tukenecek.Select(TukenmeGorunumSatiri.Olustur).ToList();
            SutunlariAyarla(_tukenmeGorunum, ("Urun", 0), ("Stok", 70), ("Kalan", 90));
            _tukenmeGorunum.Columns["Urun"].Caption = "Ürün";

            if (rampalar.Count == 0) _rampaGorunum.OptionsView.ShowViewCaption = false;
        }
        catch (Exception ex)
        {
            _selam.Text = "Veriler yüklenemedi";
            _ozetCumlesi.Text = ex.GetBaseException().Message;
        }
    }

    private static void SutunlariAyarla(GridView v, params (string ad, int genislik)[] sutunlar)
    {
        foreach (DevExpress.XtraGrid.Columns.GridColumn c in v.Columns)
            c.Visible = sutunlar.Any(s => s.ad == c.FieldName);
        var sira = 0;
        foreach (var (ad, genislik) in sutunlar)
        {
            var c = v.Columns[ad];
            if (c is null) continue;
            c.VisibleIndex = sira++;
            if (genislik > 0) { c.Width = genislik; c.OptionsColumn.FixedWidth = true; }
        }
    }
}

public interface ISeviyeli { Seviye Seviye { get; } }

public class RampaGorunumSatiri : ISeviyeli
{
    public string Saat { get; init; } = "";
    public string Rampa { get; init; } = "";
    public string Arac { get; init; } = "";
    public string Durum { get; init; } = "";
    public Seviye Seviye { get; init; }

    public static RampaGorunumSatiri Olustur(RampaSatiri r)
    {
        var yerel = TimeZoneInfo.ConvertTime(r.Baslangic, PanoServisi.TurkiyeSaati());
        var tur = r.TasimaTuru switch { TasimaTuru.Tir => "Tır", TasimaTuru.Gemi => "Konteyner", TasimaTuru.Ucak => "Hava kargo", _ => "" };
        var yon = r.Yon == SevkiyatYonu.Giden ? " · giden" : "";
        var (durum, seviye) = r.Gecikme > TimeSpan.FromHours(1)
            ? ($"{(int)r.Gecikme.TotalHours} sa gecikme", Seviye.Dikkat)
            : r.Durum switch
            {
                SevkiyatDurumu.Rampada => ("Rampada", Seviye.Normal),
                SevkiyatDurumu.DepoKapisinda => ("Kapıda", Seviye.Normal),
                SevkiyatDurumu.Yolda or SevkiyatDurumu.LimandaGumrukte => ("Yolda", Seviye.Yolda),
                SevkiyatDurumu.Hazirlaniyor => ("Hazırlanıyor", Seviye.Yolda),
                SevkiyatDurumu.Yuklendi => ("Yüklendi", Seviye.Yolda),
                SevkiyatDurumu.Bosaltildi or SevkiyatDurumu.Tamamlandi => ("Tamamlandı", Seviye.Pasif),
                SevkiyatDurumu.Iptal => ("İptal", Seviye.Pasif),
                _ => ("Planlandı", Seviye.Pasif)
            };
        return new RampaGorunumSatiri
        {
            Saat = yerel.ToString("HH:mm"), Rampa = r.RampaKodu, Arac = $"{tur} · {r.AracTanimi}{yon}", Durum = durum, Seviye = seviye
        };
    }
}

public class TukenmeGorunumSatiri : ISeviyeli
{
    public string Urun { get; init; } = "";
    public string Stok { get; init; } = "";
    public string Kalan { get; init; } = "";
    public Seviye Seviye { get; init; }

    public static TukenmeGorunumSatiri Olustur(TukenmeSatiri t) => new()
    {
        Urun = t.UrunAdi,
        Stok = t.Stok.ToString("0.##"),
        Kalan = t.KalanGun is { } g ? $"{g} gün" : "min. altında",
        Seviye = t.KalanGun switch
        {
            null => Seviye.Kritik,
            <= 3 => Seviye.Kritik,
            <= 7 => Seviye.Dikkat,
            _ => Seviye.Normal
        }
    };
}
