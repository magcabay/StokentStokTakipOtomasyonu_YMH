using DepoStokTakip.UI.Sayfalar;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;

namespace DepoStokTakip.UI.Ortak;

/// <summary>Sayfaların ortak yapı taşları: her ekranda aynı liste, başlık ve düğme görünümü.</summary>
public static class Arayuz
{
    public static GridView Izgara(GridControl izgara, string bosMetin = "Kayıt yok")
    {
        var v = new GridView(izgara);
        izgara.MainView = v;
        izgara.ViewCollection.Add(v);
        izgara.Dock = DockStyle.Fill;
        v.OptionsBehavior.Editable = false;
        v.OptionsFilter.AllowAutoFilterConditionChange = DefaultBoolean.False;   // süzme satırında yalnız yazı alanı kalsın
        v.OptionsView.ShowGroupPanel = false;
        v.OptionsView.ShowIndicator = false;
        v.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        v.OptionsSelection.EnableAppearanceFocusedCell = false;
        v.FocusRectStyle = DrawFocusRectStyle.None;
        foreach (var secili in new[] { v.Appearance.FocusedRow, v.Appearance.SelectedRow, v.Appearance.HideSelectionRow })
        {
            secili.BackColor = Gorunum.SeciliSatir;
            secili.ForeColor = Gorunum.Metin;
            secili.Options.UseBackColor = secili.Options.UseForeColor = true;
        }
        v.OptionsSelection.EnableAppearanceHotTrackedRow = DefaultBoolean.True;
        v.Appearance.HotTrackedRow.BackColor = Gorunum.UzerindekiSatir;
        v.Appearance.HotTrackedRow.Options.UseBackColor = true;
        v.CustomDrawColumnHeader += BaslikCiz;
        v.RowHeight = Gorunum.O(38);
        v.BorderStyle = BorderStyles.NoBorder;
        v.Appearance.Row.Font = new Font("Segoe UI", 9.75f);
        v.Appearance.HeaderPanel.Font = new Font("Segoe UI Semibold", 9f);
        v.Appearance.HeaderPanel.Options.UseFont = true;
        v.Appearance.Row.Options.UseFont = true;
        v.ColumnPanelRowHeight = Gorunum.O(34);
        v.CustomDrawEmptyForeground += (_, e) =>
        {
            if (v.RowCount > 0) return;
            using var bicim = new StringFormat { Alignment = StringAlignment.Center };
            var alan = new Rectangle(e.Bounds.X, e.Bounds.Y + 40, e.Bounds.Width, 40);
            e.Cache.DrawString(bosMetin, Gorunum.AltBaslikFont, e.Cache.GetSolidBrush(Gorunum.Pasif), alan, bicim);
        };
        return v;
    }

