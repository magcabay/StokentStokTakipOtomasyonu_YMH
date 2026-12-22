using DepoStokTakip.Business.Kameralar;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using Microsoft.Web.WebView2.WinForms;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Rampa ve forklift kameraları; rampada plaka okutup beklenen tırı doğrulama.</summary>
public class KameraSayfasi : Sayfa
{
    private readonly TableLayoutPanel _duvar = new() { Dock = DockStyle.Fill, BackColor = Color.Transparent };
    private readonly ComboBoxEdit _kamera = Giris.Liste(), _kaynak = Giris.Liste([
        new Secenek(GoruntuKaynagi.Benzetim, "Benzetim"), new Secenek(GoruntuKaynagi.BilgisayarKamerasi, "Bu bilgisayarın kamerası"),
        new Secenek(GoruntuKaynagi.AgKamerasi, "Ağ (IP) kamerası")]);
    private readonly TextEdit _adres = Giris.Metin("http://.../snapshot.jpg"), _plaka = Giris.Metin("34 ABC 123");
    private readonly GridControl _beklenenIzgara = new();
    private readonly GridView _beklenen;
    private readonly LabelControl _durum;
    private List<Kamera> _kameralar = [];
    /// <summary>Sahanın 3D canlandırması: tırlar kapıdan girer, rampaya yanaşır, boşaltılır.</summary>
    private readonly WebView2 _saha = new() { Dock = DockStyle.Fill };
    private bool _sahaAcik;

    public override string Baslik => "Kameralar";

    public KameraSayfasi()
    {
        _durum = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_durum);
        baslik.Controls.Add(Etiket(Baslik, Gorunum.BaslikFont));

        _kamera.SelectedIndexChanged += (_, _) =>
        {
            if (Secili() is not { } k) return;
            Giris.Sec(_kaynak, k.Kaynak);
            _adres.Text = k.Adres ?? "";
        };
        var form = Giris.Form(DockStyle.Top, 330, ("Kamera", _kamera), ("Görüntü kaynağı", _kaynak), ("Ağ kamerası adresi", _adres),
            ("", Arayuz.Dugme("Kaynağı kaydet", 200, async (_, _) => await KaynakKaydetAsync())),
            ("Plaka (rampa kamerası)", _plaka),
            ("", Arayuz.Birincil(Arayuz.Dugme("Plakayı kameradan oku", 220, async (_, _) => await OkuAsync()))),
            ("", Arayuz.Dugme("Yazılan plakayı doğrula", 220, async (_, _) => await DogrulaAsync(_plaka.Text))));
        form.Height = Gorunum.O(430);
        _beklenen = Arayuz.Izgara(_beklenenIzgara, "Bugün beklenen tır yok");
        var sag = new Panel { Dock = DockStyle.Right, Width = Gorunum.O(370), BackColor = Color.Transparent };
        sag.Controls.Add(Arayuz.Bolum("Bugün beklenen tırlar", _beklenenIzgara));
        sag.Controls.Add(form);

