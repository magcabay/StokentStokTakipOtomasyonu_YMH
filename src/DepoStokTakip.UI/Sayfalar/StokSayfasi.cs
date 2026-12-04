using DepoStokTakip.Business.Pano;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Ürün bazında anlık stok; seçili ürünün gözleri ve hareketleri sağda açılır.</summary>
public class StokSayfasi : Sayfa
{
    private const string Hepsi = "Tümü", Kritikler = "Kritik ve azalan", Tukenenler = "Tükenen";

    private readonly SearchControl _ara = new() { Width = Gorunum.O(320) };
    private readonly ComboBoxEdit _suzgec = new() { Width = Gorunum.O(170) };
    private readonly LabelControl _ozet;
    private readonly GridControl _izgara = new(), _gozIzgara = new(), _hareketIzgara = new();
    private readonly GridView _gorunum, _gozGorunum, _hareketGorunum;
    private readonly LabelControl _urunAdi, _urunBilgi;
    private List<Satir> _satirlar = new();

    public override string Baslik => "Stok";

    public StokSayfasi()
    {
        _ozet = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_ozet);
        baslik.Controls.Add(Etiket("Stok", Gorunum.BaslikFont));

        _suzgec.Properties.Items.AddRange(new[] { Hepsi, Kritikler, Tukenenler });
        _suzgec.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _suzgec.EditValue = Hepsi;
        _suzgec.Margin = new Padding(8, 4, 8, 0);
        _suzgec.SelectedIndexChanged += (_, _) => Suz();
        _ara.Margin = new Padding(0, 4, 0, 0);
        _ara.Properties.NullValuePrompt = "İplik adı, kod veya barkod…";
        var cubuk = Arayuz.Cubuk(52, _ara, _suzgec,
            Arayuz.Dugme("Excel'e aktar", 120, (_, _) => DisaAktar()),
            Arayuz.Dugme("Yenile", 90, async (_, _) => await YenileAsync()));

        _gorunum = Arayuz.Izgara(_izgara, "Gösterilecek ürün yok");
        _ara.Client = _izgara;
        _gorunum.FocusedRowObjectChanged += async (_, _) => await DetayAsync();
        SatirEylemleri.Bagla(_gorunum, o => o is Satir s ? [
            new SatirEylemi("Stok tahminini aç", () => { SayfayaGit("tahmin", "bul:" + s.Ad); return Task.CompletedTask; }),
            new SatirEylemi("İplik kartını aç", () => { SayfayaGit("iplikkart", "bul:" + s.Sku); return Task.CompletedTask; }),
            new SatirEylemi("Depolar arası transfer", () => { SayfayaGit("transfer"); return Task.CompletedTask; }),
            new SatirEylemi("Değişiklik geçmişi", () => GecmisGorunumu.GosterAsync(this, $"{s.Sku} · {s.Ad}", s.UrunId, "Urun", "IplikUrunu"), Ayrac: true)] : [],
            o => { if (o is Satir s) SayfayaGit("tahmin", "bul:" + s.Ad); return Task.CompletedTask; });
        Arayuz.Rozet(_gorunum, nameof(Satir.Durum), s => (s as Satir)?.Seviye);

        _gozGorunum = Arayuz.Izgara(_gozIzgara, "Bu üründen gözlerde stok yok");
        _hareketGorunum = Arayuz.Izgara(_hareketIzgara, "Henüz hareket yok");
        _urunAdi = Etiket("", Gorunum.BolumBaslikFont);
        _urunBilgi = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var urunUst = Arayuz.Panel(DockStyle.Top, 52);
        urunUst.Controls.Add(_urunBilgi);
        urunUst.Controls.Add(_urunAdi);

