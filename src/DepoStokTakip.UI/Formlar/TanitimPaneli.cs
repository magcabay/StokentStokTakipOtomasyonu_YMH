using DevExpress.Utils.Svg;
using System.Drawing.Drawing2D;
using DepoStokTakip.UI.Ortak;

namespace DepoStokTakip.UI.Formlar;

/// <summary>Giriş ekranının sol tarafı: marka ve öne çıkan özellikler.</summary>
public class TanitimPaneli : Panel
{
    private static readonly (string Ikon, string Metin)[] Maddeler =
    [
        (Gorunum.Ikonlar.Stok, "Lot bazlı iplik stoğu, kg ve bobin"),
        (Gorunum.Ikonlar.Sevkiyat, "Tır, gemi ve uçak sevkiyat takibi"),
        (Gorunum.Ikonlar.Depo3B, "Üç boyutlu depo görünümü"),
        (Gorunum.Ikonlar.Tahmin, "Tükenme tahmini ve sipariş önerisi"),
    ];

    public TanitimPaneli()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var f = new LinearGradientBrush(ClientRectangle, Color.FromArgb(17, 24, 39), Color.FromArgb(30, 64, 175), 55f))
            g.FillRectangle(f, ClientRectangle);
        using (var daire = new SolidBrush(Color.FromArgb(18, Color.White)))
        {
            g.FillEllipse(daire, Width - Gorunum.O(190), -Gorunum.O(90), Gorunum.O(300), Gorunum.O(300));
            g.FillEllipse(daire, -Gorunum.O(110), Height - Gorunum.O(150), Gorunum.O(260), Gorunum.O(260));
        }

        var sol = Gorunum.O(40);
        Ikon(g, Gorunum.Ikonlar.Logo, sol, Gorunum.O(48), Gorunum.O(52));
        using var marka = new Font("Segoe UI Semibold", 22f);
        using var alt = new Font("Segoe UI", 10.5f);
        Yaz(g, DepoStokTakip.Business.Ortak.Firma.KisaAd, marka, Color.White, sol - 4, Gorunum.O(116), Gorunum.O(52));
        Yaz(g, DepoStokTakip.Business.Ortak.Firma.Ad + " · iplik depo otomasyonu", alt, Color.FromArgb(190, 205, 235), sol, Gorunum.O(168), Gorunum.O(28));

        var y = Gorunum.O(238);
        foreach (var (ikon, metin) in Maddeler)
        {
            using (var zemin = new SolidBrush(Color.FromArgb(30, Color.White)))
                g.FillEllipse(zemin, sol, y, Gorunum.O(36), Gorunum.O(36));
            Ikon(g, ikon, sol + Gorunum.O(8), y + Gorunum.O(8), Gorunum.O(20));
            Yaz(g, metin, alt, Color.White, sol + Gorunum.O(50), y, Gorunum.O(36));
            y += Gorunum.O(54);
        }
    }

    private static void Ikon(Graphics g, string ad, int x, int y, int boyut)
    {
        if (Gorunum.Ikon(ad, Color.White) is not { } svg) return;
        using var resim = svg.Render(new Size(boyut, boyut), null);
        g.DrawImage(resim, x, y, boyut, boyut);
    }

    private void Yaz(Graphics g, string metin, Font font, Color renk, int x, int y, int yukseklik) =>
        TextRenderer.DrawText(g, metin, font, new Rectangle(x, y, Width - x - 8, yukseklik), renk,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
}
