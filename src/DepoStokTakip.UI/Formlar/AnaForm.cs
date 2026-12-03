using System.ComponentModel;
using DepoStokTakip.Business.Guvenlik;
using DepoStokTakip.Business.Pano;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.UI.Ortak;
using DepoStokTakip.UI.Sayfalar;
using DevExpress.XtraBars;
using DevExpress.XtraBars.FluentDesignSystem;
using DevExpress.XtraBars.Navigation;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;

namespace DepoStokTakip.UI.Formlar;

/// <summary>
/// Ana pencere: solda daraltılabilir menü, üstte arama + tema + kullanıcı, ortada seçili sayfa.
/// Ribbon yok; Windows 11 görünümlü sade bir pencere.
/// </summary>
public class AnaForm : FluentDesignForm
{
    private readonly FluentDesignFormContainer _icerik = new();
    private readonly AccordionControl _menu = new();
    private readonly FluentDesignFormControl _ustCubuk = new();
    private readonly FluentFormDefaultManager _yonetici;
    private readonly BarEditItem _arama = new();
    private readonly RepositoryItemButtonEdit _aramaKutusu = new();
    private readonly BarButtonItem _temaButonu = new();
    private readonly BarStaticItem _kullaniciEtiketi = new();
    private readonly BarButtonItem _cikisButonu = new();

    private readonly Dictionary<string, Func<Sayfa>> _sayfaFabrikalari = new();
    private readonly Dictionary<string, Sayfa> _acikSayfalar = new();
    private readonly Dictionary<string, AccordionControlElement> _menuElemanlari = new();
    private Sayfa? _aktifSayfa;

    public bool CikisYapildi { get; private set; }

    public AnaForm()
    {
        _yonetici = new FluentFormDefaultManager(new Container());
        ((ISupportInitialize)_ustCubuk).BeginInit();
        ((ISupportInitialize)_menu).BeginInit();
        ((ISupportInitialize)_yonetici).BeginInit();
        SuspendLayout();

        Text = "depoStokTakip";
        IconOptions.SvgImage = Gorunum.Ikon(Gorunum.Ikonlar.Logo, Gorunum.Vurgu);
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(1100, 680);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;

        MenuyuKur();
        UstCubuguKur();

        _icerik.Dock = DockStyle.Fill;
        Controls.Add(_icerik);
        Controls.Add(_menu);
        Controls.Add(_ustCubuk);
        ControlContainer = _icerik;
        NavigationControl = _menu;
        FluentDesignFormControl = _ustCubuk;

        ((ISupportInitialize)_yonetici).EndInit();
        ((ISupportInitialize)_menu).EndInit();
        ((ISupportInitialize)_ustCubuk).EndInit();
        ResumeLayout(false);

        Shown += async (_, _) => await SayfaGosterAsync("pano");
    }

    // ------------------------------------------------------------------ Menü
    private void MenuyuKur()
    {
        _menu.Dock = DockStyle.Left;
        _menu.ViewType = AccordionControlViewType.HamburgerMenu;
        _menu.Width = 230;
        _menu.ElementClick += async (_, e) =>
        {
            if (e.Element.Tag is string anahtar) await SayfaGosterAsync(anahtar);
        };

        Ekle("pano", "Pano", Gorunum.Ikonlar.Pano, () => new PanoSayfasi());
        Ekle("stok", "Stok", Gorunum.Ikonlar.Stok, () => new YakindaSayfasi("Stok", "Ürün bazında ve göz bazında anlık stok listesi burada olacak.", Gorunum.Ikonlar.Stok));
        Ekle("giris", "Mal kabul", Gorunum.Ikonlar.Giris, () => new YakindaSayfasi("Mal kabul", "Gelen sevkiyatı barkodla kabul edip göze yerleştirme ekranı.", Gorunum.Ikonlar.Giris));
        Ekle("cikis", "Sipariş ve toplama", Gorunum.Ikonlar.Cikis, () => new YakindaSayfasi("Sipariş ve toplama", "Siparişler, FEFO toplama listesi ve sevk hazırlığı.", Gorunum.Ikonlar.Cikis));
        Ekle("sevkiyat", "Sevkiyatlar", Gorunum.Ikonlar.Sevkiyat, () => new YakindaSayfasi("Sevkiyatlar", "Tır, gemi ve uçak sevkiyatları, rampa takvimi.", Gorunum.Ikonlar.Sevkiyat));
        Ekle("depo3b", "3D depo", Gorunum.Ikonlar.Depo3B, () => new YakindaSayfasi("3D depo", "Depo yerleşiminin üç boyutlu görünümü (Faz 2).", Gorunum.Ikonlar.Depo3B));
        Ekle("tahmin", "Stok tahmini", Gorunum.Ikonlar.Tahmin, () => new YakindaSayfasi("Stok tahmini", "Hangi ürünün ne zaman biteceği ve sipariş önerileri (Faz 2).", Gorunum.Ikonlar.Tahmin));
        Ekle("rapor", "Raporlar", Gorunum.Ikonlar.Rapor, () => new YakindaSayfasi("Raporlar", "Stok, hareket ve performans raporları.", Gorunum.Ikonlar.Rapor));
        Ekle("asistan", "Asistan", Gorunum.Ikonlar.Asistan, () => new YakindaSayfasi("Asistan", "Yapay zeka destekli depo asistanı (Faz 3).", Gorunum.Ikonlar.Asistan));

        Ekle("ayarlar", "Ayarlar", Gorunum.Ikonlar.Ayarlar, () => new YakindaSayfasi("Ayarlar", "Kullanıcılar, depo yerleşimi ve genel ayarlar.", Gorunum.Ikonlar.Ayarlar));
    }

