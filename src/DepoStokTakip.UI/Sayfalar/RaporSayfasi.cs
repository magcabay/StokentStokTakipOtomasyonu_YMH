using DepoStokTakip.Business.Raporlar;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Rapor seç, gör, Excel veya PDF olarak kaydet.</summary>
public class RaporSayfasi : Sayfa
{
    private readonly List<Rapor> _raporlar = [new StokDurumRaporu(), new LotRaporu(), new HareketRaporu(), new AbcRaporu(), new EnCokCikanRaporu(), new OperatorRaporu(), new TeslimatRaporu(), new SayimDogrulukRaporu(),
        new StokYaslandirmaRaporu(), new StokDevirRaporu(), new TedarikciPerformansRaporu(), new SiparisKarsilamaRaporu(), .. DonemRaporu.Hazir(DateTime.Now)];
    private readonly ComboBoxEdit _secim = new() { Width = Gorunum.O(240) };
    private readonly LabelControl _ozet;
    private readonly GridControl _izgara = new();
    private readonly GridView _gorunum;
    private bool _arsivYuklendi;

    public override string Baslik => "Raporlar";

    public RaporSayfasi()
    {
        _ozet = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_ozet);
        baslik.Controls.Add(Etiket("Raporlar", Gorunum.BaslikFont));

        foreach (var r in _raporlar) _secim.Properties.Items.Add(r.Ad);
        _secim.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _secim.SelectedIndex = 0;
        _secim.Margin = new Padding(0, 4, 8, 0);
        _secim.SelectedIndexChanged += async (_, _) => await YenileAsync();
        var cubuk = Arayuz.Cubuk(52, _secim,
            Arayuz.Dugme("Excel'e aktar", 130, (_, _) => Kaydet("Excel dosyası|*.xlsx", d => _gorunum!.ExportToXlsx(d))),
            Arayuz.Dugme("PDF'e aktar", 120, (_, _) => Kaydet("PDF dosyası|*.pdf", d => Baski.Pdf(_izgara, _secim.Text, _ozet.Text, d))),
            DonemKapatDugmesi(),
            Arayuz.Birincil(Arayuz.Dugme("Önizle ve yazdır", 160, (_, _) => Baski.Onizle(this, _izgara, _secim.Text, _ozet.Text))));

        _gorunum = Arayuz.Izgara(_izgara, "Bu rapor için kayıt yok");
        _gorunum.OptionsView.ShowGroupPanel = false;
        _gorunum.OptionsView.ShowAutoFilterRow = true;

        Controls.Add(new KartPanel("", _izgara));
        Controls.Add(cubuk);
        Controls.Add(baslik);
    }

    public override async Task YenileAsync()
    {
        await ArsivleriEkleAsync();
        var rapor = _raporlar[Math.Max(0, _secim.SelectedIndex)];
        try
        {
            await using var db = DbBaglanti.Olustur();
            var tablo = await rapor.UretAsync(db);
            _gorunum.Columns.Clear();
            _izgara.DataSource = tablo;
            _gorunum.PopulateColumns();
            foreach (DevExpress.XtraGrid.Columns.GridColumn c in _gorunum.Columns)
            {
                if (c.ColumnType != typeof(decimal)) continue;
                c.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
                c.DisplayFormat.FormatString = "#,##0.##";
            }
            _gorunum.BestFitColumns();
            if (_gorunum.Columns["Tarih"] is { } tarih)
            {
                tarih.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
                tarih.DisplayFormat.FormatString = "dd.MM.yyyy HH:mm";
            }
            _ozet.Text = $"{rapor.Aciklama} · {tablo.Rows.Count} satır";
        }
        catch (Exception ex) { _ozet.Text = "Rapor üretilemedi: " + ex.GetBaseException().Message; }
    }

    private void Kaydet(string suzgec, Action<string> aktar)
    {
        using var pencere = new SaveFileDialog { Filter = suzgec, FileName = $"{_secim.Text}-{DateTime.Now:yyyyMMdd}" };
        if (pencere.ShowDialog(FindForm()) != DialogResult.OK) return;
        try { aktar(pencere.FileName); }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    /// <summary>Arşivlenmiş dönemler rapor listesine bir kez eklenir (her biri ayrı DonemArsivRaporu nesnesi).</summary>
    private async Task ArsivleriEkleAsync()
    {
        if (_arsivYuklendi) return;
        _arsivYuklendi = true;
        try
        {
            await using var db = DbBaglanti.Olustur();
            foreach (var k in await new DonemKapanisServisi(db).KapanislarAsync())
            {
                _raporlar.Add(new DonemArsivRaporu(k));
                _secim.Properties.Items.Add(_raporlar[^1].Ad);
            }
        }
        catch (Exception ex) { _ozet.Text = "Arşiv okunamadı: " + ex.GetBaseException().Message; }
    }

    private Control DonemKapatDugmesi()
    {
        var dugme = Arayuz.Dugme("Dönemi kapat", 130, async (_, _) => await DonemKapatAsync());
        dugme.Visible = Oturum.Profil.Gorur("ayarlar");
        return dugme;
    }

    private async Task DonemKapatAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var servis = new DonemKapanisServisi(db);
            var (yil, ay) = await servis.SiradakiDonemAsync(DateTime.Now);
            var kapsam = Oturum.Depo?.Ad ?? "tüm depolar";
            if (!Arayuz.Onay(this, $"{ay:00}.{yil} dönemi {kapsam} için kapatılsın mı?\n\nDönem sonu envanteri arşive yazılır ve bu aydan önceye stok hareketi girilemez. Geri alınamaz."))
                return;
            var sonuc = await servis.KapatAsync(yil, ay, Oturum.Kullanici?.Id);
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
            _raporlar.Add(new DonemArsivRaporu(sonuc.Veri!));
            _secim.Properties.Items.Add(_raporlar[^1].Ad);
            _secim.SelectedIndex = _raporlar.Count - 1;
            _ozet.Text = sonuc.Mesaj;
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }
}
