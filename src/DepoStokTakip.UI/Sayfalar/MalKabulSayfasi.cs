using DepoStokTakip.Business.Siparisler;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Urunler;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Barkod okut → miktar gir → Enter. İstenirse sevkiyata (ASN) bağlanır; göz önerisini sistem yapar.</summary>
public class MalKabulSayfasi : Sayfa
{
    private readonly ComboBoxEdit _sevkiyat = Giris.Liste(), _tedarikci = Giris.Liste(), _crossDock = Giris.Liste();
    private readonly TextEdit _barkod = Giris.Metin("Barkod veya kod + Enter");
    private readonly SpinEdit _miktar = Giris.Sayi(), _hasarli = Giris.Sayi(), _nem = Giris.Sayi(40);
    private readonly LabelControl _kondisyon = new();
    private readonly TextEdit _lot = Giris.Metin();
    private readonly DateEdit _skt = new();
    private readonly LabelControl _urunBilgi = new(), _sonucMetni;
    private readonly SimpleButton _kaydet;
    private readonly GridControl _izgara = new(), _asnIzgara = new();
    private readonly GridView _gorunum, _asn;
    private readonly List<Satir> _yapilanlar = new();
    private readonly List<EtiketBilgisi> _paletler = new();
    private List<Sevkiyat> _bekleyenler = new();
    private Urun? _urun;

    public override string Baslik => "Mal kabul";

    public MalKabulSayfasi()
    {
        _sonucMetni = Etiket("", Gorunum.AltBaslikFont);
        var baslik = Arayuz.Panel(DockStyle.Top, 78);
        baslik.Controls.Add(_sonucMetni);
        baslik.Controls.Add(Etiket("Barkodu okutun, miktarı girip Enter'a basın. Uygun göz otomatik seçilir.",
            Gorunum.AltBaslikFont, Gorunum.Ikincil));
        baslik.Controls.Add(Etiket("Mal kabul", Gorunum.BaslikFont));

        _skt.Properties.NullValuePrompt = "gg.aa.yyyy";
        _urunBilgi.AutoSizeMode = LabelAutoSizeMode.Vertical;
        _urunBilgi.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _kaydet = Arayuz.Birincil(Arayuz.Dugme("Kabul et ve yerleştir", 200, async (_, _) => await KaydetAsync()));
        _kaydet.Enabled = false;

        var form = Giris.Form(DockStyle.Left, 380,
            ("Gelen sevkiyat (ASN)", _sevkiyat), ("İplik barkodu veya kodu", _barkod), ("", _urunBilgi),
            ("Sağlam net ağırlık (kg)", _miktar), ("Hasarlı gelen (kg) → karantina", _hasarli), ("Ölçülen nem % (kondisyon, isteğe bağlı)", _nem), ("", _kondisyon), ("Lot (parti) numarası", _lot),
            ("Son kullanma tarihi", _skt), ("Tedarikçi", _tedarikci), ("Cross-docking: doğrudan siparişe", _crossDock),
            ("", _kaydet));

        _skt.EditValue = null;
        _skt.Parent!.Visible = false;   // yalnız son kullanma takibi olan üründe görünür
        _kondisyon.AutoSizeMode = LabelAutoSizeMode.Vertical;
        _kondisyon.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _kondisyon.Appearance.ForeColor = Gorunum.Ikincil;
        _nem.EditValueChanged += (_, _) => KondisyonGoster();
        BosSatirlariGizle();
        _miktar.EditValueChanged += (_, _) => KondisyonGoster();
        _sevkiyat.SelectedIndexChanged += (_, _) => AsnGoster();
        _barkod.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await UrunBulAsync();
        };
        foreach (BaseEdit kutu in new BaseEdit[] { _miktar, _hasarli, _nem, _lot, _skt })
            kutu.KeyDown += async (_, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                await KaydetAsync();
            };

        _asn = Arayuz.Izgara(_asnIzgara, "ASN seçilmedi (serbest mal kabul)");
        _gorunum = Arayuz.Izgara(_izgara, "Bu oturumda henüz mal kabul yapılmadı");
        var asnBolum = Arayuz.Panel(DockStyle.Top, 280);
        asnBolum.Controls.Add(Arayuz.Bolum("Sevkiyatta beklenen / gelen", _asnIzgara));
        asnBolum.Controls.Add(Arayuz.Cubuk(50,
            Arayuz.Dugme("Mal kabulü bitir", 150, async (_, _) => await KapatAsync()),
            Arayuz.Dugme("Fark tutanağı", 130, (_, _) =>
                Baski.Onizle(this, _asnIzgara, "Mal kabul fark tutanağı", _sevkiyat.Text, imza: true)),
            Arayuz.Dugme("Yanlış girişi geri al", 160, async (_, _) => await GeriAlAsync()),
            Arayuz.Dugme("Palet etiketi", 130, (_, _) =>
            {
                if (_paletler.Count == 0) Arayuz.Hata(this, "Önce bir mal kabul yapın.");
                else Baski.Etiketler(this, _paletler);
            })));
        var sag = Arayuz.Panel(DockStyle.Fill);
        sag.Controls.Add(Arayuz.Bolum("Bu oturumda yerleştirilenler", _izgara));
        sag.Controls.Add(asnBolum);

