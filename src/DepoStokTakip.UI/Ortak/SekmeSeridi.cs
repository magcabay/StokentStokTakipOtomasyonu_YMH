using System.Drawing.Drawing2D;
using DevExpress.Utils;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraTab;

namespace DepoStokTakip.UI.Ortak;

/// <summary>
/// Düz sekme şeridi: seçili sekmenin altı mavi çizgili. Sekme denetiminin kendi çerçeveli başlığı gizlenir,
/// sayfa geçişlerini yine o yapar; şerit yalnızca onun görünümüdür.
/// </summary>
public class SekmeSeridi : Control
{
    private static readonly Font Normal = new("Segoe UI", 10f), Kalin = new("Segoe UI Semibold", 10f);
    private readonly XtraTabControl _sekmeler;
    private readonly List<Rectangle> _alanlar = [];
    private int _uzerinde = -1;

    private SekmeSeridi(XtraTabControl sekmeler)
    {
        _sekmeler = sekmeler;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Top;
        Height = Gorunum.O(40);
        sekmeler.SelectedPageChanged += (_, _) => Invalidate();
    }

    /// <summary>Sekme denetimini şeritle birlikte tek panelde verir; sayfalar eklendikten sonra çağrılır.</summary>
    public static Panel Kapla(XtraTabControl sekmeler)
    {
        sekmeler.ShowTabHeader = DefaultBoolean.False;
        sekmeler.BorderStyle = sekmeler.BorderStylePage = BorderStyles.NoBorder;
        sekmeler.Dock = DockStyle.None;
        foreach (XtraTabPage p in sekmeler.TabPages)
        {
            p.Appearance.PageClient.BackColor = Gorunum.SayfaZemin;
            p.Appearance.PageClient.Options.UseBackColor = true;
        }
        // Temanın sayfa çevresine çizdiği ince çerçeve, denetim kabından biraz büyük tutularak görünmez olur
        var govde = new Panel { Dock = DockStyle.Fill, BackColor = Gorunum.SayfaZemin };
        govde.Controls.Add(sekmeler);
        var tasma = Gorunum.O(2);
        void Yerlestir() => sekmeler.SetBounds(-tasma, -tasma, govde.Width + 2 * tasma, govde.Height + 2 * tasma);
        govde.Resize += (_, _) => Yerlestir();
        Yerlestir();

        var kap = new Panel { Dock = DockStyle.Fill, BackColor = Gorunum.SayfaZemin };
        kap.Controls.Add(govde);
        if (sekmeler.TabPages.Count > 1) kap.Controls.Add(new SekmeSeridi(sekmeler));
        return kap;
    }

    private void AlanlariHesapla(Graphics g)
    {
        _alanlar.Clear();
        var x = 0;
        foreach (XtraTabPage p in _sekmeler.TabPages)
        {
            var en = TextRenderer.MeasureText(g, p.Text, Kalin).Width + Gorunum.O(20);
            _alanlar.Add(new Rectangle(x, 0, en, Height - 1));
            x += en + Gorunum.O(4);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Gorunum.SayfaZemin);
        AlanlariHesapla(g);
        using (var cizgi = new Pen(Gorunum.Cizgi)) g.DrawLine(cizgi, 0, Height - 1, Width, Height - 1);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (var i = 0; i < _alanlar.Count; i++)
        {
            var secili = i == _sekmeler.SelectedTabPageIndex;
            var a = _alanlar[i];
            if (i == _uzerinde && !secili)
            {
                using var yol = Gorunum.Yuvarlak(new Rectangle(a.X, Gorunum.O(4), a.Width, a.Height - Gorunum.O(10)), Gorunum.O(6));
                using var dolgu = new SolidBrush(Color.FromArgb(Gorunum.KoyuMu ? 40 : 90, Gorunum.Cizgi));
                g.FillPath(dolgu, yol);
            }
            TextRenderer.DrawText(g, _sekmeler.TabPages[i].Text, secili ? Kalin : Normal, a, secili ? Gorunum.SekmeVurgu : Gorunum.Ikincil,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if (!secili) continue;
            using var vurgu = new SolidBrush(Gorunum.SekmeVurgu);
            g.FillRectangle(vurgu, a.X, Height - Gorunum.O(3), a.Width, Gorunum.O(3));
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var i = _alanlar.FindIndex(a => a.Contains(e.Location));
        if (i != _uzerinde) { _uzerinde = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _uzerinde = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (_alanlar.FindIndex(a => a.Contains(e.Location)) is >= 0 and var i) _sekmeler.SelectedTabPageIndex = i;
        base.OnMouseDown(e);
    }
}
