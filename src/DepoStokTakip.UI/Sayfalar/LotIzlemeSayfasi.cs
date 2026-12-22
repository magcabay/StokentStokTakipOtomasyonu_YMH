using DepoStokTakip.Business.Kalite;
using DepoStokTakip.Business.Pano;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>
/// Lot izleme ve geri çağırma: lotun kimden geldiği, nerelerden geçtiği, şimdi nerede olduğu ve kime gittiği.
/// Şüpheli lot buradan karantinaya alınır, gittiği müşterilerin listesi yazdırılır.
/// </summary>
public class LotIzlemeSayfasi : Sayfa
{
    private readonly GridControl _lotIzgara = new(), _adimIzgara = new(), _yerIzgara = new(), _musteriIzgara = new();
    private readonly GridView _lot, _adim, _yer, _musteri;
    private readonly LabelControl _durum, _kunyeBaslik, _kunyeAlt;
    private readonly SimpleButton _karantina;
    private LotKunyesi? _kunye;
    private int _istek;

    public override string Baslik => "Lot izleme";
    protected override GridView AnaGorunum() => _lot;

    public LotIzlemeSayfasi()
    {
        _durum = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_durum);
        baslik.Controls.Add(Etiket("Lot izleme ve geri çağırma", Gorunum.BaslikFont));

        _lot = Arayuz.Izgara(_lotIzgara, "Depoda lotlu stok yok");
        _lot.OptionsView.ShowAutoFilterRow = true;
        Arayuz.Rozet(_lot, nameof(LotSatiri.Durum), s => s is not LotSatiri l ? null
            : l.Kaynak.KarantinaKg >= l.Kaynak.Kg ? Seviye.Kritik : l.Kaynak.KarantinaKg > 0 ? Seviye.Dikkat : Seviye.Normal);
        _lot.FocusedRowObjectChanged += async (_, _) => await KunyeAsync();
        _adim = Arayuz.Izgara(_adimIzgara, "Lot seçin");
        Arayuz.Rozet(_adim, nameof(AdimSatiri.Islem), s => (s as AdimSatiri)?.Tur switch
        {
            HareketTuru.Giris or HareketTuru.DepoKabul => Seviye.Normal, HareketTuru.Cikis or HareketTuru.DepoSevk => Seviye.Yolda,
            HareketTuru.Iade or HareketTuru.Fire or HareketTuru.TedarikciIade => Seviye.Kritik, null => null, _ => Seviye.Pasif
        });
        _yer = Arayuz.Izgara(_yerIzgara, "Bu lot depoda kalmamış");
        _yer.DoubleClick += (_, _) => { if (_yer.GetFocusedRow() is YerSatiri y) SayfayaGit("depo3b", "bul:" + y.Goz); };
        _musteri = Arayuz.Izgara(_musteriIzgara, "Henüz müşteriye gitmemiş");

        _karantina = Arayuz.Birincil(Arayuz.Dugme("Lotu karantinaya al", 180, async (_, _) => await KarantinaAsync()));
        // Mal hareket ettiren karar: kalite birimi, birim şefi ve üstü verir
        _karantina.Visible = Oturum.Kullanici is { } k && (k.Rol != KullaniciRolu.Operator || k.Birim == Birim.KaliteSayim);
        var cubuk = Arayuz.Cubuk(52, _karantina,
            Arayuz.Dugme("3D'de göster", 120, (_, _) => { if (_lot.GetFocusedRow() is LotSatiri l) SayfayaGit("depo3b", "bul:" + l.Lot); }),
            Arayuz.Dugme("Geri çağırma listesi", 170, (_, _) => Yazdir(_musteriIzgara, "Geri çağırma: lotun gittiği müşteriler")),
            Arayuz.Dugme("Lot künyesi yazdır", 160, (_, _) => Yazdir(_adimIzgara, "Lot künyesi")));

        _kunyeBaslik = Etiket("", Gorunum.BolumBaslikFont);
        _kunyeAlt = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var ust = Arayuz.Panel(DockStyle.Top, 54);
        ust.Controls.Add(_kunyeAlt);
        ust.Controls.Add(_kunyeBaslik);
        var ikili = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = Gorunum.O(210), ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
        ikili.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        ikili.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        ikili.Controls.Add(Arayuz.Bolum("Şimdi nerede", _yerIzgara), 0, 0);
        ikili.Controls.Add(Arayuz.Bolum("Kime gitti", _musteriIzgara), 1, 0);

