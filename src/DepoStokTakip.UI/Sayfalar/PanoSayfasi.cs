using Microsoft.EntityFrameworkCore;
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
    private readonly KartKontrolu _kritikKart = new("Kritik stok", Gorunum.Ikonlar.Uyari, () => Gorunum.Kritik);
    private readonly KartKontrolu _dolulukKart = new("Depo doluluğu", Gorunum.Ikonlar.Depo3B, () => Gorunum.Mor);
    private readonly KartKontrolu _yoldaKart = new("Yoldaki araç", Gorunum.Ikonlar.Sevkiyat, () => Gorunum.GirisRengi);
    private static bool Yonetici => Oturum.Kullanici?.Rol is Entities.Kullanicilar.KullaniciRolu.Yonetici or Entities.Kullanicilar.KullaniciRolu.DepoSorumlusu;
    private static bool Saha => Oturum.Kullanici?.Rol is Entities.Kullanicilar.KullaniciRolu.Operator or Entities.Kullanicilar.KullaniciRolu.BirimSefi;
    private readonly KartKontrolu _degerKart = Yonetici
        ? new("Stok değeri", Gorunum.Ikonlar.Stok, () => Gorunum.Normal)
        : new("Bekleyen sipariş", Gorunum.Ikonlar.Cikis, () => Gorunum.CikisRengi);
    private readonly HareketGrafigi _hareketGrafigi = new();
    private readonly KategoriGrafigi _kategoriGrafigi = new();
    private readonly GridControl _rampaIzgara = new();
    private readonly GridView _rampaGorunum;
    private readonly GridControl _tukenmeIzgara = new();
    private readonly GridView _tukenmeGorunum;

    private readonly GridControl _gorevIzgara = new();
    private GridView? _gorevGorunum;
    private sealed record Gorev(string Tur, string Aciklama, string Sayfa);

    private async Task GorevleriYukleAsync(DepoDbContext db)
    {
        if (_gorevGorunum is null) return;
        var stok = new DepoStokTakip.Business.Stok.StokHareketServisi(db);
        var gorevler = (await new DepoStokTakip.Business.Siparisler.SatisSiparisServisi(db, stok).AcikSiparislerAsync())
            .Select(s => new Gorev("Toplama", $"{s.SiparisNo} · {s.Cari?.Unvan}", "cikis")).ToList();
        gorevler.AddRange((await new DepoStokTakip.Business.Stok.IkmalServisi(db, stok).OnerilerAsync())
            .Select(g => new Gorev("İkmal", $"{g.Kaynak} → {g.Hedef} · {g.Iplik}", "paket")));
        gorevler.AddRange((await new DepoStokTakip.Business.Stok.AsnKabulServisi(db, stok).BekleyenlerAsync())
            .Select(s => new Gorev("Mal kabul", $"{s.SevkiyatNo} · {s.Cari?.Unvan}", "giris")));
        gorevler.AddRange((await db.Sevkiyatlar.Include(s => s.Cari)
                .Where(s => s.Yon == Entities.Lojistik.SevkiyatYonu.Giden && s.Durum != Entities.Lojistik.SevkiyatDurumu.Tamamlandi && s.Durum != Entities.Lojistik.SevkiyatDurumu.Iptal).ToListAsync())
            .Select(s => new Gorev("Sevkiyat", $"{s.SevkiyatNo} · {s.Cari?.Unvan}", "sevkiyat")));
        gorevler.AddRange((await db.StokKayitlari.Where(k => k.Miktar > 0 && k.Goz!.Raf!.Bolge!.Tip == Entities.Lokasyon.BolgeTipi.Iade)
                .Select(k => new { k.Urun!.Ad, k.Goz!.Kod }).ToListAsync())
            .Select(k => new Gorev("Kalite", $"{k.Kod} · {k.Ad}", "depo")));

        // Herkes yalnız kendi biriminin işini görür; birimi olmayan personel hepsini
        var tur = Oturum.Kullanici?.Birim switch
        {
            Entities.Kullanicilar.Birim.MalKabul => "Mal kabul",
            Entities.Kullanicilar.Birim.Depolama => "İkmal",
            Entities.Kullanicilar.Birim.ToplamaPaketleme => "Toplama",
            Entities.Kullanicilar.Birim.Sevkiyat => "Sevkiyat",
            Entities.Kullanicilar.Birim.KaliteSayim => "Kalite",
            _ => null
        };
        if (tur is not null) gorevler = gorevler.Where(g => g.Tur == tur).ToList();
        _gorevIzgara.DataSource = gorevler;
        Arayuz.Sutunlar(_gorevGorunum, (nameof(Gorev.Tur), "Görev", 120), (nameof(Gorev.Aciklama), "Açıklama", 0));
    }

    public override string Baslik => "Pano";

    public PanoSayfasi()
    {
        // ---- Üst: selam + özet cümle + yenile ----
        var ust = new Panel { Dock = DockStyle.Top, Height = Gorunum.O(64), BackColor = Color.Transparent };
        _ozetCumlesi = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        _selam = Etiket("", Gorunum.BaslikFont);
        var yenile = new SimpleButton { Text = "Yenile", Dock = DockStyle.Right, Width = Gorunum.O(96) };
        yenile.Click += async (_, _) => await YenileAsync();
        var yenileKap = new Panel { Dock = DockStyle.Right, Width = Gorunum.O(96), Padding = new Padding(0, Gorunum.O(14), 0, Gorunum.O(14)), BackColor = Color.Transparent };
        yenileKap.Controls.Add(yenile);
        ust.Controls.Add(_ozetCumlesi);
        ust.Controls.Add(_selam);
        ust.Controls.Add(yenileKap);

        // ---- Kartlar ----
        var kartlar = new TableLayoutPanel { Dock = DockStyle.Top, Height = Gorunum.O(142), ColumnCount = 4, RowCount = 1, Padding = new Padding(0, Gorunum.O(8), 0, Gorunum.O(12)), BackColor = Color.Transparent };
        for (var i = 0; i < 4; i++) kartlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        kartlar.Controls.Add(_kritikKart, 0, 0);
        kartlar.Controls.Add(_dolulukKart, 1, 0);
        kartlar.Controls.Add(_yoldaKart, 2, 0);
        kartlar.Controls.Add(_degerKart, 3, 0);
        _degerKart.Margin = new Padding(0);
        if (!Yonetici) _degerKart.Click += (_, _) => SayfayaGit("cikis");
        _kritikKart.Click += (_, _) => SayfayaGit("stok");
        _yoldaKart.Click += (_, _) => SayfayaGit("sevkiyat");
        _dolulukKart.Click += (_, _) => SayfayaGit("depo3b");

        // ---- Alt: iki liste yan yana ----
        var alt = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
        alt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        alt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        _rampaGorunum = IzgaraHazirla(_rampaIzgara);
        _tukenmeGorunum = IzgaraHazirla(_tukenmeIzgara);
        alt.Controls.Add(Bolum("Bugünün rampa takvimi", _rampaIzgara, new Padding(0, 0, 12, 0)), 0, 0);
        alt.Controls.Add(Bolum("Yakında tükenecek", _tukenmeIzgara, new Padding(0)), 1, 0);

        Arayuz.Rozet(_rampaGorunum, nameof(RampaGorunumSatiri.Durum), s => (s as ISeviyeli)?.Seviye);
        Arayuz.Rozet(_tukenmeGorunum, nameof(TukenmeGorunumSatiri.Kalan), s => (s as ISeviyeli)?.Seviye);
        _rampaGorunum.DoubleClick += (_, _) => SayfayaGit("sevkiyat");
        _tukenmeGorunum.DoubleClick += (_, _) => SayfayaGit("tahmin");

        var grafikler = new TableLayoutPanel { Dock = DockStyle.Top, Height = Gorunum.O(230), ColumnCount = 2, RowCount = 1, Padding = new Padding(0, 0, 0, Gorunum.O(12)), BackColor = Color.Transparent };
        grafikler.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        grafikler.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        _hareketGrafigi.Margin = new Padding(0, 0, Gorunum.O(14), 0);
        _kategoriGrafigi.Margin = new Padding(0);
        grafikler.Controls.Add(_hareketGrafigi, 0, 0);
        grafikler.Controls.Add(_kategoriGrafigi, 1, 0);

        Controls.Add(alt);
        grafikler.Visible = !Saha;   // şef ve personel kendi işlerini görür
        Controls.Add(grafikler);
        if (Saha)
        {
            _gorevGorunum = IzgaraHazirla(_gorevIzgara);
            _gorevGorunum.DoubleClick += (_, _) => { if (_gorevGorunum.GetFocusedRow() is Gorev g) SayfayaGit(g.Sayfa); };
            var gorevler = Bolum("Görevlerim (çift tıkla başla)", _gorevIzgara, new Padding(0));
            gorevler.Dock = DockStyle.Top;
            gorevler.Height = Gorunum.O(230);
            Controls.Add(gorevler);
        }
        Controls.Add(kartlar);
        Controls.Add(ust);
    }

    private static KartPanel Bolum(string baslik, Control icerik, Padding margin) => new(baslik, icerik) { Margin = margin };

    private static GridView IzgaraHazirla(GridControl izgara)
    {
        return Arayuz.Izgara(izgara, "Kayıt yok");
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
            await GorevleriYukleAsync(db);

            _hareketGrafigi.Ayarla(await servis.GunlukHareketlerAsync());
            _kategoriGrafigi.Ayarla(await servis.KategoriDegerleriAsync());

            var saat = TimeZoneInfo.ConvertTime(DateTime.UtcNow, PanoServisi.TurkiyeSaati()).Hour;
            var selam = saat < 12 ? "Günaydın" : saat < 18 ? "İyi günler" : "İyi akşamlar";
            _selam.Text = $"{selam}, {Oturum.AdSoyad}";
            _ozetCumlesi.Text = $"Bugün {rampalar.Count} rampa randevusu var · {ozet.YoldakiAracSayisi} araç yolda";

            _kritikKart.Ayarla(ozet.KritikUrunSayisi.ToString(), "minimumun altında ürün",
                ozet.KritikUrunSayisi > 0 ? Gorunum.Kritik : Gorunum.Normal);
            _dolulukKart.Ayarla($"%{ozet.DolulukYuzdesi:0.#}", "dolu göz oranı",
                ozet.DolulukYuzdesi >= 90 ? Gorunum.Kritik : ozet.DolulukYuzdesi >= 75 ? Gorunum.Dikkat : null);
            _yoldaKart.Ayarla(ozet.YoldakiAracSayisi.ToString(), "tır, gemi ve uçak", Gorunum.Yolda);
            if (Yonetici) _degerKart.Ayarla($"₺{ozet.ToplamStokDegeri:N0}", "toplam stok değeri");
            else
            {
                var acik = await new Business.Siparisler.SatisSiparisServisi(db, new Business.Stok.StokHareketServisi(db)).AcikSiparislerAsync();
                _degerKart.Ayarla(acik.Count.ToString(), "toplanacak satış siparişi");
            }

            _rampaIzgara.DataSource = rampalar.Select(RampaGorunumSatiri.Olustur).ToList();
            SutunlariAyarla(_rampaGorunum, ("Saat", 70), ("Rampa", 75), ("Arac", 0), ("Durum", 140));
            _rampaGorunum.Columns["Arac"].Caption = "Araç";

            _tukenmeIzgara.DataSource = tukenecek.Select(TukenmeGorunumSatiri.Olustur).ToList();
            SutunlariAyarla(_tukenmeGorunum, ("Urun", 0), ("Stok", 75), ("Kalan", 120));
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
            if (genislik > 0) { c.Width = Gorunum.O(genislik); c.OptionsColumn.FixedWidth = true; }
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
