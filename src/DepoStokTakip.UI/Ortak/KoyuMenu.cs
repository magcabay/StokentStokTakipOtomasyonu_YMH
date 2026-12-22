using System.Drawing.Drawing2D;
using DevExpress.Utils.Svg;

namespace DepoStokTakip.UI.Ortak;

/// <summary>
/// Koyu lacivert sol menü. Tamamen kendi çizimimiz; dar moda (sadece ikon) alınabilir.
/// Seçili başlığın altındaki ekranlar açılır liste olarak görünür.
/// </summary>
public class KoyuMenu : Panel
{
    private static readonly Color Zemin = Color.FromArgb(17, 24, 39);
    private const int Genis = 256;
    private readonly FlowLayoutPanel _liste = new() { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
    private readonly Panel _kirpma = new() { Dock = DockStyle.Fill };
    private readonly Dictionary<string, MenuOgesi> _ogeler = new();
    /// <summary>Başlık → altındaki ekranlar; yalnız seçili başlığınkiler açık görünür.</summary>
    private readonly Dictionary<string, List<(string Anahtar, MenuOgesi Oge)>> _altlar = new();
    private readonly MenuOgesi _daralt;
    private readonly Marka _marka = new() { Dock = DockStyle.Top, Height = Gorunum.O(50) };
    private readonly OzetKarti _ozet = new() { Height = Gorunum.O(160), Dock = DockStyle.Bottom, Visible = false, Cursor = Cursors.Hand };
    private string? _seciliGrup, _seciliAlt;
    private bool _dar;

    public event EventHandler<string>? Secildi;
    /// <summary>Menü darken alt ekranlar menüde görünmez; sayfalar o zaman kendi sekme şeridini gösterir.</summary>
    public event EventHandler? DarDegisti;
    public bool Dar => _dar;

    public KoyuMenu()
    {
        Dock = DockStyle.Left;
        Width = Gorunum.O(Genis);
        BackColor = Zemin;
        _daralt = new MenuOgesi("Menüyü daralt", "daralt") { Dock = DockStyle.Bottom, Height = Gorunum.O(36) };
        _daralt.Click += (_, _) => Daralt();
        // Liste kırpma panelinden biraz geniş tutulur: çirkin kaydırma çubuğu görünmez, tekerlek yine kaydırır
        _kirpma.Controls.Add(_liste);
        _kirpma.Resize += (_, _) => _liste.SetBounds(0, 0, _kirpma.Width + SystemInformation.VerticalScrollBarWidth, _kirpma.Height);
        _ozet.Click += (_, _) => Secildi?.Invoke(this, "pano");
        Controls.Add(_kirpma);
        Controls.Add(_ozet);
        Controls.Add(_daralt);
        Controls.Add(_marka);
    }

    /// <summary>Küçük bölüm başlığı (ör. "ARAÇLAR").</summary>
    public void Grup(string baslik) =>
        _liste.Controls.Add(new GrupBasligi(baslik) { Width = Width, Height = Gorunum.O(30), Margin = Padding.Empty });

    /// <summary>Menünün altındaki "Bugün" kartı: aktif depo ve birkaç günlük gösterge.</summary>
    public void OzetYaz(string depo, IReadOnlyList<(string Ad, string Deger, Color Renk)> satirlar)
    {
        _ozet.Depo = depo;
        _ozet.Satirlar = satirlar;
        _ozet.Invalidate();
        OzetiYerlestir();
    }

    /// <summary>Kart yalnız menüden sonra tam sığıyorsa görünür; yarım kalıp menüyü sıkıştırmaz.</summary>
    private void OzetiYerlestir()
    {
        var menu = _liste.Controls.Cast<Control>().Where(c => c is MenuOgesi { Acik: true } or GrupBasligi).Sum(c => c.Height + c.Margin.Vertical);
        _ozet.Visible = !_dar && _ozet.Satirlar.Count > 0 && Height - _marka.Height - _daralt.Height - menu >= _ozet.Height;
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); if (_ozet is not null) OzetiYerlestir(); }

    public void Ekle(string anahtar, string baslik, string ikon, IEnumerable<(string Anahtar, string Baslik)>? altlar = null)
    {
        var oge = new MenuOgesi(baslik, ikon) { Width = Width, Height = Gorunum.O(40), Margin = new Padding(0, 0, 0, Gorunum.O(2)) };
        oge.Click += (_, _) => Secildi?.Invoke(this, anahtar);
        _ogeler[anahtar] = oge;
        _liste.Controls.Add(oge);
        var liste = (altlar ?? []).ToList();
        if (liste.Count < 2) return;   // tek ekranlı başlık açılmaz
        _altlar[anahtar] = liste.Select(a =>
        {
            var alt = new MenuOgesi(a.Baslik, null) { Width = Width, Height = Gorunum.O(32), Margin = Padding.Empty, Visible = false, Acik = false };
            alt.Click += (_, _) => Secildi?.Invoke(this, a.Anahtar);
            _liste.Controls.Add(alt);
            return (a.Anahtar, alt);
        }).ToList();
    }

    /// <summary>Başlığı seçer, altındaki ekranları açar ve görünen ekranı işaretler.</summary>
    public void Sec(string grup, string? alt = null)
    {
        _seciliGrup = grup;
        _seciliAlt = alt;
        _liste.SuspendLayout();
        foreach (var (a, oge) in _ogeler) { oge.Secili = a == grup; oge.Invalidate(); }
        foreach (var (g, liste) in _altlar)
            foreach (var (a, oge) in liste)
            {
                oge.Visible = oge.Acik = g == grup && !_dar;
                oge.Secili = a == alt;
                oge.Invalidate();
            }
        _liste.ResumeLayout();
        OzetiYerlestir();
    }