    private void Ekle(string anahtar, string baslik, string ikon, Func<Sayfa> fabrika)
    {
        _sayfaFabrikalari[anahtar] = fabrika;
        _menu.Elements.Add(Eleman(anahtar, baslik, ikon));
    }

    private AccordionControlElement Eleman(string anahtar, string baslik, string ikon)
    {
        var e = new AccordionControlElement(ElementStyle.Item) { Text = baslik, Tag = anahtar, Height = 40 };
        Gorunum.IkonBagla(ikon, svg => e.ImageOptions.SvgImage = svg);
        e.ImageOptions.SvgImageSize = new Size(20, 20);
        _menuElemanlari[anahtar] = e;
        return e;
    }

    // ------------------------------------------------------------------ Üst çubuk
    private void UstCubuguKur()
    {
        _ustCubuk.FluentDesignForm = this;
        _ustCubuk.Manager = _yonetici;
        _yonetici.Form = this;

        _aramaKutusu.AutoHeight = false;
        _aramaKutusu.NullValuePrompt = "Ürün, göz, sevkiyat veya cari ara…  (Ctrl+K)";
        _aramaKutusu.Buttons[0].Kind = ButtonPredefines.Search;
        _aramaKutusu.KeyDown += async (s, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            if (s is ButtonEdit kutu) await AraAsync(kutu.Text, kutu);
        };
        _aramaKutusu.ButtonClick += async (s, _) => { if (s is ButtonEdit kutu) await AraAsync(kutu.Text, kutu); };
        _arama.Edit = _aramaKutusu;
        _arama.EditWidth = 420;
        _arama.EditHeight = 32;

        _temaButonu.ItemClick += async (_, _) => await TemaDegistirAsync();
        _temaButonu.Alignment = BarItemLinkAlignment.Right;
        TemaButonunuGuncelle();

        _kullaniciEtiketi.Caption = $"{Oturum.AdSoyad} · {Oturum.RolAdi}";
        Gorunum.IkonBagla(Gorunum.Ikonlar.Kullanici, svg => _kullaniciEtiketi.ImageOptions.SvgImage = svg);
        _kullaniciEtiketi.ImageOptions.SvgImageSize = new Size(18, 18);
        _kullaniciEtiketi.PaintStyle = BarItemPaintStyle.CaptionGlyph;
        _kullaniciEtiketi.Alignment = BarItemLinkAlignment.Right;

        _cikisButonu.Caption = "Çıkış";
        _cikisButonu.Hint = "Oturumu kapat";
        Gorunum.IkonBagla(Gorunum.Ikonlar.CikisYap, svg => _cikisButonu.ImageOptions.SvgImage = svg);
        _cikisButonu.ImageOptions.SvgImageSize = new Size(18, 18);
        _cikisButonu.PaintStyle = BarItemPaintStyle.Standard;
        _cikisButonu.Alignment = BarItemLinkAlignment.Right;
        _cikisButonu.ItemClick += (_, _) => { CikisYapildi = true; Close(); };

        _ustCubuk.Items.AddRange(new BarItem[] { _arama, _temaButonu, _kullaniciEtiketi, _cikisButonu });
        _ustCubuk.TitleItemLinks.Add(_arama);
        _ustCubuk.TitleItemLinks.Add(_cikisButonu);
        _ustCubuk.TitleItemLinks.Add(_kullaniciEtiketi);
        _ustCubuk.TitleItemLinks.Add(_temaButonu);
    }