        var bolme = new SplitContainerControl { Dock = DockStyle.Fill, FixedPanel = SplitFixedPanel.Panel1, SplitterPosition = Gorunum.O(520) };
        bolme.Panel1.Controls.Add(Arayuz.Bolum("Depodaki lotlar", _lotIzgara));
        bolme.Panel2.Controls.Add(Arayuz.Bolum("Lotun geçmişi", _adimIzgara));
        bolme.Panel2.Controls.Add(ikili);
        bolme.Panel2.Controls.Add(ust);
        bolme.Panel2.Padding = new Padding(Gorunum.O(10), 0, 0, 0);
        Controls.Add(bolme);
        Controls.Add(cubuk);
        Controls.Add(baslik);
    }

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var lotlar = (await new LotIzlemeServisi(db).LotlarAsync()).Select(l => new LotSatiri(l)).ToList();
            var secili = (_lot.GetFocusedRow() as LotSatiri)?.Kaynak;
            _lotIzgara.DataSource = lotlar;
            Arayuz.Sutunlar(_lot, (nameof(LotSatiri.Lot), "Lot", 90), (nameof(LotSatiri.Iplik), "İplik", 0), (nameof(LotSatiri.Kg), "Kg", 70),
                (nameof(LotSatiri.Yas), "Yaş (gün)", 75), (nameof(LotSatiri.Durum), "Durum", 110));
            if (secili is not null && lotlar.FindIndex(l => l.Kaynak.UrunId == secili.UrunId && l.Lot == secili.LotNo) is >= 0 and var i)
                _lot.FocusedRowHandle = _lot.GetRowHandle(i);
            _durum.Text = $"{lotlar.Count} lot · {lotlar.Count(l => l.Kaynak.KarantinaKg > 0)} lotun karantinada malı var";
            await KunyeAsync();
        }
        catch (Exception ex) { _durum.Text = "Veriler yüklenemedi: " + ex.GetBaseException().Message; }
    }

    private async Task KunyeAsync()
    {
        var istek = ++_istek;
        if (_lot.GetFocusedRow() is not LotSatiri l)
        {
            _kunye = null;
            _kunyeBaslik.Text = "Lot seçin"; _kunyeAlt.Text = "";
            _adimIzgara.DataSource = _yerIzgara.DataSource = _musteriIzgara.DataSource = null;
            _karantina.Enabled = false;
            return;
        }
        try
        {
            await using var db = DbBaglanti.Olustur();
            var k = await new LotIzlemeServisi(db).KunyeAsync(l.Kaynak.UrunId, l.Lot);
            // Kullanıcı bu arada başka lota geçtiyse eski cevap ekrana yazılmaz
            if (istek != _istek || k is null || IsDisposed) return;
            _kunye = k;
            _kunyeBaslik.Text = $"{l.Lot} · {l.Iplik}";
            _kunyeAlt.Text = $"{(k.Tedarikci.Length > 0 ? k.Tedarikci : "tedarikçi kaydı yok")}{(k.IlkGiris is { } t ? $" · ilk giriş {Yerel(t):dd.MM.yyyy}" : "")} · serbest {k.Analiz.Serbest:#,##0.##} kg · karantina {k.Analiz.Karantinada:#,##0.##} kg · sevk {k.Analiz.SevkEdilen:#,##0.##} kg";
            _karantina.Enabled = k.Analiz.Serbest > 0;
            _adimIzgara.DataSource = k.Adimlar.Select(a => new AdimSatiri(a)).ToList();
            Arayuz.Sutunlar(_adim, (nameof(AdimSatiri.Tarih), "Tarih", 110), (nameof(AdimSatiri.Islem), "İşlem", 120), (nameof(AdimSatiri.Yer), "Göz", 150),
                (nameof(AdimSatiri.Kg), "Kg", 65), (nameof(AdimSatiri.Taraf), "Firma", 0), (nameof(AdimSatiri.Belge), "Belge", 120));
            _yerIzgara.DataSource = k.Analiz.Yerler.Select(y => new YerSatiri(y.GozKodu, y.Miktar, y.Karantinada ? "Karantina" : "Serbest")).ToList();
            Arayuz.Sutunlar(_yer, (nameof(YerSatiri.Goz), "Göz", 0), (nameof(YerSatiri.Kg), "Kg", 70), (nameof(YerSatiri.Durum), "Durum", 85));
            _musteriIzgara.DataSource = k.Analiz.Sevkler.Select(s => new MusteriSatiri(s.Musteri, s.Miktar, Yerel(s.SonTarih).ToString("dd.MM.yyyy"))).ToList();
            Arayuz.Sutunlar(_musteri, (nameof(MusteriSatiri.Musteri), "Müşteri", 0), (nameof(MusteriSatiri.Kg), "Kg", 70), (nameof(MusteriSatiri.SonSevk), "Son sevk", 90));
        }
        catch (Exception ex) { if (istek == _istek) _kunyeAlt.Text = "Künye okunamadı: " + ex.GetBaseException().Message; }
    }

    private async Task KarantinaAsync()
    {
        if (_kunye is not { } k) return;
        var neden = Giris.Metin("örn. müşteri abraj bildirdi");
        await using var db = DbBaglanti.Olustur();
        if (Pencere.Goster(this, $"Karantina · {k.Analiz.LotNo}", 460, 180, Giris.Form(DockStyle.Fill, 420, ($"{k.Analiz.Serbest:#,##0.##} kg iade bölgesine taşınacak. Neden?", neden)), "Karantinaya al",
                async () => string.IsNullOrWhiteSpace(neden.Text) ? Business.Ortak.Sonuc.Hata("Nedeni yazın; işlem kaydında görünecek.")
                    : await new KaliteServisi(db, new StokHareketServisi(db)).KarantinayaAlAsync(k.Analiz.UrunId, k.Analiz.LotNo, Oturum.Kullanici?.Id, neden.Text.Trim())))
            await YenileAsync();
    }

    private void Yazdir(GridControl izgara, string baslik)
    {
        if (_kunye is { } k) Baski.Onizle(this, izgara, $"{baslik} · {k.Analiz.LotNo}", $"{k.Analiz.UrunAdi} · {_kunyeAlt.Text}");
    }

    private static DateTime Yerel(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), PanoServisi.TurkiyeSaati());

    private sealed record YerSatiri(string Goz, decimal Kg, string Durum);
    private sealed record MusteriSatiri(string Musteri, decimal Kg, string SonSevk);

    private sealed class LotSatiri(LotOzeti l)
    {
        public LotOzeti Kaynak { get; } = l;
        public string Lot => Kaynak.LotNo;
        public string Iplik => Kaynak.Urun;
        public decimal Kg => Kaynak.Kg;
        public int? Yas => Kaynak.YasGun;
        public string Durum => Kaynak.KarantinaKg <= 0 ? "Serbest" : Kaynak.KarantinaKg >= Kaynak.Kg ? "Karantina" : "Kısmen";
    }

    private sealed class AdimSatiri(LotAdimi a)
    {
        public HareketTuru Tur { get; } = a.Tur;
        public string Tarih { get; } = Yerel(a.Tarih).ToString("dd.MM.yyyy HH:mm");
        public string Islem { get; } = a.Tur switch
        {
            HareketTuru.Giris => "Mal kabul", HareketTuru.Cikis => "Sevk", HareketTuru.Transfer => "Göz değişimi", HareketTuru.Iade => "Müşteri iadesi",
            HareketTuru.Fire => "Fire", HareketTuru.SayimDuzeltme => "Sayım farkı", HareketTuru.TedarikciIade => "Tedarikçiye iade",
            HareketTuru.DepoSevk => "Depoya sevk", HareketTuru.DepoKabul => "Depodan kabul", _ => a.Tur.ToString()
        };
        public string Yer { get; } = a.Yer;
        public decimal Kg { get; } = a.Kg;
        public string Taraf { get; } = a.Taraf;
        public string Belge { get; } = a.Belge;
    }
}
