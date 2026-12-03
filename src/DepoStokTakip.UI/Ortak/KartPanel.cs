using System.Drawing.Drawing2D;

namespace DepoStokTakip.UI.Ortak;

/// <summary>Başlıklı, yuvarlak köşeli beyaz kart. Tablolar ve listeler bunun içinde durur.</summary>
public class KartPanel : Panel
{
    private readonly string _baslik;

    public KartPanel(string baslik, Control icerik)
    {
        _baslik = baslik;
        Dock = DockStyle.Fill;
        DoubleBuffered = true;
        ResizeRedraw = true;
        var ust = baslik.Length == 0 ? Gorunum.O(10) : Gorunum.O(48);
        Padding = new Padding(Gorunum.O(8), ust, Gorunum.O(8), Gorunum.O(10));
        icerik.Dock = DockStyle.Fill;
        Controls.Add(icerik);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Gorunum.SayfaZemin);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var yol = Gorunum.Yuvarlak(new Rectangle(0, 0, Width - 1, Height - 1), Gorunum.O(10));
        using (var zemin = new SolidBrush(Gorunum.KartZemin)) g.FillPath(zemin, yol);
        using (var kalem = new Pen(Gorunum.Cizgi)) g.DrawPath(kalem, yol);
        if (_baslik.Length > 0)
            TextRenderer.DrawText(g, _baslik, Gorunum.BolumBaslikFont,
                new Rectangle(Gorunum.O(16), 0, Width - Gorunum.O(32), Gorunum.O(48)), Gorunum.Metin,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}