    private void Daralt()
    {
        _dar = !_dar;
        DarDegisti?.Invoke(this, EventArgs.Empty);
        Width = Gorunum.O(_dar ? 64 : Genis);
        foreach (Control c in _liste.Controls) { c.Width = Width; c.Invalidate(); }
        if (_seciliGrup is not null) Sec(_seciliGrup, _seciliAlt);
        _daralt.IkonAdi = _dar ? "genislet" : "daralt";
        OzetiYerlestir();
        foreach (Control c in _liste.Controls) c.Invalidate();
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
        private static readonly Font Yazi = new("Segoe UI Semibold", 8.25f);

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Zemin);
            if (Width <= Gorunum.O(100))
            {
                using var c = new Pen(Color.FromArgb(55, 65, 81));
                e.Graphics.DrawLine(c, Gorunum.O(16), Height / 2, Width - Gorunum.O(16), Height / 2);
                return;
            }
            Yaz(e.Graphics, metin, Yazi, Color.FromArgb(107, 114, 128), new Rectangle(Gorunum.O(22), Gorunum.O(8), Width - Gorunum.O(24), Height - Gorunum.O(8)));
        }
    }

    /// <summary>Menü altındaki özet kartı; tıklanınca panoya gider.</summary>
    private sealed class OzetKarti : Cizilen
    {
        private static readonly Font Baslik = new("Segoe UI Semibold", 9f), Kucuk = new("Segoe UI", 9f), Sayi = new("Segoe UI Semibold", 10f);
        public string Depo { get; set; } = "";
        public IReadOnlyList<(string Ad, string Deger, Color Renk)> Satirlar { get; set; } = [];

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Zemin);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var kutu = new Rectangle(Gorunum.O(12), Gorunum.O(6), Width - Gorunum.O(24), Height - Gorunum.O(12));
            using (var yol = Gorunum.Yuvarlak(kutu, Gorunum.O(10)))
            using (var dolgu = new SolidBrush(Color.FromArgb(31, 41, 55)))
                g.FillPath(dolgu, yol);
            int x = kutu.X + Gorunum.O(14), w = kutu.Width - Gorunum.O(28), y = kutu.Y + Gorunum.O(10);
            Yaz(g, "BUGÜN", Baslik, Color.FromArgb(96, 165, 250), new Rectangle(x, y, w, Gorunum.O(18)));
            Yaz(g, Depo, Kucuk, Color.FromArgb(156, 163, 175), new Rectangle(x, y + Gorunum.O(18), w, Gorunum.O(18)));
            y += Gorunum.O(44);
            foreach (var (ad, deger, renk) in Satirlar)
            {
                using (var nokta = new SolidBrush(renk)) g.FillEllipse(nokta, x, y + Gorunum.O(7), Gorunum.O(7), Gorunum.O(7));
                Yaz(g, ad, Kucuk, Color.FromArgb(209, 213, 219), new Rectangle(x + Gorunum.O(14), y, w - Gorunum.O(60), Gorunum.O(22)));
                TextRenderer.DrawText(g, deger, Sayi, new Rectangle(x, y, w, Gorunum.O(22)), Color.White,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                y += Gorunum.O(24);
            }
        }
    }

    private sealed class MenuOgesi : Cizilen
    {
        private static readonly Font Normal = new("Segoe UI", 10.5f);
        private static readonly Font Kalin = new("Segoe UI Semibold", 10.5f);
        private static readonly Font AltNormal = new("Segoe UI", 10f);
        private static readonly Font AltKalin = new("Segoe UI Semibold", 10f);
        private readonly string _metin;
        /// <summary>Kapalı başlığın alt ekranı değil (pencere henüz görünmezken de doğru değer verir).</summary>
        public bool Acik { get; set; } = true;
        public string IkonAdi { set => _ikon = value; }
        private string? _ikon;   // ikonsuz öğe = başlığın altındaki ekran
        private bool _uzerinde;
        public bool Secili { get; set; }

        public MenuOgesi(string metin, string? ikon)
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
            if (_ikon is null) { AltCiz(g); return; }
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

        /// <summary>Alt ekran: girintili, solda ince çizgi; seçiliyse mavi kalın çizgi ve beyaz yazı.</summary>
        private void AltCiz(Graphics g)
        {
            var x = Gorunum.O(32);
            using (var cizgi = new SolidBrush(Secili ? Color.FromArgb(96, 165, 250) : Color.FromArgb(55, 65, 81)))
                g.FillRectangle(cizgi, x, Secili ? Gorunum.O(6) : 0, Gorunum.O(Secili ? 3 : 1), Secili ? Height - Gorunum.O(12) : Height);
            if (_uzerinde && !Secili)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var yol = Gorunum.Yuvarlak(new Rectangle(x + Gorunum.O(8), Gorunum.O(2), Width - x - Gorunum.O(16), Height - Gorunum.O(4)), Gorunum.O(6));
                using var dolgu = new SolidBrush(Color.FromArgb(31, 41, 55));
                g.FillPath(dolgu, yol);
            }
            var renk = Secili ? Color.White : Color.FromArgb(156, 163, 175);
            Yaz(g, _metin, Secili ? AltKalin : AltNormal, renk, new Rectangle(x + Gorunum.O(18), 0, Width - x - Gorunum.O(26), Height));
        }
    }
}
