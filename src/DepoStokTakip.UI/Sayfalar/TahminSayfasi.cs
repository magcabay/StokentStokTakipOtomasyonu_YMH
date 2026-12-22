using System.Drawing.Drawing2D;
using DepoStokTakip.Business.Tahmin;
using DepoStokTakip.DataAccess;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Hangi ürün ne zaman biter, ne zaman ve ne kadar sipariş verilmeli.</summary>
public class TahminSayfasi : Sayfa
{
    private readonly ITahminModeli[] _modeller = [new HareketliOrtalamaModeli(), new UstelDuzeltmeModeli(), new HoltWintersModeli(), new MlNetSsaModeli()];
    private readonly ComboBoxEdit _model = new() { Width = Gorunum.O(220) };
    private readonly LabelControl _ozet;
    private readonly GridControl _izgara = new();
    private readonly GridView _gorunum;
    private readonly ProjeksiyonGrafigi _grafik = new() { Dock = DockStyle.Bottom, Height = Gorunum.O(240) };

    public override string Baslik => "Stok tahmini";

    public TahminSayfasi()
    {
        _ozet = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_ozet);
        baslik.Controls.Add(Etiket("Stok tahmini", Gorunum.BaslikFont));

        foreach (var m in _modeller) _model.Properties.Items.Add(m.Ad);
        _model.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _model.SelectedIndex = 0;
        _model.Margin = new Padding(0, 4, 8, 0);
        _model.SelectedIndexChanged += async (_, _) => await YenileAsync();
        var cubuk = Arayuz.Cubuk(52, _model, Arayuz.Dugme("Yenile", 90, async (_, _) => await YenileAsync()));
        if (Oturum.Profil.Gorur("satinalma"))
            cubuk.Controls.Add(Arayuz.Birincil(Arayuz.Dugme("Satın alma önerileri", 180, (_, _) => SayfayaGit("satinalma", "oneri"))));

        _gorunum = Arayuz.Izgara(_izgara, "Tahmin için ürün yok");
        Arayuz.Rozet(_gorunum, nameof(Satir.Kalan), s => (s as Satir)?.Seviye);
        _gorunum.FocusedRowObjectChanged += (_, _) => _grafik.Ayarla((_gorunum.GetFocusedRow() as Satir)?.Kaynak);

        Controls.Add(Arayuz.Bolum("Ürün bazında tahmin", _izgara));
        Controls.Add(_grafik);
        Controls.Add(cubuk);
        Controls.Add(baslik);
    }

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var tahminler = await new TahminServisi(db, _modeller[Math.Max(0, _model.SelectedIndex)]).HesaplaAsync();
            var satirlar = tahminler.Select(t => new Satir
            {
                Kaynak = t, Urun = t.UrunAdi, Stok = t.Stok, Gunluk = Math.Round(t.GunlukTuketim, 1),
                Kalan = t.KalanGun is { } g ? $"{g} gün" : "tüketim yok",
                Tukenme = t.TukenmeTarihi?.ToString("dd.MM.yyyy") ?? "",
                Yoldaki = t.Yoldaki, Oneri = t.OnerilenMiktar,
                Siparis = t.OnerilenMiktar > 0 ? t.SiparisTarihi?.ToString("dd.MM.yyyy") ?? "" : "",
                Tasima = t.TasimaOnerisi,
                Seviye = t.KalanGun switch { null => Seviye.Pasif, <= 3 => Seviye.Kritik, <= 10 => Seviye.Dikkat, _ => Seviye.Normal }
            }).ToList();
            _ozet.Text = $"{satirlar.Count(s => s.Oneri > 0)} ürün için sipariş önerisi var · {tahminler.Count(t => t.Uyari.Length > 0)} ürün yoldaki mal gelmeden tükeniyor";
            _izgara.DataSource = satirlar;
            Arayuz.Sutunlar(_gorunum, (nameof(Satir.Urun), "Ürün", 250), (nameof(Satir.Stok), "Stok", 65),
                (nameof(Satir.Gunluk), "Günlük", 70), (nameof(Satir.Kalan), "Kalan süre", 95),
                (nameof(Satir.Tukenme), "Tükenme", 90), (nameof(Satir.Yoldaki), "Yolda", 65),
                (nameof(Satir.Oneri), "Öneri kg", 75), (nameof(Satir.Siparis), "En geç sipariş", 105),
                (nameof(Satir.Tasima), "Taşıma", 115));
            _grafik.Ayarla((_gorunum.GetFocusedRow() as Satir)?.Kaynak);
        }
        catch (Exception ex) { _ozet.Text = "Veriler yüklenemedi: " + ex.GetBaseException().Message; }
    }

    private sealed class Satir
    {
        public required UrunTahmini Kaynak { get; init; }
        public string Urun { get; init; } = "";
        public decimal Stok { get; init; }
        public decimal Gunluk { get; init; }
        public string Kalan { get; init; } = "";
        public string Tukenme { get; init; } = "";
        public decimal Yoldaki { get; init; }
        public decimal Oneri { get; init; }
        public string Siparis { get; init; } = "";
        public string Tasima { get; init; } = "";
        public Seviye Seviye { get; init; }
    }
}

/// <summary>Solda son 30 günün tüketimi; sağda 30 günlük stok tahmini, güven bandı, minimum çizgisi ve yoldaki sevkiyatların varışları.</summary>
public class ProjeksiyonGrafigi : YuzeyKontrolu
{
    private UrunTahmini? _t;

    public void Ayarla(UrunTahmini? t) { _t = t; Invalidate(); }