    /// <summary>Düz sütun başlığı: kutu ve dikey çizgi yok, yalnız yazı ve altta ince çizgi.</summary>
    private static void BaslikCiz(object? kaynak, ColumnHeaderCustomDrawEventArgs e)
    {
        if (e.Column is null) { e.Cache.FillRectangle(e.Cache.GetSolidBrush(Gorunum.KartZemin), e.Bounds); e.Handled = true; return; }   // kaydırma çubuğunun üstü
        if (e.Column.FieldName.StartsWith("DX$")) return;   // işaret kutusu sütununu tema çizer
        e.Cache.FillRectangle(e.Cache.GetSolidBrush(Gorunum.KartZemin), e.Bounds);
        e.Cache.FillRectangle(e.Cache.GetSolidBrush(Gorunum.Cizgi), new Rectangle(e.Bounds.X, e.Bounds.Bottom - 1, e.Bounds.Width, 1));
        var yazi = Rectangle.Inflate(e.Bounds, -Gorunum.O(6), 0);
        var ok = e.Column.SortOrder switch { DevExpress.Data.ColumnSortOrder.Ascending => "  ↑", DevExpress.Data.ColumnSortOrder.Descending => "  ↓", _ => "" };
        var sayi = e.Column.ColumnType == typeof(decimal) || e.Column.ColumnType == typeof(int);
        TextRenderer.DrawText(e.Cache.Graphics, e.Column.GetCaption() + ok, BaslikYazisi, yazi, Gorunum.Ikincil,
            (sayi ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        e.Handled = true;
    }
    private static readonly Font BaslikYazisi = new("Segoe UI Semibold", 9f);

    /// <summary>Sadece verilen sütunları, verilen sırayla gösterir. Genişlik 0 ise sütun esner.</summary>
    public static void Sutunlar(GridView v, params (string Alan, string Baslik, int Genislik)[] sutunlar)
    {
        v.PopulateColumns();
        foreach (GridColumn c in v.Columns) c.Visible = false;
        foreach (var (alan, baslik, genislik) in sutunlar)
        {
            var c = v.Columns[alan];
            if (c is null) continue;
            c.Caption = baslik;
            c.VisibleIndex = v.VisibleColumns.Count;   // işaret kutusu sütunu varsa onun sağına eklenir
            if (genislik > 0) { c.Width = Gorunum.O(genislik); c.OptionsColumn.FixedWidth = true; }
            else c.MinWidth = Gorunum.O(110);
            if (c.ColumnType == typeof(decimal))
            {
                c.DisplayFormat.FormatType = FormatType.Numeric;
                c.DisplayFormat.FormatString = "#,##0.##";
            }
        }
    }

    /// <summary>Durum sütununu renkli hap (rozet) olarak çizer; renkler her ekranda aynı anlama gelir.</summary>
    public static void Rozet(GridView v, string alan, Func<object, Seviye?> seviye)
    {
        v.CustomDrawCell += (_, e) =>
        {
            if (e.Column.FieldName != alan || v.GetRow(e.RowHandle) is not { } satir || seviye(satir) is not { } s) return;
            var renk = s switch
            {
                Seviye.Kritik => Gorunum.Kritik, Seviye.Dikkat => Gorunum.Dikkat, Seviye.Yolda => Gorunum.Yolda,
                Seviye.Normal => Gorunum.Normal, _ => Gorunum.Pasif
            };
            e.DefaultDraw();
            using (var zemin = new SolidBrush(e.Appearance.GetBackColor() is { A: > 0 } z ? z : Gorunum.KartZemin))
                e.Cache.Graphics.FillRectangle(zemin, e.Bounds);
            var g = e.Cache.Graphics;
            using var font = new Font("Segoe UI Semibold", 8.75f);
            var boyut = TextRenderer.MeasureText(g, e.DisplayText, font);
            var hap = new Rectangle(e.Bounds.X + Gorunum.O(4), e.Bounds.Y + (e.Bounds.Height - boyut.Height - Gorunum.O(6)) / 2,
                Math.Min(boyut.Width + Gorunum.O(18), e.Bounds.Width - Gorunum.O(8)), boyut.Height + Gorunum.O(6));
            var eski = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var yol = Gorunum.Yuvarlak(hap, hap.Height / 2))
            using (var dolgu = new SolidBrush(Color.FromArgb(34, renk))) g.FillPath(dolgu, yol);
            g.SmoothingMode = eski;
            TextRenderer.DrawText(g, e.DisplayText, font, hap, renk,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            e.Handled = true;
        };
    }

    public static PanelControl Panel(DockStyle yer, int boyut = 0)
    {
        var p = new PanelControl { Dock = yer, BorderStyle = BorderStyles.NoBorder };
        p.Appearance.BackColor = Color.Transparent;
        p.Appearance.Options.UseBackColor = true;
        if (yer is DockStyle.Top or DockStyle.Bottom) p.Height = Gorunum.O(boyut);
        else if (yer is DockStyle.Left or DockStyle.Right) p.Width = Gorunum.O(boyut);
        return p;
    }

    public static KartPanel Bolum(string baslik, Control icerik) => new(baslik, icerik);

    public static SimpleButton Dugme(string metin, int genislik, EventHandler tiklaninca)
    {
        var d = new SimpleButton { Text = metin, Width = Gorunum.O(genislik), Height = Gorunum.O(34), Margin = new Padding(0, 0, 8, 0) };
        d.Click += tiklaninca;
        d.Cursor = Cursors.Hand;
        return d;
    }

    /// <summary>Ekrandaki asıl işi yapan mavi düğme.</summary>
    public static SimpleButton Birincil(SimpleButton d)
    {
        d.Appearance.BackColor = Color.FromArgb(37, 99, 235);
        d.Appearance.ForeColor = Color.White;
        d.Appearance.Font = new Font("Segoe UI Semibold", 10f);
        d.Appearance.Options.UseBackColor = d.Appearance.Options.UseForeColor = d.Appearance.Options.UseFont = true;
        return d;
    }

    /// <summary>Soldan sağa dizilen araç çubuğu.</summary>
    public static FlowLayoutPanel Cubuk(int yukseklik, params Control[] ogeler)
    {
        var c = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Gorunum.O(yukseklik), WrapContents = false, Padding = new Padding(0, 8, 0, 8), BackColor = Color.Transparent };
        c.Controls.AddRange(ogeler);
        return c;
    }

    public static void Hata(Control sahip, string mesaj) =>
        XtraMessageBox.Show(sahip.FindForm(), mesaj, "İşlem yapılamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);

    public static bool Onay(Control sahip, string soru) =>
        XtraMessageBox.Show(sahip.FindForm(), soru, "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
}