    private void TemaButonunuGuncelle()
    {
        var koyu = Gorunum.KoyuMu;
        _temaButonu.Caption = koyu ? "Açık tema" : "Koyu tema";
        _temaButonu.Hint = koyu ? "Açık temaya geç" : "Koyu temaya geç";
        _temaButonu.ImageOptions.SvgImage = Gorunum.Ikon(koyu ? Gorunum.Ikonlar.Gunes : Gorunum.Ikonlar.Ay);
        _temaButonu.ImageOptions.SvgImageSize = new Size(18, 18);
        _temaButonu.PaintStyle = BarItemPaintStyle.Standard;
    }

    private async Task TemaDegistirAsync()
    {
        var yeni = Gorunum.KoyuMu ? TemaTercihi.Acik : TemaTercihi.Koyu;
        Gorunum.TemaUygula(yeni);
        TemaButonunuGuncelle();
        if (_aktifSayfa is not null) await _aktifSayfa.YenileAsync();   // durum renkleri temaya göre değişir

        if (Oturum.Kullanici is { } k)
        {
            k.Tema = yeni;
            try
            {
                await using var db = DbBaglanti.Olustur();
                await new GirisServisi(db).TemaKaydetAsync(k.Id, yeni);
            }
            catch { /* tercih kaydedilemese de tema değişmiş olur */ }
        }
    }

    // ------------------------------------------------------------------ Sayfalar
    private async Task SayfaGosterAsync(string anahtar)
    {
        if (!_sayfaFabrikalari.TryGetValue(anahtar, out var fabrika)) return;
        if (!_acikSayfalar.TryGetValue(anahtar, out var sayfa))
        {
            sayfa = fabrika();
            sayfa.SayfayaGitIstendi += async (_, hedef) => await SayfaGosterAsync(hedef);
            _acikSayfalar[anahtar] = sayfa;
        }

        if (_menuElemanlari.TryGetValue(anahtar, out var eleman)) _menu.SelectedElement = eleman;
        if (!ReferenceEquals(_aktifSayfa, sayfa))
        {
            _icerik.SuspendLayout();
            _icerik.Controls.Clear();
            _icerik.Controls.Add(sayfa);
            _icerik.ResumeLayout();
            _aktifSayfa = sayfa;
        }
        Text = $"{sayfa.Baslik} · depoStokTakip";
        await sayfa.YenileAsync();
    }

    // ------------------------------------------------------------------ Arama (Ctrl+K)
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.K))
        {
            if (_arama.Links.Count > 0 && _arama.Links[0] is BarEditItemLink link) link.ShowEditor();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private async Task AraAsync(string metin, Control kutu)
    {
        if (string.IsNullOrWhiteSpace(metin) || metin.Trim().Length < 2) return;
        List<AramaSonucu> sonuclar;
        try
        {
            await using var db = DbBaglanti.Olustur();
            sonuclar = await new GenelAramaServisi(db).AraAsync(metin);
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(this, ex.GetBaseException().Message, "Arama yapılamadı");
            return;
        }

        var konum = kutu.PointToScreen(new Point(0, kutu.Height + 4));
        using var pencere = new AramaSonuclariFormu(metin, sonuclar) { Location = konum, Width = Math.Max(kutu.Width, 420) };
        if (pencere.ShowDialog(this) == DialogResult.OK && pencere.Secilen is { } secilen)
        {
            var hedef = secilen.Tur switch
            {
                AramaSonucTuru.Urun => "stok",
                AramaSonucTuru.Goz => "depo3b",
                AramaSonucTuru.Sevkiyat => "sevkiyat",
                _ => "pano"
            };
            await SayfaGosterAsync(hedef);
        }
    }
}
