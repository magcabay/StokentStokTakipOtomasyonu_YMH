using DepoStokTakip.Business.Simulasyon;
using DepoStokTakip.DataAccess;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Toplama rotası simülasyonu: stratejileri mesafeyle karşılaştırır, seçileni planda yürütür.</summary>
public class RotaSayfasi : Sayfa
{
    private static readonly IToplamaRotasi[] Rotalar = [new ListeSirasiRotasi(), new SSekliRotasi(), new EnYakinKomsuRotasi()];
    private const double YurumeHizi = 1.2;   // m/sn
    private const double OkutmaSn = 20;      // her durakta alma + okutma

    private readonly ComboBoxEdit _rota = Giris.Liste(Rotalar.Select(r => new Secenek(r, r.Ad)));
    private readonly ComboBoxEdit _hiz = Giris.Liste([new Secenek(1, "1x"), new Secenek(5, "5x"), new Secenek(20, "20x")]);
    private readonly LabelControl _durum, _karsilastirma;
    private readonly Plan _plan = new() { Dock = DockStyle.Fill };
    private readonly System.Windows.Forms.Timer _saat = new() { Interval = 50 };
    private DepoPlani? _depo;
    private List<Durak> _duraklar = new();
    private string _kaynak = "";

    public override string Baslik => "Toplama rotası";