        var detayListeler = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, BackColor = Color.Transparent };
        detayListeler.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        detayListeler.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        detayListeler.Controls.Add(Arayuz.Bolum("Nerede duruyor", _gozIzgara), 0, 0);
        detayListeler.Controls.Add(Arayuz.Bolum("Son hareketler", _hareketIzgara), 0, 1);

        var bolme = new SplitContainerControl { Dock = DockStyle.Fill, FixedPanel = SplitFixedPanel.Panel2, SplitterPosition = Gorunum.O(330) };
        bolme.Panel1.Controls.Add(Arayuz.Bolum("İplik stoğu", _izgara));
        bolme.Panel2.Controls.Add(detayListeler);
        bolme.Panel2.Controls.Add(urunUst);

        Controls.Add(bolme);
        Controls.Add(cubuk);
        Controls.Add(baslik);
    }

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            _satirlar = (await new StokSorguServisi(db).ListeAsync()).Select(Satir.Olustur).ToList();
            var kritik = _satirlar.Count(s => s.Seviye == Seviye.Kritik);
            _ozet.Text = $"{_satirlar.Count} iplik çeşidi · {_satirlar.Sum(s => s.Miktar):N0} kg · {kritik} kritik";
            Suz();
            await DetayAsync();
        }
        catch (Exception ex) { _ozet.Text = "Veriler yüklenemedi: " + ex.GetBaseException().Message; }
    }

    /// <summary>"kritik" → yalnız kritik ve azalanlar; "urun:5" → o ürün seçili gelir (arama ve pano kartlarından).</summary>
    public override void SuzgecUygula(string suzgec)
    {
        _gorunum.ApplyFindFilter("");
        if (suzgec == "kritik") { _suzgec.EditValue = Kritikler; return; }
        if (suzgec.StartsWith("urun:") && int.TryParse(suzgec[5..], out var id))
        {
            _suzgec.EditValue = Hepsi;
            var satir = _satirlar.FindIndex(s => s.UrunId == id);
            if (satir >= 0) _gorunum.FocusedRowHandle = _gorunum.GetRowHandle(satir);
            return;
        }
        base.SuzgecUygula(suzgec);
    }

    protected override GridView AnaGorunum() => _gorunum;

    private void Suz()
    {
        _izgara.DataSource = (_suzgec.EditValue as string) switch
        {
            Kritikler => _satirlar.Where(s => s.Seviye != Seviye.Normal).ToList(),
            Tukenenler => _satirlar.Where(s => s.Miktar <= 0).ToList(),
            _ => _satirlar
        };
        Arayuz.Sutunlar(_gorunum, (nameof(Satir.Sku), "Kod", 95), (nameof(Satir.Ad), "İplik", 0),
            (nameof(Satir.Miktar), "Stok (kg)", 80),
            (nameof(Satir.Bobin), "Bobin", 62), (nameof(Satir.MinStok), "Min. kg", 66), (nameof(Satir.Durum), "Durum", 90));
    }

    private async Task DetayAsync()
    {
        if (_gorunum.GetFocusedRow() is not Satir s)
        {
            _urunAdi.Text = "Ürün seçin"; _urunBilgi.Text = "";
            _gozIzgara.DataSource = null; _hareketIzgara.DataSource = null;
            return;
        }
        _urunAdi.Text = s.Ad;
        _urunBilgi.Text = s.Ozet.Length > 0 ? $"{s.Egirme} · {s.Bobin:N0} bobin · {s.Barkod}" : $"Barkod {s.Barkod} · {s.Miktar:#,##0.##} {s.Birim}";
        try
        {
            await using var db = DbBaglanti.Olustur();
            var servis = new StokSorguServisi(db);
            var gozler = await servis.GozDagilimiAsync(s.UrunId);
            var hareketler = await servis.SonHareketlerAsync(s.UrunId);
            if (!ReferenceEquals(_gorunum.GetFocusedRow(), s)) return;   // bu arada başka satıra geçildi

            _gozIzgara.DataSource = gozler.Select(g => new
            {
                Goz = g.GozKodu, Lot = g.LotNo, Skt = g.Skt?.ToString("dd.MM.yyyy") ?? "", g.Miktar
            }).ToList();
            if (gozler.Any(g => g.Skt is not null))
                Arayuz.Sutunlar(_gozGorunum, ("Goz", "Göz", 0), ("Lot", "Lot (parti)", 90), ("Skt", "SKT", 85), ("Miktar", "Kg", 70));
            else   // iplikte son kullanma yok: sütun yer kaplamasın
                Arayuz.Sutunlar(_gozGorunum, ("Goz", "Göz", 0), ("Lot", "Lot (parti)", 90), ("Miktar", "Kg", 70));

            var tz = PanoServisi.TurkiyeSaati();
            _hareketIzgara.DataSource = hareketler.Select(h => new
            {
                Tarih = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(h.Tarih, DateTimeKind.Utc), tz).ToString("dd.MM HH:mm"),
                Tur = TurAdi(h.Tur), h.Miktar
            }).ToList();
            Arayuz.Sutunlar(_hareketGorunum, ("Tarih", "Tarih", 95), ("Tur", "İşlem", 0), ("Miktar", "Kg", 70));
        }
        catch (Exception ex) { _urunBilgi.Text = ex.GetBaseException().Message; }
    }

    private static string TurAdi(HareketTuru t) => t switch
    {
        HareketTuru.Giris => "Giriş", HareketTuru.Cikis => "Çıkış", HareketTuru.Transfer => "Transfer",
        HareketTuru.SayimDuzeltme => "Sayım düzeltme", HareketTuru.Fire => "Fire", _ => "İade"
    };

    private void DisaAktar()
    {
        using var pencere = new SaveFileDialog { Filter = "Excel dosyası|*.xlsx", FileName = $"stok-{DateTime.Now:yyyyMMdd}.xlsx" };
        if (pencere.ShowDialog(FindForm()) != DialogResult.OK) return;
        try { _gorunum.ExportToXlsx(pencere.FileName); }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private sealed class Satir
    {
        public int UrunId { get; init; }
        public string Sku { get; init; } = "";
        public string Barkod { get; init; } = "";
        public string Numara { get; init; } = "";
        public string Harman { get; init; } = "";
        public string Egirme { get; init; } = "";
        public int Bobin { get; init; }
        public string Ozet { get; init; } = "";
        public string Ad { get; init; } = "";
        public string Kategori { get; init; } = "";
        public string Birim { get; init; } = "";
        public decimal Miktar { get; init; }
        public decimal MinStok { get; init; }
        public decimal Deger { get; init; }
        public string Durum { get; init; } = "";
        public Seviye Seviye { get; init; }

        public static Satir Olustur(StokListeSatiri s)
        {
            var (durum, seviye) = s.Durum switch
            {
                StokDurumu.Tukendi => ("Tükendi", Seviye.Kritik),
                StokDurumu.Kritik => ("Kritik", Seviye.Kritik),
                StokDurumu.Azaliyor => ("Azalıyor", Seviye.Dikkat),
                _ => ("Normal", Seviye.Normal)
            };
            return new Satir
            {
                UrunId = s.UrunId, Sku = s.Sku, Barkod = s.Barkod, Ad = s.Ad, Kategori = s.Kategori,
                Birim = s.Birim.ToString(), Miktar = s.Miktar, MinStok = s.MinStok, Deger = s.Deger,
                Durum = durum, Seviye = seviye,
                Numara = s.Iplik?.NumaraMetni ?? "", Harman = s.Iplik?.Harman ?? s.Kategori, Egirme = s.Iplik?.EgirmeAdi ?? "",
                Bobin = s.Iplik?.BobinSayisi(s.Miktar) ?? 0, Ozet = s.Iplik?.Ozet ?? ""
            };
        }
    }
}
