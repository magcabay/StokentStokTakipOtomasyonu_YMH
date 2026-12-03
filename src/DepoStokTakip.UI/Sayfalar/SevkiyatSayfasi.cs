using DepoStokTakip.Business.Lojistik;
using DepoStokTakip.Business.Pano;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Gelen ve giden sevkiyatlar. Sadece izin verilen sonraki adımlar düğme olarak çıkar (State).</summary>
public class SevkiyatSayfasi : Sayfa
{
    private const string Aktif = "Aktif", Gelen = "Gelen", Giden = "Giden", Geciken = "Geciken", Hepsi = "Tümü";

    private readonly ComboBoxEdit _suzgec = new() { Width = Gorunum.O(150) };
    private readonly LabelControl _ozet, _secili, _rota;
    private readonly GridControl _izgara = new(), _kalemIzgara = new(), _gecmisIzgara = new();
    private readonly GridView _gorunum, _kalemGorunum, _gecmisGorunum;
    private readonly FlowLayoutPanel _adimlar = new() { Dock = DockStyle.Top, Height = Gorunum.O(92), Padding = new Padding(0, 4, 0, 4), BackColor = Color.Transparent };
    private List<Satir> _satirlar = new();

    public override string Baslik => "Sevkiyatlar";

    public SevkiyatSayfasi()
    {
        _ozet = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_ozet);
        baslik.Controls.Add(Etiket("Sevkiyatlar", Gorunum.BaslikFont));

        _suzgec.Properties.Items.AddRange(new[] { Aktif, Gelen, Giden, Geciken, Hepsi });
        _suzgec.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _suzgec.EditValue = Aktif;
        _suzgec.Margin = new Padding(0, 4, 8, 0);
        _suzgec.SelectedIndexChanged += (_, _) => Suz();
        var cubuk = Arayuz.Cubuk(52, _suzgec, Arayuz.Dugme("Yenile", 90, async (_, _) => await YenileAsync()),
            Arayuz.Dugme("İrsaliye yazdır", 140, (_, _) => Irsaliye()));

        _gorunum = Arayuz.Izgara(_izgara, "Bu süzgece uyan sevkiyat yok");
        _gorunum.FocusedRowObjectChanged += (_, _) => Detay();
        Arayuz.Rozet(_gorunum, nameof(Satir.Durum), s => (s as Satir)?.Seviye);

        _kalemGorunum = Arayuz.Izgara(_kalemIzgara, "Kalem yok");
        _gecmisGorunum = Arayuz.Izgara(_gecmisIzgara, "Henüz durum değişikliği yok");
        _secili = Etiket("", Gorunum.BolumBaslikFont);
        _rota = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var ust = Arayuz.Panel(DockStyle.Top, 52);
        ust.Controls.Add(_rota);
        ust.Controls.Add(_secili);

