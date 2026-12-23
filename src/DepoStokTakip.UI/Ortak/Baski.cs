using DepoStokTakip.Business.Ortak;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraPrinting;
using DevExpress.XtraPrinting.BarCode;

namespace DepoStokTakip.UI.Ortak;

public record EtiketBilgisi(string Baslik, string Satir1, string Satir2, string Barkod, bool Gs1 = false);

/// <summary>Tüm baskılar: firma antetli rapor / fiş (önizleme ve PDF) ve barkodlu koli etiketleri.</summary>
public static class Baski
{
    private static readonly Color Lacivert = Color.FromArgb(23, 37, 84);

    private static PrintableComponentLink Hazirla(PrintingSystem ps, GridControl izgara, string baslik, string altBaslik, bool imza)
    {
        var link = new PrintableComponentLink(ps) { Component = izgara, Landscape = !imza, PaperKind = DevExpress.Drawing.Printing.DXPaperKind.A4 };
        link.Margins.Left = link.Margins.Right = 50;
        link.Margins.Top = link.Margins.Bottom = 50;
        link.CreateReportHeaderArea += (_, e) =>
        {
            var g = e.Graph;
            var en = g.ClientPageSize.Width;
            Yaz(g, Firma.Ad, 16, true, Lacivert, 0, 0, en * 0.7f, 38);
            Yaz(g, $"{DateTime.Now:dd.MM.yyyy HH:mm}", 9, false, Color.DimGray, en * 0.7f, 10, en * 0.3f, 18, true);
            Yaz(g, Firma.Adres + "  ·  " + Firma.Iletisim, 8, false, Color.DimGray, 0, 40, en, 20);
            var cizgi = new VisualBrick { BackColor = Lacivert, Sides = BorderSide.None };
            g.DrawBrick(cizgi, new RectangleF(0, 64, en, 2));
            Yaz(g, baslik, 13, true, Color.Black, 0, 74, en, 32);
            Yaz(g, altBaslik, 9, false, Color.DimGray, 0, 108, en, 26);
        };
        link.CreateReportFooterArea += (_, e) =>
        {
            var g = e.Graph;
            var en = g.ClientPageSize.Width;
            if (imza)
            {
                var kim = new[] { "Hazırlayan", "Toplayan", "Teslim alan" };
                for (var i = 0; i < kim.Length; i++)
                    Yaz(g, kim[i] + "\n\n\nİmza: ....................", 9, false, Color.Black, i * en / 3, 30, en / 3, 80);
            }
            Yaz(g, Firma.DemoNotu, 7.5f, false, Color.Gray, 0, imza ? 120 : 12, en, 14);
        };
        link.CreateMarginalFooterArea += (_, e) =>
            e.Graph.DrawPageInfo(PageInfo.NumberOfTotal, "Sayfa {0} / {1}", Color.DimGray,
                new RectangleF(0, 0, e.Graph.ClientPageSize.Width, 18), BorderSide.None);
        return link;
    }

    /// <summary>
    /// Baskı düzeni ekrandan bağımsızdır: sütunlar içeriğe göre genişler ve kâğıda sığdırılır, satırlar sıklaşır.
    /// Ekrandaki tablo belge hazırlanınca eski hâline döner.
    /// </summary>
    private static void BelgeOlustur(PrintableComponentLink link, GridControl izgara)
    {
        if (izgara.MainView is not GridView v) { link.CreateDocument(); return; }
        var satirBoyu = v.RowHeight;
        var otomatik = v.OptionsView.ColumnAutoWidth;
        var sutunlar = v.VisibleColumns.Select(s => (Sutun: s, s.Width, s.MinWidth, s.MaxWidth, Sabit: s.OptionsColumn.FixedWidth)).ToList();
        v.BeginUpdate();
        try
        {
            v.OptionsPrint.AutoWidth = true;
            v.OptionsPrint.UsePrintStyles = true;
            v.AppearancePrint.Row.Font = new Font("Segoe UI", 8f);
            v.AppearancePrint.HeaderPanel.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
            v.RowHeight = Gorunum.O(24);
            v.OptionsView.ColumnAutoWidth = false;
            foreach (var s in sutunlar) { s.Sutun.OptionsColumn.FixedWidth = false; s.Sutun.MaxWidth = 0; }
        }
        finally { v.EndUpdate(); }
        try
        {
            v.BestFitColumns();
            link.CreateDocument();
        }
        finally
        {
            v.BeginUpdate();
            v.RowHeight = satirBoyu;
            foreach (var s in sutunlar) { s.Sutun.MinWidth = s.MinWidth; s.Sutun.MaxWidth = s.MaxWidth; s.Sutun.Width = s.Width; s.Sutun.OptionsColumn.FixedWidth = s.Sabit; }
            v.OptionsView.ColumnAutoWidth = otomatik;
            v.EndUpdate();
        }
    }

