using System.Drawing.Drawing2D;
using DepoStokTakip.Entities.Lokasyon;
using Microsoft.Web.WebView2.WinForms;

namespace DepoStokTakip.UI.Ortak;

/// <summary>Bir kameranın ekrandaki görüntüsü. Her kaynak türü kendi alt sınıfında çizilir (çok biçimlilik).</summary>
public abstract class KameraGorunumu : Panel
{
    public Kamera Kamera { get; }
    /// <summary>Benzetim yazısı: rampada plaka, forkliftte görev.</summary>
    public string AltYazi { get; set; } = "";

    protected KameraGorunumu(Kamera kamera) { Kamera = kamera; BackColor = Color.FromArgb(18, 20, 26); }

    public static KameraGorunumu Olustur(Kamera k) => k.Kaynak switch
    {
        GoruntuKaynagi.AgKamerasi => new AgKamerasiGorunumu(k),
        GoruntuKaynagi.BilgisayarKamerasi => new BilgisayarKamerasiGorunumu(k),
        _ => new BenzetimGorunumu(k)
    };

    protected static void Yaz(Graphics g, string metin, int x, int y, Color renk, Font? font = null) =>
        TextRenderer.DrawText(g, metin, font ?? Gorunum.KartEtiketFont, new Point(x, y), renk);
}

/// <summary>Donanım yokken çizilen canlandırma; üzerinde açıkça "BENZETİM" yazar.</summary>
public class BenzetimGorunumu : KameraGorunumu
{
    private readonly System.Windows.Forms.Timer _zaman = new() { Interval = 80 };
    private int _kare;

    public BenzetimGorunumu(Kamera k) : base(k)
    {
        DoubleBuffered = true;
        _zaman.Tick += (_, _) => { _kare++; if (Visible) Invalidate(); };
        _zaman.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int w = Width, h = Height;
        if (Kamera is RampaKamerasi) RampaCiz(g, w, h); else KoridorCiz(g, w, h);
        Yaz(g, $"● {Kamera.Ad}", 8, 6, Color.White);
        Yaz(g, $"BENZETİM · {DateTime.Now:HH:mm:ss}", 8, h - Gorunum.O(22), Color.FromArgb(250, 204, 21));
    }