    protected override void Ciz(Graphics g, Rectangle alan)
    {
        var b = Gorunum.O(16);
        var baslikH = Gorunum.BolumBaslikFont.Height;
        var yaziH = Gorunum.KartEtiketFont.Height;
        if (_t is null) { Yaz(g, "Grafik için ürün seçin", Gorunum.BolumBaslikFont, Gorunum.Ikincil, alan, TextFormatFlags.HorizontalCenter); return; }

        Yaz(g, $"{_t.UrunAdi}: önümüzdeki 30 gün", Gorunum.BolumBaslikFont, Gorunum.Metin, new Rectangle(b, b / 2, alan.Width - 2 * b, baslikH));
        Yaz(g, _t.Uyari.Length > 0 ? _t.Uyari : $"Yeniden sipariş noktası {_t.YenidenSiparisNoktasi:N0} · tedarik süresi {_t.TedarikSuresiGun} gün",
            Gorunum.KartEtiketFont, _t.Uyari.Length > 0 ? Gorunum.Kritik : Gorunum.Ikincil, new Rectangle(b, b / 2 + baslikH, alan.Width - 2 * b, yaziH));

        var bugun = DateOnly.FromDateTime(DateTime.UtcNow);
        var seri = TahminServisi.Projeksiyon(_t, bugun);
        var sol = b; var sag = alan.Right - b;
        var ust = b / 2 + baslikH + yaziH + b; var alt = alan.Bottom - yaziH - b / 2;
        if (alt - ust < 20) return;
        var bant = seri.Select((v, i) => (Alt: Math.Max(0, v - _t.Sapma * (decimal)Math.Sqrt(i)), Ust: v + _t.Sapma * (decimal)Math.Sqrt(i))).ToList();
        var enBuyuk = Math.Max(1m, Math.Max(bant.Max(x => x.Ust), _t.MinStok)) * 1.1m;
        if (_t.Gecmis.Count > 0)
        {
            var en = (sag - sol) * 28 / 100;
            var tepe = Math.Max(1m, _t.Gecmis.Max());
            using var cubukF = new SolidBrush(Color.FromArgb(170, Gorunum.CikisRengi));
            for (var i = 0; i < _t.Gecmis.Count; i++)
            {
                var h = (float)(_t.Gecmis[i] / tepe) * (alt - ust);
                g.FillRectangle(cubukF, sol + en * i / (float)_t.Gecmis.Count, alt - h, Math.Max(1, en / (float)_t.Gecmis.Count - 2), h);
            }
            using (var cz = new Pen(Gorunum.Cizgi)) g.DrawLine(cz, sol, alt, sol + en, alt);
            Yaz(g, $"Son 30 gün tüketim (en çok {tepe:N0})", Gorunum.KartEtiketFont, Gorunum.Ikincil, new Rectangle(sol, alt + 2, en, yaziH), TextFormatFlags.HorizontalCenter);
            sol += en + b * 2;
        }
        PointF Nokta(int i, decimal v) => new(sol + (sag - sol) * i / (float)(seri.Count - 1), alt - (alt - ust) * (float)(v / enBuyuk));

        using (var cizgi = new Pen(Gorunum.Cizgi)) g.DrawLine(cizgi, sol, alt, sag, alt);
        var noktalar = seri.Select((v, i) => Nokta(i, v)).ToArray();
        using (var dolgu = new SolidBrush(Color.FromArgb(30, Gorunum.GirisRengi)))
            g.FillPolygon(dolgu, noktalar.Append(new PointF(sag, alt)).Append(new PointF(sol, alt)).ToArray());
        if (_t.Sapma > 0)
            using (var bantF = new SolidBrush(Color.FromArgb(45, Gorunum.Mor)))
                g.FillPolygon(bantF, bant.Select((x, i) => Nokta(i, x.Ust)).Concat(bant.Select((x, i) => Nokta(i, x.Alt)).Reverse()).ToArray());
        using (var egri = new Pen(Gorunum.GirisRengi, Gorunum.O(2))) g.DrawLines(egri, noktalar);
        var sira = 0;
        foreach (var v in _t.Varislar)
        {
            var i = Math.Max(1, v.Varis.DayNumber - bugun.DayNumber);
            if (i > 30) continue;
            var x = Nokta(i, 0).X;
            var renk = v.Gecikmeli ? Gorunum.Kritik : Gorunum.Normal;
            using (var dik = new Pen(renk) { DashStyle = DashStyle.Dot }) g.DrawLine(dik, x, ust, x, alt);
            using (var nokta = new SolidBrush(renk)) g.FillEllipse(nokta, x - 5, Nokta(i, seri[i]).Y - 5, 10, 10);
            Yaz(g, $"{v.No} +{v.Miktar:N0}", Gorunum.KartEtiketFont, renk,
                new Rectangle((int)Math.Min(x + 4, sag - Gorunum.O(150)), ust + sira++ % 3 * yaziH, Gorunum.O(150), yaziH));
        }

        if (_t.MinStok > 0)
        {
            var y = Nokta(0, _t.MinStok).Y;
            using var kesik = new Pen(Gorunum.Kritik) { DashStyle = DashStyle.Dash };
            g.DrawLine(kesik, sol, y, sag, y);
            Yaz(g, $"min. {_t.MinStok:N0}", Gorunum.KartEtiketFont, Gorunum.Kritik, new Rectangle(sol, (int)y - yaziH, sag - sol, yaziH), TextFormatFlags.Right);
        }
        for (var i = 0; i <= 30; i += 5)
            Yaz(g, bugun.AddDays(i).ToString("dd.MM"), Gorunum.KartEtiketFont, Gorunum.Ikincil,
                new Rectangle((int)Math.Clamp(Nokta(i, 0).X - Gorunum.O(30), sol, sag - Gorunum.O(60)), alt + 2, Gorunum.O(60), yaziH), TextFormatFlags.HorizontalCenter);
    }
}
