using System.Drawing.Drawing2D;
using DepoStokTakip.UI.Ortak;
using DevExpress.Utils.Svg;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Kendi çizimini yapan yuvarlak köşeli yüzey (kart ve grafiklerin ortak tabanı).</summary>
public abstract class YuzeyKontrolu : Control
{
    protected YuzeyKontrolu()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Dock = DockStyle.Fill;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var alan = new Rectangle(0, 0, Width - 1, Height - 1);
        using var yol = Gorunum.Yuvarlak(alan, Gorunum.O(10));
        using (var zemin = new SolidBrush(Gorunum.KartZemin)) g.FillPath(zemin, yol);
        using (var kalem = new Pen(Gorunum.Cizgi)) g.DrawPath(kalem, yol);
        Ciz(g, alan);
    }

    protected abstract void Ciz(Graphics g, Rectangle alan);

    protected static void Yaz(Graphics g, string metin, Font font, Color renk, Rectangle alan,
        TextFormatFlags bicim = TextFormatFlags.Left) =>
        TextRenderer.DrawText(g, metin, font, alan, renk,
            bicim | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
}

/// <summary>Panodaki özet kartı: renkli ikon, etiket, büyük değer ve açıklama. Tıklanınca ilgili listeye gider.</summary>
public class KartKontrolu : YuzeyKontrolu
{
    private readonly string _etiket;
    private readonly string _ikon;
    private readonly Func<Color> _vurgu;
    private string _deger = "–", _alt = "";
    private Color? _degerRengi;
    private bool _uzerinde;

    public KartKontrolu(string etiket, string ikon, Func<Color> vurgu)
    {
        _etiket = etiket;
        _ikon = ikon;
        _vurgu = vurgu;
        Cursor = Cursors.Hand;
        Margin = new Padding(0, 0, Gorunum.O(14), 0);
    }

    public void Ayarla(string deger, string altMetin, Color? degerRengi = null)
    {
        _deger = deger;
        _alt = altMetin;
        _degerRengi = degerRengi;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { _uzerinde = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _uzerinde = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void Ciz(Graphics g, Rectangle alan)
    {
        var vurgu = _vurgu();
        var bosluk = Gorunum.O(16);
        var daire = Gorunum.O(46);
        var ikonAlani = new Rectangle(alan.Right - bosluk - daire, bosluk, daire, daire);
        using (var f = new SolidBrush(Color.FromArgb(34, vurgu))) g.FillEllipse(f, ikonAlani);
        if (Gorunum.Ikon(_ikon, vurgu) is SvgImage svg)
        {
            var boyut = Gorunum.O(24);
            using var resim = svg.Render(new Size(boyut, boyut), null);
            g.DrawImage(resim, ikonAlani.X + (daire - boyut) / 2, ikonAlani.Y + (daire - boyut) / 2, boyut, boyut);
        }

        var genislik = alan.Width - 2 * bosluk;
        var y = Gorunum.O(12);
        Yaz(g, _etiket, Gorunum.KartEtiketFont, Gorunum.Ikincil, new Rectangle(bosluk, y, genislik - daire, Gorunum.KartEtiketFont.Height + 2));
        y += Gorunum.KartEtiketFont.Height + Gorunum.O(4);
        Yaz(g, _deger, Gorunum.KartDegerFont, _degerRengi ?? Gorunum.Metin, new Rectangle(bosluk - 4, y, genislik - daire, Gorunum.KartDegerFont.Height + 2));
        y += Gorunum.KartDegerFont.Height + Gorunum.O(4);
        Yaz(g, _alt, Gorunum.KartEtiketFont, Gorunum.Ikincil, new Rectangle(bosluk, y, genislik, Gorunum.KartEtiketFont.Height + 2));

        using var serit = new SolidBrush(vurgu);
        var kalinlik = Gorunum.O(_uzerinde ? 5 : 3);
        g.FillRectangle(serit, bosluk, alan.Bottom - kalinlik, genislik, kalinlik);
    }
}