    private static void Yaz(BrickGraphics g, string metin, float punto, bool kalin, Color renk,
        float x, float y, float en, float boy, bool saga = false)
    {
        var kutu = new TextBrick
        {
            Text = metin, ForeColor = renk, BackColor = Color.Transparent, Sides = BorderSide.None,
            Font = new DevExpress.Drawing.DXFont("Segoe UI", punto, kalin ? DevExpress.Drawing.DXFontStyle.Bold : DevExpress.Drawing.DXFontStyle.Regular),
            HorzAlignment = saga ? DevExpress.Utils.HorzAlignment.Far : DevExpress.Utils.HorzAlignment.Near
        };
        g.DrawBrick(kutu, new RectangleF(x, y, en, boy));
    }

    public static void Onizle(Control sahip, GridControl izgara, string baslik, string altBaslik, bool imza = false) =>
        Calistir(sahip, () =>
        {
            using var ps = new PrintingSystem();
            using var link = Hazirla(ps, izgara, baslik, altBaslik, imza);
            BelgeOlustur(link, izgara);
            ps.Document.Name = baslik;
            ps.PreviewFormEx.Text = "Önizleme · " + baslik;
            link.ShowPreviewDialog();
        });

    public static void Pdf(GridControl izgara, string baslik, string altBaslik, string dosya, bool imza = false)
    {
        using var ps = new PrintingSystem();
        using var link = Hazirla(ps, izgara, baslik, altBaslik, imza);
        BelgeOlustur(link, izgara);
        ps.ExportToPdf(dosya);
    }

    /// <summary>A4'e iki sütun koli etiketi: iplik bilgisi, lot ve Code128 barkod.</summary>
    public static Link EtiketBelgesi(PrintingSystem ps, IReadOnlyList<EtiketBilgisi> etiketler)
    {
        var link = new Link(ps);
        link.CreateDetailArea += (_, e) =>
        {
            const float en = 315, boy = 196, bosluk = 14;
            for (var i = 0; i < etiketler.Count; i++)
            {
                var x = i % 2 * (en + bosluk);
                var y = i / 2 * (boy + bosluk);
                var et = etiketler[i];
                e.Graph.DrawBrick(new VisualBrick { Sides = BorderSide.All, BorderColor = Color.Black, BackColor = Color.White }, new RectangleF(x, y, en, boy));
                Yaz(e.Graph, Firma.KisaAd.ToUpper(), 8, true, Lacivert, x + 10, y + 6, en - 20, 16);
                Yaz(e.Graph, et.Baslik, 9f, true, Color.Black, x + 10, y + 24, en - 20, 40);
                Yaz(e.Graph, et.Satir1, 8.5f, false, Color.Black, x + 10, y + 66, en - 20, 18);
                Yaz(e.Graph, et.Satir2, 11, true, Color.Black, x + 10, y + 85, en - 20, 26);
                e.Graph.DrawBrick(new BarCodeBrick
                {
                    // Palet kimliği GS1-128 ile basılır: okuyucu "(00)" alanından bunun SSCC olduğunu anlar
                    Generator = et.Gs1 ? new EAN128Generator { CharacterSet = Code128Charset.CharsetAuto } : new Code128Generator { CharacterSet = Code128Charset.CharsetB },
                    Text = et.Barkod, AutoModule = true, ShowText = true, Sides = BorderSide.None, BackColor = Color.White
                }, new RectangleF(x + 12, y + 116, en - 24, 74));
            }
        };
        return link;
    }

    public static void Etiketler(Control sahip, IReadOnlyList<EtiketBilgisi> etiketler) => Calistir(sahip, () =>
    {
        using var ps = new PrintingSystem();
        using var link = EtiketBelgesi(ps, etiketler);
        link.CreateDocument();
        ps.PreviewFormEx.Text = "Önizleme · Etiketler";
        link.ShowPreviewDialog();
    });

    private static void Calistir(Control sahip, Action is_)
    {
        try { is_(); }
        catch (Exception ex) { Arayuz.Hata(sahip, "Baskı hazırlanamadı: " + ex.GetBaseException().Message); }
    }
}
