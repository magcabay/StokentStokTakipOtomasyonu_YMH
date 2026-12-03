using System.Drawing.Drawing2D;
using DevExpress.Utils.Svg;

namespace DepoStokTakip.UI.Ortak;

/// <summary>Koyu lacivert sol menü. Tamamen kendi çizimimiz; dar moda (sadece ikon) alınabilir.</summary>
public class KoyuMenu : Panel
{
    private static readonly Color Zemin = Color.FromArgb(17, 24, 39);
    private readonly FlowLayoutPanel _liste = new() { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
    private readonly Panel _kirpma = new() { Dock = DockStyle.Fill };
    private readonly Dictionary<string, MenuOgesi> _ogeler = new();
    private readonly MenuOgesi _daralt;
    private readonly Marka _marka = new() { Dock = DockStyle.Top, Height = Gorunum.O(50) };
    private bool _dar;

    public event EventHandler<string>? Secildi;

    public KoyuMenu()
    {
        Dock = DockStyle.Left;
        Width = Gorunum.O(232);
        BackColor = Zemin;
        _daralt = new MenuOgesi("Menüyü daralt", "cikis") { Dock = DockStyle.Bottom, Height = Gorunum.O(36) };
        _daralt.Click += (_, _) => Daralt();
        // Liste kırpma panelinden biraz geniş tutulur: çirkin kaydırma çubuğu görünmez, tekerlek yine kaydırır
        _kirpma.Controls.Add(_liste);
        _kirpma.Resize += (_, _) => _liste.SetBounds(0, 0, _kirpma.Width + SystemInformation.VerticalScrollBarWidth, _kirpma.Height);
        Controls.Add(_kirpma);
        Controls.Add(_daralt);
        Controls.Add(_marka);
    }

    public void Grup(string baslik) => _liste.Controls.Add(new GrupBasligi(baslik) { Width = Width, Height = Gorunum.O(20), Margin = Padding.Empty });

    public void Ekle(string anahtar, string baslik, string ikon)
    {
        var oge = new MenuOgesi(baslik, ikon) { Width = Width, Height = Gorunum.O(27), Margin = Padding.Empty };
        oge.Click += (_, _) => Secildi?.Invoke(this, anahtar);
        _ogeler[anahtar] = oge;
        _liste.Controls.Add(oge);
    }

    public void Sec(string anahtar)
    {
        foreach (var (a, oge) in _ogeler) { oge.Secili = a == anahtar; oge.Invalidate(); }
    }

    private void Daralt()
    {
        _dar = !_dar;
        Width = Gorunum.O(_dar ? 64 : 232);
        foreach (Control c in _liste.Controls) { c.Width = Width; c.Invalidate(); }
        _daralt.Invalidate();
        _marka.Invalidate();
    }

    private abstract class Cizilen : Control
    {
        protected Cizilen() => SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                                        ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        protected static void Ikon(Graphics g, string ad, Color renk, int x, int y, int boyut)
        {
            if (Gorunum.Ikon(ad, renk) is not { } svg) return;
            using var resim = svg.Render(new Size(boyut, boyut), null);
            g.DrawImage(resim, x, y, boyut, boyut);
        }

        protected static void Yaz(Graphics g, string metin, Font font, Color renk, Rectangle alan) =>
            TextRenderer.DrawText(g, metin, font, alan, renk,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private sealed class Marka : Cizilen
    {
        private static readonly Font Ad = new("Segoe UI Semibold", 13f);

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Zemin);
            var boyut = Gorunum.O(28);
            Ikon(e.Graphics, Gorunum.Ikonlar.Logo, Color.FromArgb(96, 165, 250), Gorunum.O(18), (Height - boyut) / 2, boyut);
            if (Width > Gorunum.O(100)) Yaz(e.Graphics, DepoStokTakip.Business.Ortak.Firma.KisaAd, Ad, Color.White, new Rectangle(Gorunum.O(56), 0, Width - Gorunum.O(58), Height));
        }
    }

    private sealed class GrupBasligi(string metin) : Cizilen
    {
        private static readonly Font Yazi = new("Segoe UI Semibold", 8f);

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Zemin);
            if (Width > Gorunum.O(100))
                Yaz(e.Graphics, metin, Yazi, Color.FromArgb(120, 130, 148), new Rectangle(Gorunum.O(22), Gorunum.O(4), Width - Gorunum.O(24), Height - Gorunum.O(4)));
        }
    }

    private sealed class MenuOgesi : Cizilen
    {
        private static readonly Font Normal = new("Segoe UI", 10f);
        private static readonly Font Kalin = new("Segoe UI Semibold", 10f);
        private readonly string _metin, _ikon;
        private bool _uzerinde;
        public bool Secili { get; set; }

        public MenuOgesi(string metin, string ikon)
        {
            _metin = metin;
            _ikon = ikon;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _uzerinde = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _uzerinde = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Zemin);
            var kutu = new Rectangle(Gorunum.O(8), Gorunum.O(2), Width - Gorunum.O(16), Height - Gorunum.O(4));
            if (Secili || _uzerinde)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var yol = Gorunum.Yuvarlak(kutu, Gorunum.O(8));
                using var dolgu = new SolidBrush(Secili ? Color.FromArgb(37, 99, 235) : Color.FromArgb(31, 41, 55));
                g.FillPath(dolgu, yol);
            }
            var renk = Secili ? Color.White : Color.FromArgb(209, 213, 219);
            var boyut = Gorunum.O(20);
            Ikon(g, _ikon, renk, Gorunum.O(22), (Height - boyut) / 2, boyut);
            if (Width > Gorunum.O(100))
                Yaz(g, _metin, Secili ? Kalin : Normal, renk, new Rectangle(Gorunum.O(54), 0, Width - Gorunum.O(62), Height));
        }
    }
}