        var listeler = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, BackColor = Color.Transparent };
        listeler.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        listeler.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        listeler.Controls.Add(Arayuz.Bolum("Yük", _kalemIzgara), 0, 0);
        listeler.Controls.Add(Arayuz.Bolum("Durum geçmişi", _gecmisIzgara), 0, 1);

        var bolme = new SplitContainerControl { Dock = DockStyle.Fill, FixedPanel = SplitFixedPanel.Panel2, SplitterPosition = Gorunum.O(420) };
        bolme.Panel1.Controls.Add(Arayuz.Bolum("Sevkiyat listesi", _izgara));
        bolme.Panel2.Controls.Add(listeler);
        bolme.Panel2.Controls.Add(_adimlar);
        bolme.Panel2.Controls.Add(ust);

        Controls.Add(bolme);
        Controls.Add(cubuk);
        Controls.Add(baslik);
    }

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            _satirlar = (await new SevkiyatServisi(db).ListeAsync()).Select(Satir.Olustur).ToList();
            _ozet.Text = $"{_satirlar.Count(s => s.AktifSevkiyat)} aktif · {_satirlar.Count(s => s.Gecikmis)} geciken";
            Suz();
        }
        catch (Exception ex) { _ozet.Text = "Veriler yüklenemedi: " + ex.GetBaseException().Message; }
    }

    private void Suz()
    {
        _izgara.DataSource = (_suzgec.EditValue as string) switch
        {
            Aktif => _satirlar.Where(s => s.AktifSevkiyat).ToList(),
            Gelen => _satirlar.Where(s => s.Kaynak.Yon == SevkiyatYonu.Gelen).ToList(),
            Giden => _satirlar.Where(s => s.Kaynak.Yon == SevkiyatYonu.Giden).ToList(),
            Geciken => _satirlar.Where(s => s.Gecikmis).ToList(),
            _ => _satirlar
        };
        Arayuz.Sutunlar(_gorunum, (nameof(Satir.No), "Sevkiyat", 150), (nameof(Satir.Yon), "Yön", 60),
            (nameof(Satir.Arac), "Araç", 0), (nameof(Satir.Firma), "Firma", 160),
            (nameof(Satir.Varis), "Tahmini varış", 120), (nameof(Satir.Durum), "Durum", 140));
        Detay();
    }

    private void Detay()
    {
        foreach (Control c in _adimlar.Controls.Cast<Control>().ToList()) { _adimlar.Controls.Remove(c); c.Dispose(); }
        if (_gorunum.GetFocusedRow() is not Satir satir)
        {
            _secili.Text = "Sevkiyat seçin"; _rota.Text = "";
            _kalemIzgara.DataSource = null; _gecmisIzgara.DataSource = null;
            return;
        }
        var s = satir.Kaynak;
        _secili.Text = $"{s.SevkiyatNo} · {satir.Durum}";
        _rota.Text = $"{s.CikisNoktasi} → {s.VarisNoktasi}";

        foreach (var sonraki in s.IzinVerilenSonrakiDurumlar())
            _adimlar.Controls.Add(Arayuz.Dugme(sonraki == SevkiyatDurumu.Iptal ? "İptal et" : "→ " + DurumAdi(sonraki), 130,
                async (_, _) => await DurumAsync(s, sonraki)));
        if (satir.AktifSevkiyat)
            _adimlar.Controls.Add(Arayuz.Dugme("+6 saat gecikme", 130, async (_, _) => await GecikmeAsync(s)));

        _kalemIzgara.DataSource = s.Kalemler.Select(k => new
        {
            Urun = k.Urun?.Ad ?? "", Beklenen = k.BeklenenMiktar, Gelen = k.GelenMiktar
        }).ToList();
        Arayuz.Sutunlar(_kalemGorunum, ("Urun", "Ürün", 0), ("Beklenen", "Beklenen", 80), ("Gelen", "Gelen", 70));

        _gecmisIzgara.DataSource = s.DurumGecmisi.OrderByDescending(d => d.Zaman)
            .Select(d => new { Zaman = Yerel(d.Zaman), Durum = DurumAdi(d.YeniDurum) }).ToList();
        Arayuz.Sutunlar(_gecmisGorunum, ("Zaman", "Zaman", 110), ("Durum", "Yeni durum", 0));
    }

    private void Irsaliye()
    {
        if (_gorunum.GetFocusedRow() is not Satir s) return;
        Baski.Onizle(this, _kalemIzgara, $"Sevk irsaliyesi · {s.No}", $"{s.Firma} · {s.Arac} · {_rota.Text}", imza: true);
    }

    private async Task DurumAsync(Sevkiyat s, SevkiyatDurumu yeni)
    {
        if (!Arayuz.Onay(this, $"{s.SevkiyatNo} durumu \"{DurumAdi(yeni)}\" olsun mu?")) return;
        await IslemAsync(servis => servis.DurumDegistirAsync(s.Id, yeni, Oturum.Kullanici?.Id));
    }

    private async Task GecikmeAsync(Sevkiyat s)
    {
        if (!Arayuz.Onay(this, $"{s.SevkiyatNo} için tahmini varış 6 saat ertelensin mi?")) return;
        await IslemAsync(servis => servis.GecikmeBildirAsync(s.Id, TimeSpan.FromHours(6)));
    }

    private async Task IslemAsync(Func<SevkiyatServisi, Task<Business.Ortak.Sonuc>> islem)
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = await islem(new SevkiyatServisi(db));
            if (!sonuc.Basarili) Arayuz.Hata(this, sonuc.Mesaj);
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
        await YenileAsync();
    }

    private static string Yerel(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), PanoServisi.TurkiyeSaati()).ToString("dd.MM HH:mm");

    private static string DurumAdi(SevkiyatDurumu d) => d switch
    {
        SevkiyatDurumu.Planlandi => "Planlandı", SevkiyatDurumu.Hazirlaniyor => "Hazırlanıyor",
        SevkiyatDurumu.Yuklendi => "Yüklendi", SevkiyatDurumu.Yolda => "Yolda",
        SevkiyatDurumu.LimandaGumrukte => "Gümrükte", SevkiyatDurumu.DepoKapisinda => "Kapıda",
        SevkiyatDurumu.Rampada => "Rampada", SevkiyatDurumu.Bosaltildi => "Boşaltıldı",
        SevkiyatDurumu.Tamamlandi => "Tamamlandı", _ => "İptal"
    };

    private sealed class Satir
    {
        public required Sevkiyat Kaynak { get; init; }
        public string No => Kaynak.SevkiyatNo;
        public string Yon => Kaynak.Yon == SevkiyatYonu.Gelen ? "Gelen" : "Giden";
        public string Arac => Kaynak.TasimaAraci?.Tanim ?? "";
        public string Firma => Kaynak.Cari?.Unvan ?? "";
        public string Varis => Yerel(Kaynak.TahminiVaris);
        public bool AktifSevkiyat => Kaynak.Durum is not (SevkiyatDurumu.Tamamlandi or SevkiyatDurumu.Iptal);
        public bool Gecikmis => AktifSevkiyat && Kaynak.GecikmeliMi;
        public string Durum => DurumAdi(Kaynak.Durum) + (Gecikmis ? " · gecikmeli" : "");
        public Seviye Seviye => !AktifSevkiyat ? Seviye.Pasif : Gecikmis ? Seviye.Dikkat
            : Kaynak.Durum is SevkiyatDurumu.DepoKapisinda or SevkiyatDurumu.Rampada or SevkiyatDurumu.Bosaltildi ? Seviye.Normal
            : Seviye.Yolda;

        public static Satir Olustur(Sevkiyat s) => new() { Kaynak = s };
    }
}