        var sekmeler = new XtraTabControl { Dock = DockStyle.Fill };
        sekmeler.TabPages.Add("3D saha").Controls.Add(_saha);
        sekmeler.TabPages.Add("Kamera duvarı").Controls.Add(_duvar);
        sekmeler.Padding = new Padding(0, 0, Gorunum.O(10), 0);
        Controls.Add(SekmeSeridi.Kapla(sekmeler));
        Controls.Add(sag);
        Controls.Add(baslik);
    }

    private Kamera? Secili() => _kameralar.FirstOrDefault(k => k.Id == Giris.Deger<int>(_kamera));

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var servis = new KameraServisi(db);
            _kameralar = await servis.ListeAsync();
            var beklenen = await servis.BugunBeklenenAsync();
            var oncekiSecim = Giris.Deger<int>(_kamera);
            Giris.Doldur(_kamera, _kameralar.Select(k => new Secenek(k.Id, $"{k.Ad} · {k.TurAdi}")));
            if (_kameralar.Any(k => k.Id == oncekiSecim)) Giris.Sec(_kamera, oncekiSecim);
            await DuvariKurAsync(servis, beklenen);
            if (!_sahaAcik)
            {
                _sahaAcik = true;
                var rampalar = _kameralar.OfType<RampaKamerasi>().Select(k => k.Ad.Split(' ')[0]).ToList();
                _ = WebSayfa.GosterAsync(_saha, "Web.saha.html", new
                {
                    depo = Oturum.Depo?.Ad ?? "",
                    rampalar,
                    araclar = beklenen.Select(b => new { plaka = b.Plaka, rampa = b.Rampa })
                });
            }
            _beklenenIzgara.DataSource = beklenen;
            Arayuz.Sutunlar(_beklenen, (nameof(BeklenenArac.Rampa), "Rampa", 60), (nameof(BeklenenArac.Plaka), "Plaka", 0),
                (nameof(BeklenenArac.Saat), "Saat", 60), (nameof(BeklenenArac.Durum), "Durum", 110));
            _beklenen.Columns[nameof(BeklenenArac.Saat)].DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            _beklenen.Columns[nameof(BeklenenArac.Saat)].DisplayFormat.FormatString = "HH:mm";
            _durum.Text = $"{_kameralar.Count} kamera · {beklenen.Count} tır bekleniyor · donanım yokken görüntü ve plaka okuma benzetimdir";
        }
        catch (Exception ex) { _durum.Text = "Kameralar yüklenemedi: " + ex.GetBaseException().Message; }
    }

    private async Task DuvariKurAsync(KameraServisi servis, List<BeklenenArac> beklenen)
    {
        var eskiler = _duvar.Controls.Cast<Control>().ToList();
        _duvar.Controls.Clear();
        eskiler.ForEach(c => c.Dispose());
        const int sutun = 2;
        var satir = Math.Max(1, (_kameralar.Count + 1) / sutun);
        _duvar.ColumnCount = sutun; _duvar.RowCount = satir;
        _duvar.ColumnStyles.Clear(); _duvar.RowStyles.Clear();
        for (var i = 0; i < sutun; i++) _duvar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / sutun));
        for (var i = 0; i < satir; i++) _duvar.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / satir));
        foreach (var k in _kameralar)
        {
            var g = KameraGorunumu.Olustur(k);
            g.AltYazi = k switch
            {
                RampaKamerasi r => beklenen.FirstOrDefault(b => b.RampaId == r.RampaId)?.Plaka ?? "",
                ForkliftKamerasi f => await servis.ForkliftKonumuAsync(f.ForkliftNo),
                _ => ""
            };
            g.Dock = DockStyle.Fill;
            g.Margin = new Padding(0, 0, Gorunum.O(8), Gorunum.O(8));
            g.Click += (_, _) => Giris.Sec(_kamera, k.Id);
            _duvar.Controls.Add(g);
        }
    }

    private async Task KaynakKaydetAsync()
    {
        if (Secili() is not { } k) return;
        await CalistirAsync(s => s.KaynakAyarlaAsync(k.Id, Giris.Deger<GoruntuKaynagi>(_kaynak), _adres.Text));
    }

    private async Task OkuAsync()
    {
        if (Secili() is not RampaKamerasi r) { Arayuz.Hata(this, "Önce bir rampa kamerası seçin."); return; }
        try
        {
            await using var db = DbBaglanti.Olustur();
            var plaka = await new BenzetimPlakaOkuyucu(db).OkuAsync(r);
            if (plaka is null) { Arayuz.Hata(this, "Bu rampada bugün okunacak tır yok."); return; }
            _plaka.Text = plaka;
            if (_saha.CoreWebView2 is not null) _ = _saha.CoreWebView2.ExecuteScriptAsync($"window.plakaOkundu && plakaOkundu({WebSayfa.JsonYaz(plaka)})");
            await DogrulaAsync(plaka);
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task DogrulaAsync(string plaka)
    {
        if (Secili() is not RampaKamerasi r) { Arayuz.Hata(this, "Önce bir rampa kamerası seçin."); return; }
        await CalistirAsync(s => s.PlakaIsleAsync(r.RampaId, plaka, Oturum.Kullanici?.Id));
    }

    private async Task CalistirAsync(Func<KameraServisi, Task<Business.Ortak.Sonuc>> islem)
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = await islem(new KameraServisi(db));
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
            await YenileAsync();
            _durum.Text = sonuc.Mesaj;
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }
}
