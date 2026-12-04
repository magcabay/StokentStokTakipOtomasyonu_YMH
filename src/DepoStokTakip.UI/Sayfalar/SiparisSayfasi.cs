using DepoStokTakip.Business.Siparisler;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Açık satış siparişleri (acil olan üstte) ve seçili siparişin FEFO toplama listesi.</summary>
public class SiparisSayfasi : Sayfa
{
    private readonly LabelControl _ozet, _secili, _uyari;
    private readonly GridControl _izgara = new(), _planIzgara = new();
    private readonly GridView _gorunum, _planGorunum;
    private readonly SimpleButton _onayla;

    public override string Baslik => "Sipariş ve toplama";

    public SiparisSayfasi()
    {
        _ozet = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_ozet);
        baslik.Controls.Add(Etiket("Sipariş ve toplama", Gorunum.BaslikFont));
        var cubuk = Arayuz.Cubuk(52, Arayuz.Birincil(Arayuz.Dugme("Yeni sipariş", 115, async (_, _) => await YeniAsync())),
            Arayuz.Dugme("Depo öner", 100, async (_, _) => await DepoOnerAsync()),
            Arayuz.Dugme("Dalga toplama", 125, async (_, _) => await DalgaAsync()),
            Arayuz.Dugme("İptal et", 85, async (_, _) => await IptalAsync()),
            Arayuz.Dugme("Yenile", 75, async (_, _) => await YenileAsync()),
            Arayuz.Dugme("Fiş yazdır", 100, (_, _) => FisYazdir()),
            Arayuz.Dugme("Stok ayır", 95, async (_, _) => await RezervasyonAsync(true)),
            Arayuz.Dugme("Ayırmayı kaldır", 125, async (_, _) => await RezervasyonAsync(false)));

