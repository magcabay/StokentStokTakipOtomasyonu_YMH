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
    private readonly BarButtonItem _cikisButonu = new();

    private readonly Dictionary<string, Func<Sayfa>> _sayfaFabrikalari = new();
    private readonly Dictionary<string, (string Baslik, string Ikon, bool Menude, List<AltSayfa> Altlar)> _gruplar = new();
    private readonly Dictionary<string, SekmeliSayfa> _acikSayfalar = new();
    private SekmeliSayfa? _aktifSayfa;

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
    /// <summary>Menüde yedi başlık; her başlığın altındaki ekranlar sayfada sekme olarak açılır.</summary>
    private void MenuyuKur()
    {
        _menu.Secildi += async (_, anahtar) => await SayfaGosterAsync(anahtar);
        _menu.DarDegisti += (_, _) => { foreach (var s in _acikSayfalar.Values) s.SeritGorunur = _menu.Dar; };

        Grup("g-pano", "Pano", Gorunum.Ikonlar.Pano);
        Ekle("pano", "Genel durum", () => new PanoSayfasi());
        Ekle("uyari", "Uyarılar ve kayıtlar", () => new UyariSayfasi());
        Grup("g-stok", "Stok", Gorunum.Ikonlar.Stok);
        Ekle("stok", "Stok", () => new StokSayfasi());
        Ekle("lot", "Lot izleme", () => new LotIzlemeSayfasi());
        Ekle("sayim", "Sayım, iade, fire", () => new SayimSayfasi());
        Grup("g-depo", "Depo", Gorunum.Ikonlar.Depo);
        Ekle("depo", "Depo işlemleri", () => new DepoIslemSayfasi());
        Ekle("depo3b", "3D depo", () => new Depo3BSayfasi());
        Ekle("transfer", "Depolar arası transfer", () => new TransferSayfasi());
        Grup("g-kabul", "Mal kabul", Gorunum.Ikonlar.Giris);
        Ekle("giris", "Mal kabul", () => new MalKabulSayfasi());
        Ekle("satinalma", "Satın alma", () => new SatinAlmaSayfasi());
        Ekle("rampa", "Rampa takvimi", () => new RampaSayfasi());
        Grup("g-siparis", "Sipariş ve sevkiyat", Gorunum.Ikonlar.Cikis);
        Ekle("cikis", "Sipariş ve toplama", () => new SiparisSayfasi());
        Ekle("rota", "Toplama rotası", () => new RotaSayfasi());
        Ekle("paket", "Paketleme ve ikmal", () => new PaketlemeSayfasi());
        Ekle("sevkiyat", "Sevkiyatlar", () => new SevkiyatSayfasi());
        Grup("g-izleme", "İzleme", Gorunum.Ikonlar.Kamera);
        Ekle("kamera", "Kameralar", () => new KameraSayfasi());
        Ekle("harita", "Harita", () => new HaritaSayfasi());
        Grup("g-rapor", "Raporlar", Gorunum.Ikonlar.Rapor);
        Ekle("rapor", "Raporlar", () => new RaporSayfasi());
        Ekle("tahmin", "Stok tahmini", () => new TahminSayfasi());
        Grup("g-yonetim", "Yönetim", Gorunum.Ikonlar.Ayarlar);
        Ekle("depolar", "Depolar", () => new DepolarSayfasi());
        Ekle("personel", "Birimler ve personel", () => new PersonelSayfasi());
        Ekle("iplikkart", "İplik kartları", () => new IplikKartSayfasi());
        Ekle("carikart", "Cari kartlar", () => new CariKartSayfasi());
        Ekle("ayarlar", "Ayarlar", () => new AyarlarSayfasi());
        // Menünün altında "Araçlar" bölümünde
        Grup("g-asistan", "Asistan", Gorunum.Ikonlar.Asistan, menude: false);
        Ekle("asistan", "Asistan", () => new AsistanSayfasi());
        Grup("g-terminal", "El terminali", Gorunum.Ikonlar.Barkod, menude: false);
        Ekle("terminal", "El terminali", () => new TerminalSayfasi());

        foreach (var (anahtar, g) in _gruplar.Where(g => g.Value.Menude && g.Value.Altlar.Count > 0))
            _menu.Ekle(anahtar, g.Baslik, g.Ikon, g.Altlar.Select(a => (a.Anahtar, a.Baslik)));
        // Araçlar menünün altında ayrı bölüm
        var araclar = _gruplar.Where(g => !g.Value.Menude && g.Value.Altlar.Count > 0).ToList();
        if (araclar.Count > 0) _menu.Grup("ARAÇLAR");
        foreach (var (anahtar, g) in araclar) _menu.Ekle(anahtar, g.Baslik, g.Ikon);
    }

    private string _sonGrup = "";

    private void Grup(string anahtar, string baslik, string ikon, bool menude = true)
    {
        _gruplar[anahtar] = (baslik, ikon, menude, new List<AltSayfa>());
        _sonGrup = anahtar;
    }

    /// <summary>Ekran yalnız rolün görebildiği ekransa eklenir; boş kalan başlık menüde çıkmaz.</summary>
    private void Ekle(string anahtar, string baslik, Func<Sayfa> fabrika)
    {
        if (!Oturum.Profil.Gorur(anahtar)) return;
        _sayfaFabrikalari[anahtar] = fabrika;
        _gruplar[_sonGrup].Altlar.Add(new AltSayfa(anahtar, baslik, fabrika));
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
        var acik = _aktifSayfa?.AktifAnahtar ?? "pano";
        _icerik.Controls.Clear();
        _aktifSayfa = null;
        foreach (var eski in _acikSayfalar.Values) eski.Dispose();
        _acikSayfalar.Clear();
        await SayfaGosterAsync(acik);
    }

    /// <summary>Anahtar bir menü başlığı ya da altındaki bir ekran olabilir; ekran verilirse o sekme açılır.</summary>
    private async Task SayfaGosterAsync(string anahtar)
    {
        string? suzgec = null;
        if (anahtar.IndexOf('?') is var soru and > 0) (anahtar, suzgec) = (anahtar[..soru], anahtar[(soru + 1)..]);
        var grupAnahtari = _gruplar.ContainsKey(anahtar) ? anahtar
            : _gruplar.FirstOrDefault(g => g.Value.Altlar.Any(a => a.Anahtar == anahtar)).Key;
        if (grupAnahtari is null || _gruplar[grupAnahtari].Altlar.Count == 0) return;
        if (!_acikSayfalar.TryGetValue(grupAnahtari, out var kap))
        {
            var g = _gruplar[grupAnahtari];
            kap = new SekmeliSayfa(g.Baslik, g.Altlar) { SeritGorunur = _menu.Dar };
            kap.SayfayaGitIstendi += async (_, hedef) => await SayfaGosterAsync(hedef);
            var k = kap;
            var ga = grupAnahtari;
            k.EkranDegisti += (_, _) =>
            {
                if (!ReferenceEquals(_aktifSayfa, k)) return;
                Text = $"{k.Baslik} · {DepoStokTakip.Business.Ortak.Firma.KisaAd}";
                _menu.Sec(ga, k.AktifAnahtar);   // sekmeden geçilse de menü işareti izler
            };
            _acikSayfalar[grupAnahtari] = kap;
        }

        if (!ReferenceEquals(_aktifSayfa, kap))
        {
            _icerik.SuspendLayout();
            _icerik.Controls.Clear();
            _icerik.Controls.Add(kap);
            _icerik.ResumeLayout();
            _aktifSayfa = kap;
        }
        kap.SayfaZemininiUygula();
        _icerik.BackColor = Gorunum.SayfaZemin;
        // Menü başlığına basılınca o başlıkta en son açık sekme kalır
        await kap.SecAsync(anahtar == grupAnahtari ? kap.AktifAnahtar : anahtar, suzgec);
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
            var o = await new PanoServisi(db).OzetAsync();
            if (!IsDisposed)
                _menu.OzetYaz(Oturum.Depo?.Ad ?? "", [
                    ("Kritik stok", o.KritikUrunSayisi.ToString(), o.KritikUrunSayisi > 0 ? Color.FromArgb(248, 113, 113) : Color.FromArgb(74, 222, 128)),
                    ("Doluluk", $"%{o.DolulukYuzdesi:0}", Color.FromArgb(167, 139, 250)),
                    ("Yoldaki araç", o.YoldakiAracSayisi.ToString(), Color.FromArgb(96, 165, 250)),
                    ("Bugün gelen / giden", $"{o.BugunGelenAracSayisi} / {o.BugunGidenAracSayisi}", Color.FromArgb(251, 146, 60))]);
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
                AramaSonucTuru.Urun => $"stok?urun:{secilen.Id}",
                AramaSonucTuru.Goz => "depo3b?bul:" + secilen.Baslik,
                AramaSonucTuru.Sevkiyat => "sevkiyat?bul:" + secilen.Baslik,
                AramaSonucTuru.Cari => "carikart?bul:" + secilen.Baslik,
                _ => "pano"
            };
            await SayfaGosterAsync(hedef);
        }
    }
}
