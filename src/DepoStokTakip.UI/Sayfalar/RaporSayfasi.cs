using DepoStokTakip.Business.Raporlar;
using DepoStokTakip.DataAccess;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Rapor seç, gör, Excel veya PDF olarak kaydet.</summary>
public class RaporSayfasi : Sayfa
{
    private readonly Rapor[] _raporlar = [new StokDurumRaporu(), new LotRaporu(), new HareketRaporu(), new AbcRaporu(), new EnCokCikanRaporu(), new OperatorRaporu(), new TeslimatRaporu(), new SayimDogrulukRaporu(), .. DonemRaporu.Hazir(DateTime.Now)];
    private readonly ComboBoxEdit _secim = new() { Width = Gorunum.O(240) };
    private readonly LabelControl _ozet;
    private readonly GridControl _izgara = new();
    private readonly GridView _gorunum;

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
            Arayuz.Dugme("PDF'e aktar", 120, (_, _) => Kaydet("PDF dosyası|*.pdf", d => Baski.Pdf(_izgara, _secim.Text, "", d))),
            Arayuz.Birincil(Arayuz.Dugme("Önizle ve yazdır", 160, (_, _) => Baski.Onizle(this, _izgara, _secim.Text, ""))));

        _gorunum = Arayuz.Izgara(_izgara, "Bu rapor için kayıt yok");
        _gorunum.OptionsView.ShowGroupPanel = false;
        _gorunum.OptionsView.ShowAutoFilterRow = true;

        Controls.Add(new KartPanel("", _izgara));
        Controls.Add(cubuk);
        Controls.Add(baslik);
    }

    public override async Task YenileAsync()
    {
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
}
