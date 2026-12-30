using Microsoft.EntityFrameworkCore;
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
        var cubuk = Arayuz.Cubuk(52, _suzgec, Arayuz.Birincil(Arayuz.Dugme("Yeni sevkiyat", 140, async (_, _) => await YeniAsync())),
            Arayuz.Dugme("Yeni araç", 110, async (_, _) => await YeniAracAsync()),
            Arayuz.Dugme("Araç sil", 90, async (_, _) => await AracSilAsync()), Arayuz.Dugme("Yenile", 90, async (_, _) => await YenileAsync()),
            Arayuz.Dugme("İrsaliye yazdır", 140, (_, _) => Irsaliye()),
            Arayuz.Dugme("e-İrsaliye (XML)", 140, (_, _) => EIrsaliye()));

        _gorunum = Arayuz.Izgara(_izgara, "Bu süzgece uyan sevkiyat yok");
        _gorunum.FocusedRowObjectChanged += (_, _) => Detay();
        SatirEylemleri.Bagla(_gorunum, o => o is Satir s
            ? s.Kaynak.IzinVerilenSonrakiDurumlar().Select(d => new SatirEylemi(d == SevkiyatDurumu.Iptal ? "Sevkiyatı iptal et" : "Durumu ilerlet → " + DurumAdi(d), () => DurumAsync(s.Kaynak, d)))
                .Append(new SatirEylemi("e-İrsaliye XML", () => { EIrsaliye(); return Task.CompletedTask; }, Ayrac: true))
                .Append(new SatirEylemi("Değişiklik geçmişi", () => GecmisGorunumu.GosterAsync(this, s.Kaynak)))
            : []);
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

        var bolme = new SplitContainerControl { Dock = DockStyle.Fill, FixedPanel = SplitFixedPanel.Panel2, SplitterPosition = Gorunum.O(380) };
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
        Arayuz.Sutunlar(_gorunum, (nameof(Satir.No), "Sevkiyat", 85), (nameof(Satir.Yon), "Yön", 60),
            (nameof(Satir.Arac), "Araç", 90), (nameof(Satir.Firma), "Firma", 0),
            (nameof(Satir.Varis), "Varış", 80), (nameof(Satir.Durum), "Durum", 115));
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
            _adimlar.Controls.Add(Arayuz.Dugme("Gecikme bildir", 130, async (_, _) => await GecikmeAsync(s)));

        _kalemIzgara.DataSource = s.Kalemler.Select(k => new
        {
            Urun = k.Urun?.Ad ?? "", Beklenen = k.BeklenenMiktar, Gelen = k.GelenMiktar, Hasarli = k.HasarliMiktar
        }).ToList();
        Arayuz.Sutunlar(_kalemGorunum, ("Urun", "Ürün", 0), ("Beklenen", "Beklenen", 70), ("Gelen", "Gelen", 55), ("Hasarli", "Hasarlı", 60));

        _gecmisIzgara.DataSource = s.DurumGecmisi.OrderByDescending(d => d.Zaman)
            .Select(d => new { Zaman = Yerel(d.Zaman), Durum = DurumAdi(d.YeniDurum) }).ToList();
        Arayuz.Sutunlar(_gecmisGorunum, ("Zaman", "Zaman", 110), ("Durum", "Yeni durum", 0));
    }

    private void Irsaliye()
    {
        if (_gorunum.GetFocusedRow() is not Satir s) return;
        Baski.Onizle(this, _kalemIzgara, $"Sevk irsaliyesi · {s.No}", $"{s.Firma} · {s.Arac} · {_rota.Text}", imza: true);
    }

    /// <summary>Seçili giden sevkiyatın UBL-TR e-İrsaliye XML dosyasını kaydeder.</summary>
    private void EIrsaliye()
    {
        if (_gorunum.GetFocusedRow() is not Satir s) { Arayuz.Hata(this, "Önce bir sevkiyat seçin."); return; }
        var sonuc = Business.Lojistik.EIrsaliyeUretici.Uret(s.Kaynak);
        if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
        using var pencere = new SaveFileDialog { Filter = "e-İrsaliye (UBL-TR)|*.xml", FileName = Business.Lojistik.EIrsaliyeUretici.BelgeNo(s.Kaynak, DateTime.Now) + ".xml" };
        if (pencere.ShowDialog(FindForm()) != DialogResult.OK) return;
        try { sonuc.Veri!.Save(pencere.FileName); _ozet.Text = sonuc.Mesaj; }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task DurumAsync(Sevkiyat s, SevkiyatDurumu yeni)
    {
        if (!Arayuz.Onay(this, $"{s.SevkiyatNo} durumu \"{DurumAdi(yeni)}\" olsun mu?")) return;
        await IslemAsync(servis => servis.DurumDegistirAsync(s.Id, yeni, Oturum.Kullanici?.Id));
    }

    private async Task GecikmeAsync(Sevkiyat s)
    {
        var saat = Giris.Sayi(720); saat.Value = 6;
        var neden = Giris.Metin("örn. gümrükte bekliyor");
        await using var db = DbBaglanti.Olustur();
        if (Pencere.Goster(this, $"Gecikme · {s.SevkiyatNo}", 440, 220, Giris.Form(DockStyle.Fill, 400, ("Ek süre (saat)", saat), ("Neden", neden)), "Gecikmeyi kaydet",
                () => new SevkiyatServisi(db).GecikmeBildirAsync(s.Id, TimeSpan.FromHours((double)saat.Value), neden.Text)))
            await YenileAsync();
    }

    private async Task YeniAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var yon = Giris.Liste(new[] { new Secenek(SevkiyatYonu.Gelen, "Gelen (tedarikçiden, ASN)"), new Secenek(SevkiyatYonu.Giden, "Giden (müşteriye)") });
            var arac = Giris.Liste((await db.TasimaAraclari.AsNoTracking().Where(a => a.AktifMi).ToListAsync()).Select(a => new Secenek(a.Id, $"{(a.Tur == TasimaTuru.Tir ? "Tır" : a.Tur == TasimaTuru.Gemi ? "Gemi" : "Uçak")} · {a.Tanim} · {a.TasiyiciFirma}")));
            var cari = Giris.Liste((await db.Cariler.AsNoTracking().Where(c => c.AktifMi).OrderBy(c => c.Unvan).ToListAsync()).Select(c => new Secenek(c.Id, c.Unvan)));
            var nereden = Giris.Metin("şehir / liman"); var nereye = Giris.Metin(); nereye.Text = Oturum.Depo?.Il ?? "Bursa";
            var km = Giris.Sayi(40_000);
            var tarih = new DateEdit { EditValue = DateTime.Now.AddDays(1) };
            var asn = Giris.Metin("e-irsaliye / ASN numarası");
            var kalemler = new List<Pencere.Kalem>();
            var urunler = (await db.Urunler.AsNoTracking().Where(u => u.AktifMi).OrderBy(u => u.Ad).ToListAsync()).Select(u => new Secenek(u.Id, u.Ad));
            var form = Giris.Form(DockStyle.Left, 330, ("Yön", yon), ("Araç", arac), ("Firma", cari), ("Çıkış noktası", nereden), ("Varış noktası", nereye),
                ("Mesafe (km)", km), ("Planlanan çıkış", tarih), ("ASN no", asn));
            var kalemAlani = Pencere.KalemAlani(urunler, kalemler);
            kalemAlani.Dock = DockStyle.Fill;
            var icerik = Arayuz.Panel(DockStyle.Fill);
            icerik.Controls.Add(kalemAlani);
            icerik.Controls.Add(form);
            if (Pencere.Goster(this, "Yeni sevkiyat", 1000, 600, icerik, "Sevkiyatı oluştur", () => new SevkiyatServisi(db).OlusturAsync(new YeniSevkiyat(
                    Giris.Deger<SevkiyatYonu>(yon), Giris.Deger<int>(arac), Giris.Deger<int>(cari), nereden.Text, nereye.Text, km.Value,
                    (DateTime)tarih.EditValue, asn.Text, null, kalemler.Select(k => (k.UrunId, k.Kg)).ToList()))))
                await YenileAsync();
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    /// <summary>Yanlış girilen araç: hiç kullanılmadıysa silinir, sevkiyatı varsa listelerden çıkar.</summary>
    private async Task AracSilAsync()
    {
        try
        {
            int id;
            await using (var db = DbBaglanti.Olustur())
            {
                var arac = Giris.Liste((await db.TasimaAraclari.AsNoTracking().Where(a => a.AktifMi).ToListAsync()).Select(a => new Secenek(a.Id, $"{a.Tanim} · {a.TasiyiciFirma}")));
                if (!Pencere.Goster(this, "Araç sil", 460, 170, Giris.Form(DockStyle.Fill, 420, ("Silinecek araç", arac)), "Devam",
                        () => Task.FromResult(Business.Ortak.Sonuc.Tamam()),
                        Arayuz.Dugme("Pasif araçlar", 120, async (_, _) => await SilmeIslemi.GeriAlAsync(this, x => new Business.Silme.AracSilici(x), "Pasif araçlar")))) return;
                id = Giris.Deger<int>(arac);
            }
            await SilmeIslemi.SilAsync(this, x => new Business.Silme.AracSilici(x), id);
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task YeniAracAsync()
    {
        var tur = Giris.Liste(new[] { new Secenek(TasimaTuru.Tir, "Tır"), new Secenek(TasimaTuru.Gemi, "Gemi / konteyner"), new Secenek(TasimaTuru.Ucak, "Uçak (hava kargo)") });
        var firma = Giris.Metin(); var kimlik = Giris.Metin("plaka · gemi adı · uçuş no"); var belge = Giris.Metin("şoför · sefer no · AWB no");
        var konteyner = Giris.Metin("yalnız gemi: konteyner no"); var kalkis = Giris.Metin("liman / havalimanı"); var varis = Giris.Metin("liman / havalimanı");
        var soguk = new CheckEdit { Text = "Frigo dorse / reefer konteyner" };
        await using var db = DbBaglanti.Olustur();
        Pencere.Goster(this, "Yeni taşıma aracı", 460, 540, Giris.Form(DockStyle.Fill, 420, ("Tür", tur), ("Taşıyıcı firma", firma), ("Araç kimliği", kimlik),
                ("Sürücü / sefer / AWB", belge), ("Konteyner no", konteyner), ("Kalkış", kalkis), ("Varış", varis), ("", soguk)), "Aracı kaydet",
            () => new SevkiyatServisi(db).AracEkleAsync(Giris.Deger<TasimaTuru>(tur) switch
            {
                TasimaTuru.Gemi => new Gemi { TasiyiciFirma = firma.Text, GemiAdi = kimlik.Text, SeferNo = belge.Text, KonteynerNo = konteyner.Text,
                    KalkisLimani = kalkis.Text, VarisLimani = varis.Text, KonteynerTipi = soguk.Checked ? KonteynerTipi.Reefer : KonteynerTipi.Kirklik },
                TasimaTuru.Ucak => new Ucak { TasiyiciFirma = firma.Text, UcusNo = kimlik.Text, AwbNo = belge.Text, KalkisHavalimani = kalkis.Text, VarisHavalimani = varis.Text },
                _ => new Tir { TasiyiciFirma = firma.Text, Plaka = kimlik.Text, SoforAdi = belge.Text, DorseTipi = soguk.Checked ? DorseTipi.Frigo : DorseTipi.Tenteli }
            }));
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

    private static string DurumAdi(SevkiyatDurumu d) => Business.Lojistik.SevkiyatDurumAdi.Bul(d);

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
