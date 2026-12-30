using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Siparisler;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>
/// Satın alma: stok tahmininden gelen öneriler ve tedarikçi siparişleri. Seçili siparişte sırada ne varsa
/// tek düğmede yazar; mal kabul yapıldıkça sipariş kendiliğinden kapanır.
/// </summary>
public class SatinAlmaSayfasi : Sayfa
{
    private readonly GridControl _oneriIzgara = new(), _siparisIzgara = new(), _kalemIzgara = new();
    private readonly GridView _oneri, _siparis, _kalem;
    private readonly XtraTabControl _sekmeler = new() { Dock = DockStyle.Fill };
    private readonly LabelControl _durum;
    private readonly SimpleButton _adim, _iptal;

    public override string Baslik => "Satın alma";
    protected override GridView AnaGorunum() => _siparis;

    public SatinAlmaSayfasi()
    {
        _durum = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_durum);
        baslik.Controls.Add(Etiket(Baslik, Gorunum.BaslikFont));

        _oneri = Arayuz.Izgara(_oneriIzgara, "Şu an sipariş verilmesi gereken iplik yok");
        _oneri.OptionsSelection.MultiSelect = true;
        _oneri.OptionsSelection.MultiSelectMode = GridMultiSelectMode.CheckBoxRowSelect;
        Arayuz.Rozet(_oneri, nameof(OneriSatiri.Kalan), s => (s as OneriSatiri)?.Kaynak.KalanGun switch { null => Seviye.Pasif, <= 3 => Seviye.Kritik, <= 10 => Seviye.Dikkat, _ => Seviye.Normal });
        Sekme("Öneriler", Arayuz.Bolum("Yoldaki mal ve açık siparişler düşülmüş ihtiyaç", _oneriIzgara),
            Arayuz.Cubuk(52, Arayuz.Birincil(Arayuz.Dugme("Seçilenlerden sipariş aç", 220, async (_, _) => await OneridenAsync())),
                Arayuz.Dugme("Tümünü seç", 110, (_, _) => _oneri!.SelectAll()),
                Arayuz.Dugme("Stok tahminini aç", 150, (_, _) => SayfayaGit("tahmin"))));

        _siparis = Arayuz.Izgara(_siparisIzgara, "Henüz satın alma siparişi yok");
        Arayuz.Rozet(_siparis, nameof(SiparisSatiri.Durum), s => (s as SiparisSatiri)?.Kaynak.Durum switch
        {
            SiparisDurumu.Tamamlandi => Seviye.Normal, SiparisDurumu.Onaylandi => Seviye.Yolda,
            SiparisDurumu.KismenKarsilandi => Seviye.Dikkat, _ => Seviye.Pasif
        });
        _siparis.FocusedRowObjectChanged += (_, _) => Detay();
        SatirEylemleri.Bagla(_siparis, o => o is SiparisSatiri s
            ?
            [
                new SatirEylemi(AdimAdi(s), () => AdimAsync(s), Etkin: AdimVar(s)),
                new SatirEylemi("İptal et", () => IptalAsync(s), Etkin: IptalOlur(s)),
                new SatirEylemi("Sipariş formunu yazdır", () => { Yazdir(); return Task.CompletedTask; }, Ayrac: true),
                new SatirEylemi("Değişiklik geçmişi", () => GecmisGorunumu.GosterAsync(this, s.Kaynak))
            ] : []);
        _kalem = Arayuz.Izgara(_kalemIzgara, "Sipariş seçin");
        _adim = Arayuz.Birincil(Arayuz.Dugme("Sıradaki adım", 220, async (_, _) => { if (_siparis!.GetFocusedRow() is SiparisSatiri s) await AdimAsync(s); }));
        _iptal = Arayuz.Dugme("İptal et", 100, async (_, _) => { if (_siparis!.GetFocusedRow() is SiparisSatiri s) await IptalAsync(s); });
        var bolme = new SplitContainerControl { Dock = DockStyle.Fill, FixedPanel = SplitFixedPanel.Panel2, SplitterPosition = Gorunum.O(430) };
        bolme.Panel1.Controls.Add(Arayuz.Bolum("Tedarikçi siparişleri", _siparisIzgara));
        bolme.Panel2.Controls.Add(Arayuz.Bolum("Sipariş kalemleri", _kalemIzgara));
        Sekme("Siparişler", bolme, Arayuz.Cubuk(52, Arayuz.Birincil(Arayuz.Dugme("Yeni sipariş", 130, async (_, _) => await YeniAsync())),
            _adim, _iptal, Arayuz.Dugme("Yazdır", 90, (_, _) => Yazdir())));