    public RotaSayfasi()
    {
        _durum = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_durum);
        baslik.Controls.Add(Etiket(Baslik, Gorunum.BaslikFont));
        _rota.Width = Gorunum.O(160); _hiz.Width = Gorunum.O(70);
        _rota.Margin = _hiz.Margin = new Padding(0, 4, 8, 0);
        Giris.Sec(_rota, Rotalar[2]);
        Giris.Sec(_hiz, 5);
        var cubuk = Arayuz.Cubuk(52, _rota, _hiz,
            Arayuz.Birincil(Arayuz.Dugme("Simülasyonu başlat", 180, (_, _) => Baslat())),
            Arayuz.Dugme("Açık siparişler (dalga)", 190, async (_, _) => await DalgaAsync()),
            Arayuz.Dugme("Rastgele 15 durak", 160, (_, _) => Rastgele()),
            Arayuz.Dugme("5 rastgele sipariş üret", 190, async (_, _) => await SiparisUretAsync()));
        _rota.SelectedIndexChanged += (_, _) => Hesapla();
        _hiz.SelectedIndexChanged += (_, _) => _plan.Hiz = Giris.Deger<int>(_hiz);
        _karsilastirma = Etiket("", Gorunum.BolumBaslikFont);
        var ust = Arayuz.Panel(DockStyle.Top, 64);
        ust.Controls.Add(_karsilastirma);
        _saat.Tick += (_, _) => { if (!_plan.Ilerle(_saat.Interval / 1000.0 * YurumeHizi)) _saat.Stop(); };
        Controls.Add(new KartPanel("Depo planı (üstten)", _plan));
        Controls.Add(ust);
        Controls.Add(cubuk);
        Controls.Add(baslik);
    }

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            _depo = await new SimulasyonServisi(db).PlanAsync();
            await DalgaAsync();
        }
        catch (Exception ex) { _durum.Text = ex.GetBaseException().Message; }
    }

    private async Task DalgaAsync()
    {
        if (_depo is null) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var d = await new SimulasyonServisi(db).DalgaAsync(_depo, Giris.Deger<IToplamaRotasi>(_rota)!);
            _duraklar = d.Duraklar;
            _kaynak = d.SiparisSayisi == 0 ? "Açık sipariş yok; rastgele durak üretebilirsiniz."
                : $"{d.SiparisSayisi} sipariş · tek tek toplama {d.AyriTurlarM:N0} m, tek dalgada {d.TekDalgaM:N0} m (%{(d.AyriTurlarM == 0 ? 0 : 100 * (1 - d.TekDalgaM / d.AyriTurlarM)):N0} kazanç)";
            Hesapla();
        }
        catch (Exception ex) { _durum.Text = ex.GetBaseException().Message; }
    }

    /// <summary>Gerçek siparişler üretir ve hemen dalga olarak gösterir (siparişler normal akışa da girer).</summary>
    private async Task SiparisUretAsync()
    {
        if (!Arayuz.Onay(this, "5 rastgele satış siparişi oluşturulsun mu?\nSiparişler toplama ekranına da düşer.")) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = await new SimulasyonServisi(db).RastgeleSiparislerAsync(5);
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
            await DalgaAsync();
            _durum.Text = "✔ " + sonuc.Mesaj + " · " + _kaynak;
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private void Rastgele()
    {
        if (_depo is null) return;
        _duraklar = _depo.Gozler.OrderBy(_ => Random.Shared.Next()).Take(15).ToList();
        _kaynak = "Rastgele üretilmiş 15 duraklık sipariş";
        Hesapla();
    }

    private void Hesapla()
    {
        if (_depo is null) return;
        _saat.Stop();
        _durum.Text = _kaynak;
        _karsilastirma.Text = string.Join("     ", Rotalar.Select(r =>
        {
            var m = _depo.TurUzunlugu(r.Sirala(_depo, _duraklar));
            return $"{r.Ad}: {m:N0} m ≈ {(m / YurumeHizi + _duraklar.Count * OkutmaSn) / 60:N1} dk";
        }));
        var rota = Giris.Deger<IToplamaRotasi>(_rota)!;
        _plan.Hiz = Giris.Deger<int>(_hiz);
        _plan.Ayarla(_depo, rota.Sirala(_depo, _duraklar));
    }

    private void Baslat()
    {
        if (_duraklar.Count == 0) return;
        _plan.Basa();
        _saat.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _saat.Dispose();
        base.Dispose(disposing);
    }

    private sealed class Plan : Control
    {
        private DepoPlani? _depo;
        private List<Durak> _sira = new();
        private readonly List<(double X, double Y)> _yol = new();
        private double _gidilen;
        public int Hiz { get; set; } = 5;

        public Plan() => SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        public void Ayarla(DepoPlani depo, List<Durak> sira)
        {
            _depo = depo; _sira = sira; _yol.Clear();
            var tur = sira.Prepend(depo.Cikis).Append(depo.Cikis).ToList();
            for (var i = 1; i < tur.Count; i++) _yol.AddRange(depo.Yol(tur[i - 1], tur[i]));
            Basa();
        }

        public void Basa() { _gidilen = 0; Invalidate(); }

        /// <summary>Toplayıcıyı yürütür; tur bitince false döner.</summary>
        public bool Ilerle(double metre)
        {
            _gidilen += metre * Hiz;
            Invalidate();
            return _gidilen < Uzunluk(_yol.Count - 1);
        }

        private double Uzunluk(int son) => Enumerable.Range(1, Math.Max(0, son)).Sum(i => Math.Abs(_yol[i].X - _yol[i - 1].X) + Math.Abs(_yol[i].Y - _yol[i - 1].Y));

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Gorunum.KartZemin);
            if (_depo is null || _depo.Gozler.Count == 0) return;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            double x1 = _depo.SolYol - 1, x2 = _depo.SagYol + 1, y1 = _depo.Gozler.Min(d => d.Y) - 1.5, y2 = _depo.Cikis.Y + 1;
            var kenar = Gorunum.O(48);   // koridor harfleri ve toplayıcı için boşluk
            double ox = (Width - 2 * kenar) / (x2 - x1), oy = Height / (y2 - y1);
            PointF N(double x, double y) => new((float)(kenar + (x - x1) * ox), (float)((y - y1) * oy));

            using var raf = new SolidBrush(Gorunum.Cizgi);
            foreach (var d in _depo.Gozler)
            {
                var p = N(d.X - 0.55, d.Y - 0.9);
                g.FillRectangle(raf, p.X, p.Y, (float)(0.9 * ox), (float)(0.55 * oy));
            }
            foreach (var grup in _depo.Gozler.GroupBy(d => d.Y))
                TextRenderer.DrawText(g, grup.First().Kod[..1], Gorunum.BolumBaslikFont, new Point(Gorunum.O(10), (int)N(x1, grup.Key).Y - Gorunum.O(11)), Gorunum.Ikincil);

            if (_yol.Count > 1)
            {
                using var iz = new Pen(Color.FromArgb(90, Gorunum.GirisRengi), 2) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                g.DrawLines(iz, _yol.Select(p => N(p.X, p.Y)).ToArray());
            }
            using var durak = new SolidBrush(Gorunum.CikisRengi);
            for (var i = 0; i < _sira.Count; i++)
            {
                var p = N(_sira[i].X, _sira[i].Y);
                var r = Gorunum.O(9);
                g.FillEllipse(durak, p.X - r, p.Y - r, 2 * r, 2 * r);
                TextRenderer.DrawText(g, (i + 1).ToString(), Gorunum.KartEtiketFont, new Rectangle((int)p.X - r * 2, (int)p.Y - r, r * 4, r * 2), Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            // Toplayıcı: yol üzerinde gidilen mesafedeki nokta; arkasındaki iz düz çizgi
            var kalan = _gidilen;
            var konum = N(_depo.Cikis.X, _depo.Cikis.Y);
            using var gecilen = new Pen(Gorunum.GirisRengi, 3);
            for (var i = 1; i < _yol.Count && kalan > 0; i++)
            {
                var (a, b) = (_yol[i - 1], _yol[i]);
                var boy = Math.Abs(b.X - a.X) + Math.Abs(b.Y - a.Y);
                var oran = boy == 0 ? 1 : Math.Min(1, kalan / boy);
                konum = N(a.X + (b.X - a.X) * oran, a.Y + (b.Y - a.Y) * oran);
                g.DrawLine(gecilen, N(a.X, a.Y), konum);
                kalan -= boy;
            }
            using var kisi = new SolidBrush(Gorunum.Mor);
            var k = Gorunum.O(11);
            g.FillEllipse(kisi, konum.X - k, konum.Y - k, 2 * k, 2 * k);
            var c = N(_depo.Cikis.X, _depo.Cikis.Y);
            TextRenderer.DrawText(g, "Çıkış / paketleme", Gorunum.KartEtiketFont, new Point((int)c.X + Gorunum.O(14), (int)c.Y - Gorunum.O(8)), Gorunum.Metin);
        }
    }
}