        _gorunum = Arayuz.Izgara(_izgara, "Açık satış siparişi yok");
        _gorunum.OptionsSelection.MultiSelect = true;
        _gorunum.OptionsSelection.MultiSelectMode = DevExpress.XtraGrid.Views.Grid.GridMultiSelectMode.CheckBoxRowSelect;
        _gorunum.FocusedRowObjectChanged += async (_, _) => await PlanAsync();
        SatirEylemleri.Bagla(_gorunum, o => SatirMenusu((Satir)o));
        _gorunum.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName != nameof(Satir.Oncelik) || _gorunum.GetRow(e.RowHandle) is not Satir s) return;
            e.Appearance.ForeColor = s.Seviye switch
            {
                SiparisOnceligi.Acil => Gorunum.Kritik, SiparisOnceligi.Yuksek => Gorunum.Dikkat, _ => Gorunum.Pasif
            };
            e.Appearance.Font = new Font(e.Appearance.Font, FontStyle.Bold);
        };

        _planGorunum = Arayuz.Izgara(_planIzgara, "Toplanacak adım yok");
        _secili = Etiket("", Gorunum.BolumBaslikFont);
        _uyari = Etiket("", Gorunum.AltBaslikFont);
        var ust = Arayuz.Panel(DockStyle.Top, 76);
        ust.Controls.Add(_uyari);
        ust.Controls.Add(_secili);
        _onayla = Arayuz.Dugme("Toplamayı onayla ve stoktan düş", 300, async (_, _) => await OnaylaAsync());
        Arayuz.Birincil(_onayla);
        _onayla.Dock = DockStyle.Bottom;
        _onayla.Height = Gorunum.O(42);
        _onayla.Enabled = false;

        var bolme = new SplitContainerControl { Dock = DockStyle.Fill, FixedPanel = SplitFixedPanel.Panel2, SplitterPosition = Gorunum.O(430) };
        bolme.Panel1.Controls.Add(Arayuz.Bolum("Açık siparişler", _izgara));
        bolme.Panel2.Controls.Add(Arayuz.Bolum("Toplama listesi (göz sırasıyla)", _planIzgara));
        bolme.Panel2.Controls.Add(ust);
        bolme.Panel2.Controls.Add(StratejiCubugu());
        bolme.Panel2.Controls.Add(_onayla);

        Controls.Add(bolme);
        Controls.Add(cubuk);
        Controls.Add(baslik);
    }

    private static SatisSiparisServisi Servis(DepoDbContext db) => new(db, new StokHareketServisi(db));

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var satirlar = (await Servis(db).AcikSiparislerAsync()).Select(s => new Satir
            {
                Id = s.Id, No = s.SiparisNo, Musteri = s.Cari?.Unvan ?? "", Seviye = s.Oncelik,
                Oncelik = s.Oncelik switch
                {
                    SiparisOnceligi.Acil => "Acil", SiparisOnceligi.Yuksek => "Yüksek",
                    SiparisOnceligi.Dusuk => "Düşük", _ => "Normal"
                },
                Istenen = s.IstenenTarih?.ToLocalTime().ToString("dd.MM.yyyy") ?? "",
                Kalem = s.Kalemler.Count, Kg = s.Kalemler.Sum(k => k.Miktar)
            }).ToList();
            _ozet.Text = $"{satirlar.Count} açık sipariş";
            _izgara.DataSource = satirlar;
            Arayuz.Sutunlar(_gorunum, (nameof(Satir.No), "Sipariş", 85), (nameof(Satir.Musteri), "Müşteri", 0),
                (nameof(Satir.Oncelik), "Öncelik", 75), (nameof(Satir.Istenen), "İstenen", 90),
                (nameof(Satir.Kg), "Toplam kg", 80));
            _gorunum.Columns[nameof(Satir.No)].VisibleIndex = 1;   // seçim kutusundan hemen sonra
            await PlanAsync();
        }
        catch (Exception ex) { _ozet.Text = "Veriler yüklenemedi: " + ex.GetBaseException().Message; }
    }

    private async Task PlanAsync()
    {
        _onayla.Enabled = false;
        _planIzgara.DataSource = null;
        _uyari.Text = "";
        if (_gorunum.GetFocusedRow() is not Satir s) { _secili.Text = "Sipariş seçin"; return; }
        _secili.Text = $"{s.No} · {s.Musteri}";
        try
        {
            await using var db = DbBaglanti.Olustur();
            var plan = await Servis(db).ToplamaListesiAsync(s.Id);
            if (!ReferenceEquals(_gorunum.GetFocusedRow(), s)) return;
            if (!plan.Basarili) { _uyari.Text = plan.Mesaj; return; }

            _planIzgara.DataSource = plan.Veri!.Adimlar.Select(a => new
            {
                Goz = a.GozKodu, Urun = a.UrunAdi, Lot = a.LotNo, a.Miktar, Ayrim = a.Ayrilmis ? "Ayrıldı" : ""
            }).ToList();
            Arayuz.Sutunlar(_planGorunum, ("Goz", "Göz", 80), ("Urun", "Ürün", 0), ("Lot", "Lot", 70), ("Miktar", "Kg", 55), ("Ayrim", "Rezerv", 60));
            // Boya partisi devamı bilgi notudur: tek satırda özetlenir, gerçek uyarılar (eksik, lot karışımı) tam yazılır
            var devam = plan.Veri.Uyarilar.Count(u => u.Contains("Boya partisi devam"));
            var sorunlar = plan.Veri.Eksikler.Concat(plan.Veri.Uyarilar.Where(u => !u.Contains("Boya partisi devam"))).ToList();
            if (devam > 0) sorunlar.Add($"Boya partisi korunuyor: {devam} üründe müşterinin önceki lotundan toplanıyor.");
            _uyari.Text = string.Join(Environment.NewLine, sorunlar);
            _uyari.Appearance.ForeColor = sorunlar.Count == (devam > 0 ? 1 : 0) ? Gorunum.Normal : Gorunum.Kritik;
            _uyari.ToolTip = string.Join(Environment.NewLine, plan.Veri.Eksikler.Concat(plan.Veri.Uyarilar));
            if (_uyari.Parent is { } ust) ust.Height = Math.Max(Gorunum.O(76), _secili.Height + _uyari.Height + Gorunum.O(10));
            _onayla.Enabled = plan.Veri.Adimlar.Count > 0;
        }
        catch (Exception ex) { _uyari.Text = ex.GetBaseException().Message; }
    }

    private async Task YeniAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var musteri = Giris.Liste((await db.Musteriler.AsNoTracking().Where(m => m.AktifMi).OrderBy(m => m.Unvan).ToListAsync()).Select(m => new Secenek(m.Id, m.Unvan)));
            var oncelik = Giris.Liste(new[] { new Secenek(SiparisOnceligi.Normal, "Normal"), new Secenek(SiparisOnceligi.Yuksek, "Yüksek"), new Secenek(SiparisOnceligi.Acil, "Acil"), new Secenek(SiparisOnceligi.Dusuk, "Düşük") });
            var tarih = new DateEdit { EditValue = DateTime.Today.AddDays(3) };
            var kalemler = new List<Pencere.Kalem>();
            var urunler = (await db.Urunler.AsNoTracking().Where(u => u.AktifMi).OrderBy(u => u.Ad).ToListAsync()).Select(u => new Secenek(u.Id, u.Ad));
            var icerik = Arayuz.Panel(DockStyle.Fill);
            var form = Giris.Form(DockStyle.Top, 560, ("Müşteri", musteri), ("Öncelik", oncelik), ("İstenen teslim tarihi", tarih));
            form.Height = Gorunum.O(180);
            icerik.Controls.Add(Pencere.KalemAlani(urunler, kalemler));
            icerik.Controls.Add(form);
            if (Pencere.Goster(this, "Yeni satış siparişi", 640, 620, icerik, "Siparişi oluştur", () =>
                    Servis(db).OlusturAsync(Giris.Deger<int>(musteri), Giris.Deger<SiparisOnceligi>(oncelik), tarih.EditValue as DateTime?,
                        kalemler.Select(k => (k.UrunId, k.Kg)).ToList())))
                await YenileAsync();
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task IptalAsync()
    {
        if (_gorunum.GetFocusedRow() is not Satir s || !Arayuz.Onay(this, $"{s.No} iptal edilsin mi?")) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = await Servis(db).IptalAsync(s.Id);
            if (!sonuc.Basarili) Arayuz.Hata(this, sonuc.Mesaj);
            await YenileAsync();
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    /// <summary>Seçili siparişi hangi depo karşılayabilir; genel merkez başka depoya aktarabilir.</summary>
    private async Task DepoOnerAsync()
    {
        if (_gorunum.GetFocusedRow() is not Satir s) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var servis = new DepoSecimServisi(db);
            IDepoSecimStratejisi[] stratejiler = [new EnYakinDepo(), new EnBolStoklu()];
            var secim = Giris.Liste(stratejiler.Select(x => new Secenek(x, x.Ad)));
            secim.Dock = DockStyle.Top;
            var izgara = new GridControl { Dock = DockStyle.Fill };
            var v = Arayuz.Izgara(izgara);
            async Task Doldur()
            {
                izgara.DataSource = await servis.AdaylarAsync(s.Id, Giris.Deger<IDepoSecimStratejisi>(secim) ?? stratejiler[0]);
                Arayuz.Sutunlar(v, (nameof(DepoAdayi.Depo), "Depo", 0), (nameof(DepoAdayi.KarsilananKalem), "Karşılanan", 100),
                    (nameof(DepoAdayi.ToplamKalem), "Kalem", 60), (nameof(DepoAdayi.FazlaKg), "Fazla stok kg", 110), (nameof(DepoAdayi.MesafeKm), "Km", 70));
            }
            var icerik = Arayuz.Panel(DockStyle.Fill);
            icerik.Controls.Add(izgara);
            icerik.Controls.Add(secim);
            izgara.Load += async (_, _) => await Doldur();
            secim.SelectedIndexChanged += async (_, _) => await Doldur();
            if (Pencere.Goster(this, $"{s.No} için depo önerisi", 760, 520, icerik, "Bu depoya aktar", async () =>
                    !Oturum.Profil.TumDepolar ? Business.Ortak.Sonuc.Hata("Siparişi başka depoya yalnız genel merkez aktarır.")
                    : v.GetFocusedRow() is DepoAdayi a ? await servis.AtaAsync(s.Id, a.DepoId) : Business.Ortak.Sonuc.Hata("Depo seçin.")))
                await YenileAsync();
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task DalgaAsync()
    {
        var secili = _gorunum.GetSelectedRows().Select(h => _gorunum.GetRow(h)).OfType<Satir>().Select(s => s.Id).ToList();
        if (secili.Count < 2) { Arayuz.Hata(this, "Soldaki kutulardan en az iki sipariş işaretleyin."); return; }
        try
        {
            await using var db = DbBaglanti.Olustur();
            var dalga = await Servis(db).DalgaHazirlaAsync(secili);
            if (!dalga.Basarili) { Arayuz.Hata(this, dalga.Mesaj); return; }
            var izgara = new GridControl();
            var v = Arayuz.Izgara(izgara);
            izgara.DataSource = dalga.Veri;
            izgara.Load += (_, _) => Arayuz.Sutunlar(v, (nameof(DalgaSatiri.Goz), "Göz", 100), (nameof(DalgaSatiri.Urun), "İplik", 0),
                (nameof(DalgaSatiri.Lot), "Lot", 90), (nameof(DalgaSatiri.Kg), "Kg", 80), (nameof(DalgaSatiri.Siparis), "Sipariş", 90));
            var onaylandi = Pencere.Goster(this, $"Dalga toplama · {secili.Count} sipariş (stok ayrıldı)", 860, 560, izgara, "Dalgayı onayla",
                () => Servis(db).DalgaOnaylaAsync(secili, Oturum.Kullanici?.Id),
                Arayuz.Dugme("Dalga listesi yazdır", 170, (_, _) => Baski.Onizle(this, izgara, "Dalga toplama listesi", $"{secili.Count} sipariş", imza: true)));
            if (!onaylandi && Arayuz.Onay(this, "Dalga onaylanmadı. Siparişler için ayrılan stok serbest bırakılsın mı?"))
                foreach (var id in secili) await new RezervasyonServisi(db).BirakAsync(id);
            await YenileAsync();
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    /// <summary>Sipariş satırına sağ tık: tek siparişe ve işaretli siparişlere (toplu) hızlı eylemler.</summary>
    private IEnumerable<SatirEylemi> SatirMenusu(Satir s)
    {
        var isaretli = _gorunum.GetSelectedRows().Select(h => _gorunum.GetRow(h)).OfType<Satir>().ToList();
        yield return new("Toplamayı onayla ve stoktan düş", OnaylaAsync, Etkin: _onayla.Enabled);
        yield return new("Stok ayır", () => RezervasyonAsync(true));
        yield return new("Ayırmayı kaldır", () => RezervasyonAsync(false));
        yield return new("Lot stratejilerini karşılaştır", KarsilastirAsync);
        if (isaretli.Count > 1)
        {
            yield return new($"İşaretli {isaretli.Count} siparişe stok ayır", () => TopluAyirAsync(isaretli), Ayrac: true);
            yield return new($"İşaretli {isaretli.Count} siparişle dalga toplama", DalgaAsync);
        }
        yield return new("Değişiklik geçmişi", () => GecmisGorunumu.GosterAsync(this, s.No, s.Id, nameof(SatisSiparisi)), Ayrac: true);
        yield return new("Siparişi iptal et", IptalAsync);
    }

    private async Task TopluAyirAsync(List<Satir> siparisler)
    {
        var sonuclar = new List<string>();
        await using var db = DbBaglanti.Olustur();
        foreach (var s in siparisler)
        {
            var sonuc = await new RezervasyonServisi(db).AyirAsync(s.Id);
            sonuclar.Add($"{s.No}: {sonuc.Mesaj}");
        }
        XtraMessageBox.Show(FindForm(), string.Join(Environment.NewLine, sonuclar), "Toplu stok ayırma");
        await PlanAsync();
    }

    /// <summary>Lot seçim stratejisi (FEFO, FIFO...) seçici ve aynı siparişte stratejileri karşılaştırma düğmesi.</summary>
    private Control StratejiCubugu()
    {
        var secici = Giris.Liste(LotSecimStratejisi.Tumu.Select(s => new Secenek(s, $"Lot seçimi: {s.Ad}")));
        secici.Width = Gorunum.O(210);
        Giris.Sec(secici, LotSecimStratejisi.Secili);
        secici.ToolTip = LotSecimStratejisi.Secili.Aciklama;
        secici.EditValueChanged += async (_, _) =>
        {
            if (Giris.Deger<LotSecimStratejisi>(secici) is not { } s || ReferenceEquals(s, LotSecimStratejisi.Secili)) return;
            LotSecimStratejisi.Secili = s;
            secici.ToolTip = s.Aciklama;
            await PlanAsync();
        };
        var cubuk = Arayuz.Cubuk(46, secici, Arayuz.Dugme("Stratejileri karşılaştır", 180, async (_, _) =>
        {
            await KarsilastirAsync();
            Giris.Sec(secici, LotSecimStratejisi.Secili);
        }));
        cubuk.Dock = DockStyle.Top;
        return cubuk;
    }

    private async Task KarsilastirAsync()
    {
        if (_gorunum.GetFocusedRow() is not Satir s) { Arayuz.Hata(this, "Önce bir sipariş seçin."); return; }
        try
        {
            await using var db = DbBaglanti.Olustur();
            var liste = await Servis(db).StratejileriKarsilastirAsync(s.Id);
            var izgara = new GridControl();
            var v = Arayuz.Izgara(izgara);
            izgara.DataSource = liste;
            izgara.Load += (_, _) =>
            {
                Arayuz.Sutunlar(v, (nameof(StratejiKarsilastirmasi.Strateji), "Strateji", 120), (nameof(StratejiKarsilastirmasi.GozSayisi), "Göz", 50),
                    (nameof(StratejiKarsilastirmasi.LotSayisi), "Lot", 45), (nameof(StratejiKarsilastirmasi.UzaklikM), "Uzaklık (m)", 85),
                    (nameof(StratejiKarsilastirmasi.Lotlar), "Seçilen lotlar", 150), (nameof(StratejiKarsilastirmasi.Aciklama), "Ne yapar", 0));
                v.OptionsView.RowAutoHeight = true;
                v.FocusedRowHandle = liste.FindIndex(x => x.Strateji == LotSecimStratejisi.Secili.Ad);
            };
            var bilgi = new LabelControl { Dock = DockStyle.Bottom, AutoSizeMode = LabelAutoSizeMode.Vertical, Padding = new Padding(0, Gorunum.O(8), 0, 0) };
            bilgi.Appearance.ForeColor = Gorunum.Ikincil;
            v.FocusedRowObjectChanged += (_, _) => bilgi.Text = (v.GetFocusedRow() as StratejiKarsilastirmasi)?.Not is { Length: > 0 } n ? n : "Uyarı yok: tek lottan toplanır.";
            var icerik = Arayuz.Panel(DockStyle.Fill);
            icerik.Controls.Add(izgara);
            icerik.Controls.Add(bilgi);
            izgara.Dock = DockStyle.Fill;
            Pencere.Goster(this, $"Lot seçim stratejileri · {s.No}", 900, 380, icerik, "Seçili stratejiyi kullan", () =>
            {
                if (v.GetFocusedRow() is StratejiKarsilastirmasi k) LotSecimStratejisi.Secili = LotSecimStratejisi.Bul(k.Strateji);
                return Task.FromResult(Business.Ortak.Sonuc.Tamam());
            });
            await PlanAsync();
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task RezervasyonAsync(bool ayir)
    {
        if (_gorunum.GetFocusedRow() is not Satir s) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var servis = new RezervasyonServisi(db);
            var sonuc = ayir ? await servis.AyirAsync(s.Id) : await servis.BirakAsync(s.Id);
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
            await PlanAsync();
            _uyari.Text = sonuc.Mesaj;
            _uyari.Appearance.ForeColor = Gorunum.Normal;
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private void FisYazdir()
    {
        if (_planGorunum.RowCount == 0) { Arayuz.Hata(this, "Yazdırılacak toplama listesi yok."); return; }
        Baski.Onizle(this, _planIzgara, "Toplama fişi", _secili.Text, imza: true);
    }

    private async Task OnaylaAsync()
    {
        if (_gorunum.GetFocusedRow() is not Satir s) return;
        if (!Arayuz.Onay(this, $"{s.No} için listedeki ürünler stoktan düşülsün mü?{Environment.NewLine}{_uyari.Text}")) return;
        _onayla.Enabled = false;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = await Servis(db).ToplamayiOnaylaAsync(s.Id, Oturum.Kullanici?.Id);
            if (sonuc.Basarili) XtraMessageBox.Show(FindForm(), sonuc.Mesaj, "Tamam");
            else Arayuz.Hata(this, sonuc.Mesaj);
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
        await YenileAsync();
    }

    private sealed class Satir
    {
        public int Id { get; init; }
        public string No { get; init; } = "";
        public string Musteri { get; init; } = "";
        public string Oncelik { get; init; } = "";
        public string Istenen { get; init; } = "";
        public int Kalem { get; init; }
        public decimal Kg { get; init; }
        public SiparisOnceligi Seviye { get; init; }
    }
}