        Controls.Add(sag);
        Controls.Add(form);
        Controls.Add(baslik);
        Listele();
    }

    private static StokHareketServisi Stok(DepoDbContext db) => new(db);

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            _bekleyenler = await new AsnKabulServisi(db, Stok(db)).BekleyenlerAsync();
            Giris.Doldur(_sevkiyat, _bekleyenler.Select(s => new Secenek(s.Id, $"{s.SevkiyatNo} · {s.Cari?.Unvan}"))
                .Prepend(new Secenek(0, "(sevkiyatsız mal kabul)")));
            Giris.Doldur(_tedarikci, (await db.Tedarikciler.AsNoTracking().Where(t => t.AktifMi).OrderBy(t => t.Unvan).ToListAsync())
                .Select(t => new Secenek(t.Id, t.Unvan)).Prepend(new Secenek(0, "(isteğe bağlı)")));
            Giris.Doldur(_crossDock, (await new SatisSiparisServisi(db, Stok(db)).AcikSiparislerAsync())
                .Select(s => new Secenek(s.Id, $"{s.SiparisNo} · {s.Cari?.Unvan}")).Prepend(new Secenek(0, "(rafa kaldır)")));
            AsnGoster();
        }
        catch (Exception ex) { Mesaj(ex.GetBaseException().Message, Gorunum.Kritik); }
        _barkod.Focus();
    }

    private Sevkiyat? SeciliSevkiyat => _bekleyenler.FirstOrDefault(s => s.Id == Giris.Deger<int>(_sevkiyat));

    private void AsnGoster()
    {
        var s = SeciliSevkiyat;
        _asnIzgara.DataSource = s?.Kalemler.Select(k => new
        {
            Urun = k.Urun?.Ad ?? "", Beklenen = k.BeklenenMiktar, Gelen = k.GelenMiktar, Hasarli = k.HasarliMiktar, k.Fark
        }).ToList();
        Arayuz.Sutunlar(_asn, ("Urun", "İplik", 0), ("Beklenen", "Beklenen", 90), ("Gelen", "Gelen", 80), ("Hasarli", "Hasarlı", 80), ("Fark", "Fark", 80));
        if (s?.CariId is { } c) Giris.Sec(_tedarikci, c);
    }

    private async Task UrunBulAsync()
    {
        _urun = null;
        _kaydet.Enabled = false;
        if (string.IsNullOrWhiteSpace(_barkod.Text)) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            _urun = await new StokSorguServisi(db).BarkodlaBulAsync(_barkod.Text);
        }
        catch (Exception ex) { Mesaj(ex.GetBaseException().Message, Gorunum.Kritik); return; }

        if (_urun is null)
        {
            _urunBilgi.Text = "Bu barkodla ürün bulunamadı.";
            _urunBilgi.Appearance.ForeColor = Gorunum.Kritik;
            BosSatirlariGizle();
            _barkod.SelectAll();
            return;
        }
        _urunBilgi.Text = _urun is IplikUrunu ip ? $"{_urun.Ad} · koli {ip.KoliKg:0.#} kg" : _urun.Ad;
        _urunBilgi.Appearance.ForeColor = Gorunum.Normal;
        BosSatirlariGizle();
        _lot.Enabled = _urun.LotTakibi;
        _skt.Parent!.Visible = _urun.SktTakibi;
        _kaydet.Enabled = true;
        _miktar.Focus();
        _miktar.SelectAll();
    }

    private async Task KaydetAsync()
    {
        if (_urun is null || !_kaydet.Enabled) return;
        _kaydet.Enabled = false;   // çift Enter ile iki kez kayıt olmasın
        try
        {
            await using var db = DbBaglanti.Olustur();
            var urun = _urun;
            DateOnly? skt = urun.SktTakibi && _skt.EditValue is DateTime t ? DateOnly.FromDateTime(t) : null;
            var palet = $"PLT-{DateTime.Now:yyMMddHHmmss}";
            var lot = urun.LotTakibi ? _lot.Text.Trim().ToUpperInvariant() : "";
            int? Secim(ComboBoxEdit c) => Giris.Deger<int>(c) is var v && v > 0 ? v : null;
            var sonuc = await new AsnKabulServisi(db, Stok(db)).KabulEtAsync(new KabulIstegi(urun.Id, _miktar.Value, _hasarli.Value, lot, skt,
                Secim(_tedarikci), Secim(_sevkiyat), Secim(_crossDock), Oturum.Kullanici?.Id, "Palet " + palet + (Kondisyon() is { } kd ? " · " + kd.Ozet : "")));
            if (!sonuc.Basarili) { Mesaj(sonuc.Mesaj, Gorunum.Kritik); _kaydet.Enabled = true; return; }

            _yapilanlar.InsertRange(0, sonuc.Veri!.Select(p => new Satir
            {
                Saat = DateTime.Now.ToString("HH:mm"), Urun = urun.Ad, Goz = p.GozKodu, Miktar = p.Miktar
            }));
            Listele();
            _paletler.Clear();
            _paletler.Add(new EtiketBilgisi(urun.Ad, $"Göz {string.Join(", ", sonuc.Veri!.Select(p => p.GozKodu))} · {_miktar.Value:#,##0.##} kg",
                $"LOT {lot} · {palet}", palet));
            _urun = null;
            _barkod.Text = _lot.Text = _urunBilgi.Text = "";
            _skt.EditValue = null;
            _miktar.Value = _hasarli.Value = _nem.Value = 0;
            Giris.Sec(_crossDock, 0);
            BosSatirlariGizle();
            await YenileAsync();
            Mesaj(sonuc.Mesaj, Gorunum.Normal);
        }
        catch (Exception ex) { Mesaj(ex.GetBaseException().Message, Gorunum.Kritik); _kaydet.Enabled = true; }
    }

    /// <summary>Nem girildiyse faturaya esas ticari ağırlık (iplik ticaretinde standart nemle düzeltilmiş kg).</summary>
    private DepoStokTakip.Business.Kalite.KondisyonSonucu? Kondisyon() =>
        _urun is IplikUrunu ip && _nem.Value > 0 ? DepoStokTakip.Business.Kalite.KondisyonHesabi.Hesapla(ip, _miktar.Value, _nem.Value) : null;

    private void KondisyonGoster()
    {
        _kondisyon.Text = Kondisyon()?.Ozet ?? (_nem.Value > 0 && _urun is IplikUrunu ip2 ? $"{ip2.Harman}: standart nem tanımlı değil" : "");
        BosSatirlariGizle();
    }

    /// <summary>Boş bilgi etiketleri form satırı kaplamasın; böylece kabul düğmesi ekranda kalır.</summary>
    private void BosSatirlariGizle()
    {
        if (_kondisyon.Parent is { } k) k.Visible = _kondisyon.Text.Length > 0;
        if (_urunBilgi.Parent is { } u) u.Visible = _urunBilgi.Text.Length > 0;
    }

    private async Task KapatAsync()
    {
        if (SeciliSevkiyat is not { } s) { Arayuz.Hata(this, "Önce bir sevkiyat seçin."); return; }
        if (!Arayuz.Onay(this, $"{s.SevkiyatNo} için mal kabul bitirilsin mi? Farklar kayda geçer.")) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = await new AsnKabulServisi(db, Stok(db)).KapatAsync(s.Id, Oturum.Kullanici?.Id);
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
            await YenileAsync();
            Mesaj(sonuc.Mesaj, Gorunum.Normal);
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    /// <summary>Yanlış yapılan mal girişini ters hareketle düzeltir.</summary>
    private async Task GeriAlAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var servis = new GirisGeriAlmaServisi(db, Stok(db));
            var girisler = await servis.ListeAsync();
            if (girisler.Count == 0) { Arayuz.Hata(this, "Son 30 günde geri alınabilecek mal girişi yok."); return; }
            var liste = Giris.Liste(girisler.Select(g => new Secenek(g.Id,
                $"{g.Tarih.ToLocalTime():dd.MM HH:mm} · {g.Miktar:#,##0.##} kg · {g.Urun} · {g.LotNo}")));
            if (!Pencere.Goster(this, "Yanlış girişi geri al", 620, 190, Giris.Form(DockStyle.Fill, 580, ("Mal girişi (en yeni üstte)", liste)), "Geri al ve stoktan düş",
                    () => servis.GeriAlAsync(Giris.Deger<int>(liste), Oturum.Kullanici?.Id))) return;
            await YenileAsync();
            Mesaj("Yanlış giriş geri alındı; stok düzeltildi.", Gorunum.Normal);
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private void Listele()
    {
        _izgara.DataSource = _yapilanlar.ToList();
        Arayuz.Sutunlar(_gorunum, (nameof(Satir.Saat), "Saat", 70), (nameof(Satir.Urun), "Ürün", 0),
            (nameof(Satir.Goz), "Göz", 130), (nameof(Satir.Miktar), "Miktar", 90));
    }

    private void Mesaj(string metin, Color renk)
    {
        _sonucMetni.Text = metin;
        _sonucMetni.Appearance.ForeColor = renk;
    }

    private sealed class Satir
    {
        public string Saat { get; init; } = "";
        public string Urun { get; init; } = "";
        public string Goz { get; init; } = "";
        public decimal Miktar { get; init; }
    }
}