    private void RampaCiz(Graphics g, int w, int h)
    {
        using var duvar = new SolidBrush(Color.FromArgb(70, 76, 88));
        using var kapi = new SolidBrush(Color.FromArgb(34, 38, 48));
        using var zemin = new SolidBrush(Color.FromArgb(48, 52, 60));
        g.FillRectangle(duvar, 0, h / 6, w, h / 2);
        g.FillRectangle(kapi, w / 4, h / 4, w / 2, h * 5 / 12);
        g.FillRectangle(zemin, 0, h * 2 / 3, w, h / 3);
        if (AltYazi.Length == 0) { Yaz(g, "Rampa boş", w / 2 - Gorunum.O(30), h / 2, Color.Gainsboro); return; }
        // Tırın arkası kapıya yaklaşır, bir süre bekler
        var t = Math.Min(1f, _kare % 220 / 120f);
        float en = w * (0.22f + 0.2f * t), boy = en * 0.72f, x = (w - en) / 2, y = h * 0.28f + h * 0.04f * t;
        using var dorse = new SolidBrush(Color.FromArgb(226, 232, 240));
        using var teker = new SolidBrush(Color.Black);
        g.FillRectangle(dorse, x, y, en, boy);
        g.DrawLine(Pens.Gray, x + en / 2, y, x + en / 2, y + boy);
        g.FillRectangle(teker, x + en * .05f, y + boy, en * .2f, boy * .16f);
        g.FillRectangle(teker, x + en * .75f, y + boy, en * .2f, boy * .16f);
        var boyut = TextRenderer.MeasureText(AltYazi, Gorunum.BolumBaslikFont);
        var plaka = new Rectangle((int)(x + en / 2) - boyut.Width / 2 - 6, (int)(y + boy * .74f), boyut.Width + 12, boyut.Height + 4);
        g.FillRectangle(Brushes.White, plaka);
        g.DrawRectangle(Pens.Black, plaka);
        TextRenderer.DrawText(g, AltYazi, Gorunum.BolumBaslikFont, plaka, Color.Black, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (t >= 1)   // okuma çerçevesi
        {
            using var yesil = new Pen(Color.FromArgb(34, 197, 94), 2);
            g.DrawRectangle(yesil, Rectangle.Inflate(plaka, 5, 5));
        }
    }

    private void KoridorCiz(Graphics g, int w, int h)
    {
        var orta = new PointF(w / 2f, h * .42f);
        using var raf = new Pen(Color.FromArgb(245, 158, 11), 2);
        using var mal = new SolidBrush(Color.FromArgb(120, 214, 200, 170));
        for (var i = 0; i < 7; i++)
        {
            var d = ((i * 32 + _kare * 2) % 224) / 224f;   // yaklaşan raflar
            d *= d;
            float yarim = 18 + d * w * .62f, ust = orta.Y - 10 - d * h * .45f, alt = orta.Y + 14 + d * h * .62f;
            foreach (var yon in new[] { -1, 1 })
            {
                var x = orta.X + yon * yarim;
                g.DrawLine(raf, x, ust, x, alt);
                g.FillRectangle(mal, x - (yon < 0 ? 0 : 6 + d * 40), (ust + alt) / 2, 6 + d * 40, 5 + d * 30);
            }
        }
        using var catal = new Pen(Color.FromArgb(148, 163, 184), 6);
        g.DrawLine(catal, w * .34f, h, w * .42f, h * .74f);
        g.DrawLine(catal, w * .66f, h, w * .58f, h * .74f);
        Yaz(g, AltYazi, 8, Gorunum.O(26), Color.Gainsboro);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _zaman.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>IP kameradan saniyede bir anlık görüntü (JPEG) çeker. RTSP video akışı desteklenmez.</summary>
public class AgKamerasiGorunumu : KameraGorunumu
{
    private static readonly HttpClient Istemci = new() { Timeout = TimeSpan.FromSeconds(4), MaxResponseContentBufferSize = 8 * 1024 * 1024 };
    private readonly PictureBox _resim = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom };
    private readonly Label _durum = new() { Dock = DockStyle.Bottom, ForeColor = Color.Gainsboro, AutoEllipsis = true, Height = Gorunum.O(22) };
    private readonly System.Windows.Forms.Timer _zaman = new() { Interval = 1000 };
    private bool _bekliyor;

    public AgKamerasiGorunumu(Kamera k) : base(k)
    {
        _durum.Text = $"● {k.Ad} · bağlanıyor";
        Controls.Add(_resim);
        Controls.Add(_durum);
        _zaman.Tick += async (_, _) => await CekAsync();
        _zaman.Start();
    }

    private async Task CekAsync()
    {
        if (_bekliyor || !Visible) return;
        _bekliyor = true;
        try
        {
            var veri = await Istemci.GetByteArrayAsync(Kamera.Adres);
            if (IsDisposed) return;
            using var akis = new MemoryStream(veri);
            using var gelen = Image.FromStream(akis);
            var eski = _resim.Image;
            _resim.Image = new Bitmap(gelen);
            eski?.Dispose();
            _durum.Text = $"● {Kamera.Ad} · canlı {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex) { if (!IsDisposed) _durum.Text = $"{Kamera.Ad}: görüntü alınamadı ({ex.GetBaseException().Message})"; }
        finally { _bekliyor = false; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _zaman.Dispose(); _resim.Image?.Dispose(); }
        base.Dispose(disposing);
    }
}

/// <summary>Bu bilgisayarın kamerası (webcam). İzni WebView2 kullanıcıya sorar.</summary>
public class BilgisayarKamerasiGorunumu : KameraGorunumu
{
    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };

    public BilgisayarKamerasiGorunumu(Kamera k) : base(k)
    {
        Controls.Add(_web);
        HandleCreated += async (_, _) =>
        {
            try { await WebSayfa.GosterAsync(_web, "Web.kamera.html", new[] { k.Ad }); }
            catch (Exception ex) { Controls.Clear(); Controls.Add(new Label { Dock = DockStyle.Fill, ForeColor = Color.Gainsboro, Text = "Kamera açılamadı: " + ex.GetBaseException().Message }); }
        };
    }
}
