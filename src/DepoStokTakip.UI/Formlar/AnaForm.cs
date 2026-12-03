using System.ComponentModel;
using DepoStokTakip.Business.Guvenlik;
using DepoStokTakip.Business.Pano;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.UI.Ortak;
using DepoStokTakip.UI.Sayfalar;
using DevExpress.XtraBars;
using DevExpress.XtraBars.FluentDesignSystem;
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
    private readonly KoyuMenu _menu = new();
    private readonly FluentDesignFormControl _ustCubuk = new();
    private readonly FluentFormDefaultManager _yonetici;
    private readonly BarEditItem _arama = new();
    private readonly RepositoryItemButtonEdit _aramaKutusu = new();
    private readonly BarButtonItem _temaButonu = new();
    private readonly BarButtonItem _zilButonu = new();
    private readonly DevExpress.XtraBars.Alerter.AlertControl _bildirim = new();
    private readonly BarStaticItem _kullaniciEtiketi = new();
    private readonly BarEditItem _depoSecici = new();
    private string? _bekleyenGrup;
    private readonly BarButtonItem _cikisButonu = new();

    private readonly Dictionary<string, Func<Sayfa>> _sayfaFabrikalari = new();
    private readonly Dictionary<string, Sayfa> _acikSayfalar = new();
    private Sayfa? _aktifSayfa;

    public bool CikisYapildi { get; private set; }

    public AnaForm()
    {
        _yonetici = new FluentFormDefaultManager(new Container());
        ((ISupportInitialize)_ustCubuk).BeginInit();
        ((ISupportInitialize)_yonetici).BeginInit();
        SuspendLayout();

        Text = DepoStokTakip.Business.Ortak.Firma.KisaAd;
        IconOptions.SvgImage = Gorunum.Ikon(Gorunum.Ikonlar.Logo, Gorunum.Vurgu);
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(1100, 680);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;

        Oturum.DepolariYukle();
        MenuyuKur();
        UstCubuguKur();

        _icerik.Dock = DockStyle.Fill;
        Controls.Add(_icerik);
        Controls.Add(_menu);
        Controls.Add(_ustCubuk);
        ControlContainer = _icerik;
        FluentDesignFormControl = _ustCubuk;

        ((ISupportInitialize)_yonetici).EndInit();
        ((ISupportInitialize)_ustCubuk).EndInit();
        ResumeLayout(false);

        DepoStokTakip.Business.Ortak.LogServisi.Oturumdaki = Oturum.Kullanici?.Id;
        DepoStokTakip.Business.Ortak.BildirimMerkezi.Yayinlandi += BildirimGeldi;
        Oturum.DepoDegisti += DepoDegisti;
        FormClosed += (_, _) => { DepoStokTakip.Business.Ortak.BildirimMerkezi.Yayinlandi -= BildirimGeldi; Oturum.DepoDegisti -= DepoDegisti; };
        Shown += async (_, _) => { await SayfaGosterAsync("pano"); await ZiliGuncelleAsync(); };
    }

    // ------------------------------------------------------------------ Menü
    private void MenuyuKur()
    {
        _menu.Secildi += async (_, anahtar) => await SayfaGosterAsync(anahtar);

        Ekle("pano", "Pano", Gorunum.Ikonlar.Pano, () => new PanoSayfasi());
        Ekle("depolar", "Depolar (merkez)", Gorunum.Ikonlar.Logo, () => new DepolarSayfasi());
        Ekle("personel", "Birimler ve personel", Gorunum.Ikonlar.Kullanici, () => new PersonelSayfasi());
        Ekle("uyari", "Uyarılar ve kayıtlar", Gorunum.Ikonlar.Bildirim, () => new UyariSayfasi());
        Grup("OPERASYON");
        Ekle("stok", "Stok", Gorunum.Ikonlar.Stok, () => new StokSayfasi());
        Ekle("giris", "Mal kabul", Gorunum.Ikonlar.Giris, () => new MalKabulSayfasi());
        Ekle("cikis", "Sipariş ve toplama", Gorunum.Ikonlar.Cikis, () => new SiparisSayfasi());
        Ekle("paket", "Paketleme ve ikmal", Gorunum.Ikonlar.Stok, () => new PaketlemeSayfasi());
        Ekle("sevkiyat", "Sevkiyatlar", Gorunum.Ikonlar.Sevkiyat, () => new SevkiyatSayfasi());
        Ekle("transfer", "Depolar arası transfer", Gorunum.Ikonlar.Sevkiyat, () => new TransferSayfasi());
        Ekle("harita", "Harita", Gorunum.Ikonlar.Ucak, () => new HaritaSayfasi());
        Ekle("sayim", "Sayım, iade, fire", Gorunum.Ikonlar.Uyari, () => new SayimSayfasi());
        Ekle("depo", "Depo işlemleri", Gorunum.Ikonlar.Depo3B, () => new DepoIslemSayfasi());
        Ekle("rampa", "Rampa takvimi", Gorunum.Ikonlar.Sevkiyat, () => new RampaSayfasi());
        Ekle("kamera", "Kameralar", Gorunum.Ikonlar.Kamera, () => new KameraSayfasi());
        Ekle("terminal", "El terminali", Gorunum.Ikonlar.Barkod, () => new TerminalSayfasi());
        Grup("ANALİZ");
        Ekle("depo3b", "3D depo", Gorunum.Ikonlar.Depo3B, () => new Depo3BSayfasi());
        Ekle("tahmin", "Stok tahmini", Gorunum.Ikonlar.Tahmin, () => new TahminSayfasi());
        Ekle("rapor", "Raporlar", Gorunum.Ikonlar.Rapor, () => new RaporSayfasi());
        Ekle("rota", "Toplama rotası", Gorunum.Ikonlar.Tahmin, () => new RotaSayfasi());
        Ekle("asistan", "Asistan", Gorunum.Ikonlar.Asistan, () => new AsistanSayfasi());
        Grup("SİSTEM");
        Ekle("iplikkart", "İplik kartları", Gorunum.Ikonlar.Stok, () => new IplikKartSayfasi());
        Ekle("carikart", "Cari kartlar", Gorunum.Ikonlar.Kullanici, () => new CariKartSayfasi());
        Ekle("ayarlar", "Ayarlar", Gorunum.Ikonlar.Ayarlar, () => new AyarlarSayfasi());
    }

    /// <summary>Grup başlığı, altında yetkili olunan en az bir ekran varsa yazılır.</summary>
    private void Grup(string baslik) => _bekleyenGrup = baslik;

    private void Ekle(string anahtar, string baslik, string ikon, Func<Sayfa> fabrika)
    {
        if (!Oturum.Profil.Gorur(anahtar)) return;
        if (_bekleyenGrup is not null) { _menu.Grup(_bekleyenGrup); _bekleyenGrup = null; }
        _sayfaFabrikalari[anahtar] = fabrika;
        _menu.Ekle(anahtar, baslik, ikon);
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

        _zilButonu.Caption = "Uyarılar";
        _zilButonu.Alignment = BarItemLinkAlignment.Right;
        _zilButonu.PaintStyle = BarItemPaintStyle.CaptionGlyph;
        Gorunum.IkonBagla(Gorunum.Ikonlar.Bildirim, svg => _zilButonu.ImageOptions.SvgImage = svg);
        _zilButonu.ImageOptions.SvgImageSize = new Size(18, 18);
        _zilButonu.ItemClick += async (_, _) => await SayfaGosterAsync("uyari");
        DepoSeciciyiKur();
        _ustCubuk.Items.AddRange(new BarItem[] { _zilButonu, _arama, _depoSecici, _temaButonu, _kullaniciEtiketi, _cikisButonu });
        _ustCubuk.TitleItemLinks.Add(_arama);
        _ustCubuk.TitleItemLinks.Add(_depoSecici);
        _ustCubuk.TitleItemLinks.Add(_cikisButonu);
        _ustCubuk.TitleItemLinks.Add(_kullaniciEtiketi);
        _ustCubuk.TitleItemLinks.Add(_temaButonu);
        _ustCubuk.TitleItemLinks.Add(_zilButonu);
    }

    /// <summary>Genel merkez depolar arasında geçer; diğer kullanıcılar yalnız kendi deposunun adını görür.</summary>
    private void DepoSeciciyiKur()
    {
        var liste = new RepositoryItemComboBox { TextEditStyle = TextEditStyles.DisableTextEditor, DropDownRows = 16, AutoHeight = false };
        _depoSecici.Edit = liste;
        _depoSecici.EditWidth = 270;
        _depoSecici.EditHeight = 32;
        DepoListesiniDoldur();
        _depoSecici.Enabled = Oturum.Profil.TumDepolar;
        _depoSecici.EditValueChanged += (_, _) => { if (_depoSecici.EditValue is Secenek { Deger: int id }) Oturum.DepoSec(id); };
    }

    private void DepoListesiniDoldur()
    {
        var liste = (RepositoryItemComboBox)_depoSecici.Edit;
        liste.Items.Clear();
        foreach (var d in Oturum.Depolar) liste.Items.Add(new Secenek(d.Id, d.Ad));
        _depoSecici.EditValue = liste.Items.Cast<Secenek>().FirstOrDefault(s => Equals(s.Deger, Oturum.Depo?.Id));
    }

    private async void DepoDegisti(object? kaynak, EventArgs e)
    {
        DepoListesiniDoldur();
        // Olayı tetikleyen sayfa yeniden kurulacağı için işi olay döngüsüne bırakırız
        await Task.Yield();
        await SayfalariYenidenKurAsync();
        await ZiliGuncelleAsync();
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
        await SayfalariYenidenKurAsync();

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
    /// <summary>Sayfalar renklerini kurulurken aldığı için tema değişince hepsi atılıp açık olan yeniden kurulur.</summary>
    private async Task SayfalariYenidenKurAsync()
    {
        var acik = _acikSayfalar.FirstOrDefault(p => ReferenceEquals(p.Value, _aktifSayfa)).Key ?? "pano";
        _icerik.Controls.Clear();
        _aktifSayfa = null;
        foreach (var eski in _acikSayfalar.Values) eski.Dispose();
        _acikSayfalar.Clear();
        await SayfaGosterAsync(acik);
    }

    private async Task SayfaGosterAsync(string anahtar)
    {
        if (!_sayfaFabrikalari.TryGetValue(anahtar, out var fabrika)) return;
        if (!_acikSayfalar.TryGetValue(anahtar, out var sayfa))
        {
            sayfa = fabrika();
            sayfa.SayfayaGitIstendi += async (_, hedef) => await SayfaGosterAsync(hedef);
            _acikSayfalar[anahtar] = sayfa;
        }

        _menu.Sec(anahtar);
        if (!ReferenceEquals(_aktifSayfa, sayfa))
        {
            _icerik.SuspendLayout();
            _icerik.Controls.Clear();
            _icerik.Controls.Add(sayfa);
            _icerik.ResumeLayout();
            _aktifSayfa = sayfa;
        }
        sayfa.SayfaZemininiUygula();
        _icerik.BackColor = Gorunum.SayfaZemin;
        Text = $"{sayfa.Baslik} · {DepoStokTakip.Business.Ortak.Firma.KisaAd}";
        await sayfa.YenileAsync();
    }

    // ------------------------------------------------------------------ Bildirimler (Observer)
    private async void BildirimGeldi(object? kaynak, string mesaj)
    {
        if (!IsHandleCreated || IsDisposed) return;
        BeginInvoke(() => _bildirim.Show(this, DepoStokTakip.Business.Ortak.Firma.KisaAd, mesaj));
        await ZiliGuncelleAsync();
    }

    private async Task ZiliGuncelleAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var adet = (await new DepoStokTakip.Business.Ortak.UyariServisi(db).ListeAsync()).Count;
            if (!IsDisposed) _zilButonu.Caption = adet == 0 ? "Uyarılar" : $"{adet} uyarı";
        }
        catch { /* uyarı sayısı alınamazsa zil sayısız kalır */ }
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
