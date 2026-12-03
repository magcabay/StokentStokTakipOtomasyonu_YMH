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
    private readonly ITahminModeli[] _modeller = [new HareketliOrtalamaModeli(), new UstelDuzeltmeModeli(), new HoltWintersModeli()];
    private readonly ComboBoxEdit _model = new() { Width = Gorunum.O(220) };
    private readonly LabelControl _ozet;
    private readonly GridControl _izgara = new();
    private readonly GridView _gorunum;
    private readonly ProjeksiyonGrafigi _grafik = new() { Dock = DockStyle.Bottom, Height = Gorunum.O(220) };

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
                Kaynak = t, Urun = t.UrunAdi, Stok = t.Stok, Gunluk = t.GunlukTuketim,
                Kalan = t.KalanGun is { } g ? $"{g} gün" : "tüketim yok",
                Tukenme = t.TukenmeTarihi?.ToString("dd.MM.yyyy") ?? "",
                Yoldaki = t.Yoldaki, Oneri = t.OnerilenMiktar,
                Siparis = t.OnerilenMiktar > 0 ? t.SiparisTarihi?.ToString("dd.MM.yyyy") ?? "" : "",
                Seviye = t.KalanGun switch { null => Seviye.Pasif, <= 3 => Seviye.Kritik, <= 10 => Seviye.Dikkat, _ => Seviye.Normal }
            }).ToList();
            _ozet.Text = $"{satirlar.Count(s => s.Oneri > 0)} ürün için sipariş önerisi var · geçmiş çıkış hareketlerine göre";
            _izgara.DataSource = satirlar;
            Arayuz.Sutunlar(_gorunum, (nameof(Satir.Urun), "Ürün", 0), (nameof(Satir.Stok), "Stok", 80),
                (nameof(Satir.Gunluk), "Günlük çıkış", 100), (nameof(Satir.Kalan), "Kalan süre", 120),
                (nameof(Satir.Tukenme), "Tükenme", 100), (nameof(Satir.Yoldaki), "Yolda", 80),
                (nameof(Satir.Oneri), "Sipariş önerisi", 120), (nameof(Satir.Siparis), "En geç sipariş", 110));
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
        public Seviye Seviye { get; init; }
    }
}

/// <summary>30 günlük beklenen stok eğrisi ve minimum stok çizgisi.</summary>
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
        Yaz(g, $"Yeniden sipariş noktası {_t.YenidenSiparisNoktasi:N0} · tedarik süresi {_t.TedarikSuresiGun} gün",
            Gorunum.KartEtiketFont, Gorunum.Ikincil, new Rectangle(b, b / 2 + baslikH, alan.Width - 2 * b, yaziH));

        var bugun = DateOnly.FromDateTime(DateTime.UtcNow);
        var seri = TahminServisi.Projeksiyon(_t, bugun);
        var sol = b; var sag = alan.Right - b;
        var ust = b / 2 + baslikH + yaziH + b; var alt = alan.Bottom - yaziH - b / 2;
        if (alt - ust < 20) return;
        var enBuyuk = Math.Max(1m, Math.Max(seri.Max(), _t.MinStok)) * 1.1m;
        PointF Nokta(int i, decimal v) => new(sol + (sag - sol) * i / (float)(seri.Count - 1), alt - (alt - ust) * (float)(v / enBuyuk));

        using (var cizgi = new Pen(Gorunum.Cizgi)) g.DrawLine(cizgi, sol, alt, sag, alt);
        var noktalar = seri.Select((v, i) => Nokta(i, v)).ToArray();
        using (var dolgu = new SolidBrush(Color.FromArgb(30, Gorunum.GirisRengi)))
            g.FillPolygon(dolgu, noktalar.Append(new PointF(sag, alt)).Append(new PointF(sol, alt)).ToArray());
        using (var egri = new Pen(Gorunum.GirisRengi, Gorunum.O(2))) g.DrawLines(egri, noktalar);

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
