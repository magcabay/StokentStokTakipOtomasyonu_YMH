using System.Drawing.Drawing2D;
using DepoStokTakip.UI.Ortak;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Kendi çizimini yapan yuvarlak köşeli yüzey (grafiklerin ortak tabanı).</summary>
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