        Controls.Add(SekmeSeridi.Kapla(_sekmeler));
        Controls.Add(baslik);
    }

    private void Sekme(string ad, params Control[] icerik)
    {
        var s = _sekmeler.TabPages.Add(ad);
        s.Padding = new Padding(Gorunum.O(8));
        s.Controls.AddRange(icerik);
    }

    public override void SuzgecUygula(string suzgec)
    {
        _sekmeler.SelectedTabPageIndex = suzgec == "oneri" ? 0 : 1;
        base.SuzgecUygula(suzgec);
    }

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var servis = new SatinAlmaServisi(db);
            var oneriler = (await servis.OnerilerAsync()).Select(o => new OneriSatiri(o)).ToList();
            _oneriIzgara.DataSource = oneriler;
            Arayuz.Sutunlar(_oneri, (nameof(OneriSatiri.Urun), "İplik", 0), (nameof(OneriSatiri.Stok), "Stok kg", 75), (nameof(OneriSatiri.Kalan), "Kalan süre", 105),
                (nameof(OneriSatiri.Yoldaki), "Yolda", 70), (nameof(OneriSatiri.Acik), "Siparişte", 75), (nameof(OneriSatiri.Miktar), "Öneri kg", 80),
                (nameof(OneriSatiri.Tedarikci), "Son tedarikçi", 190), (nameof(OneriSatiri.Tasima), "Taşıma", 115));

            var yolda = await db.Sevkiyatlar.AsNoTracking().Where(s => s.AsnNo != null && s.Yon == SevkiyatYonu.Gelen
                && s.Durum != SevkiyatDurumu.Iptal && s.Durum != SevkiyatDurumu.Tamamlandi).Select(s => s.AsnNo!).ToListAsync();
            var siparisler = (await servis.ListeAsync()).Select(s => new SiparisSatiri(s, yolda.Contains(s.SiparisNo))).ToList();
            var secili = (_siparis.GetFocusedRow() as SiparisSatiri)?.No;
            _siparisIzgara.DataSource = siparisler;
            Arayuz.Sutunlar(_siparis, (nameof(SiparisSatiri.No), "Sipariş", 135), (nameof(SiparisSatiri.Tarih), "Tarih", 85), (nameof(SiparisSatiri.Tedarikci), "Tedarikçi", 0),
                (nameof(SiparisSatiri.Kg), "Kg", 75), (nameof(SiparisSatiri.Gelen), "Gelen kg", 75), (nameof(SiparisSatiri.Durum), "Durum", 130));
            if (siparisler.FindIndex(s => s.No == secili) is >= 0 and var i) _siparis.FocusedRowHandle = _siparis.GetRowHandle(i);
            _durum.Text = $"{oneriler.Count} iplik için alım önerisi · {siparisler.Count(s => s.Acik)} açık sipariş · {siparisler.Count(s => s.Yolda)} sipariş yolda";
            Detay();
        }
        catch (Exception ex) { _durum.Text = "Veriler yüklenemedi: " + ex.GetBaseException().Message; }
    }

    private void Detay()
    {
        var s = _siparis.GetFocusedRow() as SiparisSatiri;
        _kalemIzgara.DataSource = s?.Kaynak.Kalemler.Select(k => new KalemSatiri(k.Urun?.Ad ?? "", k.Miktar, k.KarsilananMiktar, Math.Max(0, k.KalanMiktar))).ToList();
        Arayuz.Sutunlar(_kalem, (nameof(KalemSatiri.Iplik), "İplik", 0), (nameof(KalemSatiri.Kg), "Kg", 70), (nameof(KalemSatiri.Gelen), "Gelen", 70), (nameof(KalemSatiri.Kalan), "Kalan", 70));
        _adim.Text = s is null ? "Sıradaki adım" : AdimAdi(s);
        _adim.Enabled = s is not null && AdimVar(s);
        _iptal.Enabled = s is not null && IptalOlur(s);
    }

    // ---- Siparişin sıradaki adımı ----
    private static bool AdimVar(SiparisSatiri s) => s.Yolda || s.Kaynak.Durum is SiparisDurumu.Taslak or SiparisDurumu.Onaylandi or SiparisDurumu.KismenKarsilandi;
    private static bool IptalOlur(SiparisSatiri s) => !s.Yolda && s.Kaynak.Durum is SiparisDurumu.Taslak or SiparisDurumu.Onaylandi && !s.Yolda;

    private static string AdimAdi(SiparisSatiri s) => s switch
    {
        { Yolda: true } => "Mal kabule git",
        { Kaynak.Durum: SiparisDurumu.Taslak } => "Siparişi onayla",
        { Kaynak.Durum: SiparisDurumu.Onaylandi } => "Mal yola çıktı",
        { Kaynak.Durum: SiparisDurumu.KismenKarsilandi } => "Kalan mal yola çıktı",
        _ => "Yapılacak adım yok"
    };

    private async Task AdimAsync(SiparisSatiri s)
    {
        if (s.Yolda) SayfayaGit("giris");
        else if (s.Kaynak.Durum == SiparisDurumu.Taslak)
        {
            if (Arayuz.Onay(this, $"{s.No} onaylansın mı?\n\n{s.Tedarikci} · {s.Kg:#,##0.##} kg")) await CalistirAsync(x => x.OnaylaAsync(s.Kaynak.Id));
        }
        else await YolaCikarAsync(s);
    }

    private async Task IptalAsync(SiparisSatiri s)
    {
        if (Arayuz.Onay(this, $"{s.No} iptal edilsin mi?")) await CalistirAsync(x => x.IptalAsync(s.Kaynak.Id));
    }

    private async Task YolaCikarAsync(SiparisSatiri s)
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var arac = Giris.Liste((await db.TasimaAraclari.AsNoTracking().Where(a => a.AktifMi).ToListAsync()).Select(a => new Secenek(a.Id, $"{a.Tanim} · {a.TasiyiciFirma}")));
            var km = Giris.Sayi(40_000); km.Value = 500;
            var cikis = new DateEdit { EditValue = DateTime.Now };
            cikis.Properties.MaskSettings.Set("mask", "g");
            if (Pencere.Goster(this, $"Tedarikçi sevkiyatı · {s.No}", 480, 300,
                    Giris.Form(DockStyle.Fill, 440, ("Araç", arac), ("Mesafe (km)", km), ("Çıkış zamanı", cikis)), "Gelen sevkiyatı aç",
                    () => new SatinAlmaServisi(db).SevkiyatOlusturAsync(s.Kaynak.Id, Giris.Deger<int>(arac), km.Value, (DateTime)cikis.EditValue)))
                await YenileAsync();
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task YeniAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var tedarikci = Giris.Liste((await db.Tedarikciler.AsNoTracking().Where(t => t.AktifMi).OrderBy(t => t.Unvan).ToListAsync()).Select(t => new Secenek(t.Id, t.Unvan)));
            var tarih = new DateEdit { EditValue = DateTime.Today.AddDays(14) };
            var not = Giris.Metin("isteğe bağlı");
            var kalemler = new List<Pencere.Kalem>();
            var urunler = (await db.Urunler.AsNoTracking().Where(u => u.AktifMi).OrderBy(u => u.Ad).ToListAsync()).Select(u => new Secenek(u.Id, u.Ad));
            var kalemAlani = Pencere.KalemAlani(urunler, kalemler);
            kalemAlani.Dock = DockStyle.Fill;
            var icerik = Arayuz.Panel(DockStyle.Fill);
            icerik.Controls.Add(kalemAlani);
            icerik.Controls.Add(Giris.Form(DockStyle.Left, 320, ("Tedarikçi", tedarikci), ("İstenen teslim tarihi", tarih), ("Not", not)));
            if (!Pencere.Goster(this, "Yeni satın alma siparişi", 960, 500, icerik, "Siparişi kaydet", async () => await new SatinAlmaServisi(db).OlusturAsync(
                    Giris.Deger<int>(tedarikci), kalemler.Select(k => (k.UrunId, k.Kg)).ToList(), tarih.EditValue as DateTime?, not.Text))) return;
            _sekmeler.SelectedTabPageIndex = 1;
            await YenileAsync();
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task OneridenAsync()
    {
        var secilen = _oneri.GetSelectedRows().Select(_oneri.GetRow).OfType<OneriSatiri>().Select(s => s.Kaynak).ToList();
        if (secilen.Count == 0) { Arayuz.Hata(this, "Önce listeden iplik işaretleyin."); return; }
        if (!Arayuz.Onay(this, $"{secilen.Count} iplik için {secilen.Sum(o => o.Miktar):#,##0} kg taslak sipariş açılsın mı?\n\nHer tedarikçiye ayrı sipariş hazırlanır.")) return;
        if (await CalistirAsync(s => s.OnerilerdenOlusturAsync(secilen))) _sekmeler.SelectedTabPageIndex = 1;
    }

    private void Yazdir()
    {
        if (_siparis.GetFocusedRow() is SiparisSatiri s)
            Baski.Onizle(this, _kalemIzgara, $"Satın alma siparişi · {s.No}", $"{s.Tedarikci} · {s.Tarih}" +
                (s.Kaynak.IstenenTarih is { } t ? $" · istenen teslim {t.ToLocalTime():dd.MM.yyyy}" : ""), imza: true);
    }

    private async Task<bool> CalistirAsync(Func<SatinAlmaServisi, Task<Sonuc>> islem)
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = await islem(new SatinAlmaServisi(db));
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return false; }
            await YenileAsync();
            _durum.Text = "✔ " + sonuc.Mesaj;
            return true;
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); return false; }
    }

    private sealed record KalemSatiri(string Iplik, decimal Kg, decimal Gelen, decimal Kalan);

    private sealed class OneriSatiri(SatinAlmaOnerisi o)
    {
        public SatinAlmaOnerisi Kaynak { get; } = o;
        public string Urun => Kaynak.Urun;
        public decimal Stok => Kaynak.Stok;
        public string Kalan => Kaynak.KalanGun is { } g ? $"{g} gün" : "min. altında";
        public decimal Yoldaki => Kaynak.Yoldaki;
        public decimal Acik => Kaynak.Acik;
        public decimal Miktar => Kaynak.Miktar;
        public string Tedarikci => Kaynak.Tedarikci;
        public string Tasima => Kaynak.Tasima;
    }

    private sealed class SiparisSatiri(SatinAlmaSiparisi s, bool yolda)
    {
        public SatinAlmaSiparisi Kaynak { get; } = s;
        public bool Yolda { get; } = yolda;
        public bool Acik => Kaynak.Durum is SiparisDurumu.Taslak or SiparisDurumu.Onaylandi or SiparisDurumu.KismenKarsilandi;
        public string No => Kaynak.SiparisNo;
        public string Tarih => Kaynak.OlusturmaTarihi.ToLocalTime().ToString("dd.MM.yyyy");
        public string Tedarikci => Kaynak.Cari?.Unvan ?? "";
        public decimal Kg => Kaynak.Kalemler.Sum(k => k.Miktar);
        public decimal Gelen => Kaynak.Kalemler.Sum(k => k.KarsilananMiktar);
        public string Durum => Kaynak.Durum switch
        {
            SiparisDurumu.Taslak => "Taslak", SiparisDurumu.Iptal => "İptal", SiparisDurumu.Tamamlandi => "Tamamlandı",
            _ when Yolda => "Yolda",
            SiparisDurumu.Onaylandi => "Onaylandı", _ => "Kısmen geldi"
        };
    }
}
