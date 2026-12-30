using DepoStokTakip.Business.Lojistik;
using DepoStokTakip.Business.Siparisler;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Sevk öncesi barkodlu koli kontrolü ve toplama gözlerinin ikmal görevleri.</summary>
public class PaketlemeSayfasi : Sayfa
{
    private readonly ComboBoxEdit _siparis = Giris.Liste();
    private readonly TextEdit _barkod = Giris.Metin("Koli barkodu okutun + Enter");
    private readonly GridControl _paketIzgara = new(), _ikmalIzgara = new();
    private readonly GridView _paket, _ikmal;
    private readonly LabelControl _durum;
    private PaketKontrolu? _kontrol;
    private List<IkmalGorevi> _gorevler = new();

    public override string Baslik => "Paketleme ve ikmal";

    public PaketlemeSayfasi()
    {
        _durum = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_durum);
        baslik.Controls.Add(Etiket(Baslik, Gorunum.BaslikFont));
        var sekmeler = new XtraTabControl { Dock = DockStyle.Fill };

        _paket = Arayuz.Izgara(_paketIzgara, "Toplanmış sipariş yok");
        Arayuz.Rozet(_paket, nameof(PaketSatiri.Durum), s => s is PaketSatiri p ? (p.Okunan >= p.Koli ? Seviye.Normal : p.Okunan > 0 ? Seviye.Yolda : Seviye.Pasif) : null);
        _siparis.Width = Gorunum.O(210); _barkod.Width = Gorunum.O(190);
        _siparis.Margin = _barkod.Margin = new Padding(0, 4, 8, 0);
        _siparis.SelectedIndexChanged += async (_, _) => await SiparisSecAsync();
        _barkod.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || _kontrol is null) return;
            e.SuppressKeyPress = true;
            var sonuc = _kontrol.Okut(_barkod.Text);
            if (sonuc.Basarili) System.Media.SystemSounds.Asterisk.Play(); else System.Media.SystemSounds.Hand.Play();
            Mesaj(sonuc.Mesaj, sonuc.Basarili ? Gorunum.Normal : Gorunum.Kritik);
            _barkod.Text = "";
            _paketIzgara.RefreshDataSource();
        };
        var cubuk = Arayuz.Cubuk(52, _siparis, _barkod,
            Arayuz.Dugme("Çeki listesi yazdır", 145, (_, _) =>
            {
                if (_kontrol is not null)
                    Baski.Onizle(this, _paketIzgara, $"Çeki listesi · {_kontrol.SiparisNo}",
                        $"{_kontrol.Musteri} · {_kontrol.Ozet}", imza: true);
            }),
            Arayuz.Dugme("Koli etiketleri", 115, (_, _) =>
            {
                if (_kontrol is not null)
                    Baski.Etiketler(this, _kontrol.Satirlar.SelectMany(s => Enumerable.Range(1, s.Koli).Select(i =>
                        new EtiketBilgisi(s.Iplik, $"{_kontrol.SiparisNo} · {_kontrol.Musteri}", $"LOT {s.Lot} · koli {i}/{s.Koli}", s.Barkod))).ToList());
            }));
        cubuk.Controls.Add(Arayuz.Dugme("Palet etiketi (SSCC)", 155, async (_, _) => await PaletEtiketleriAsync()));
        cubuk.Controls.Add(Arayuz.Birincil(Arayuz.Dugme("Araca yükle", 120, async (_, _) => await YukleAsync())));
        Sekme(sekmeler, "Paketleme kontrolü", Arayuz.Bolum("Her koliyi bir kez okutun", _paketIzgara), cubuk);

        _ikmal = Arayuz.Izgara(_ikmalIzgara, "İkmal gerektiren iplik yok");
        var ikmalCubuk = Arayuz.Cubuk(52, Arayuz.Birincil(Arayuz.Dugme("Seçili görevi yap", 170, async (_, _) => await IkmalAsync())),
            Arayuz.Dugme("Görev listesi yazdır", 170, (_, _) => Baski.Onizle(this, _ikmalIzgara, "İkmal görevleri", "", imza: true)));
        Sekme(sekmeler, "İkmal görevleri", Arayuz.Bolum("Toplama gözünde azalan iplikler", _ikmalIzgara), ikmalCubuk);

        Controls.Add(SekmeSeridi.Kapla(sekmeler));
        Controls.Add(baslik);
    }

    private static void Sekme(XtraTabControl t, string ad, params Control[] icerik)
    {
        var s = t.TabPages.Add(ad);
        s.Padding = new Padding(Gorunum.O(8));
        s.Controls.AddRange(icerik);
    }

    private void Mesaj(string metin, Color renk) { _durum.Text = metin; _durum.Appearance.ForeColor = renk; }

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            Giris.Doldur(_siparis, (await new PaketlemeServisi(db).ToplananSiparislerAsync()).Select(s => new Secenek(s.SiparisNo, $"{s.SiparisNo} · {s.Cari?.Unvan}")));
            _gorevler = await new IkmalServisi(db, new StokHareketServisi(db)).OnerilerAsync();
            _ikmalIzgara.DataSource = _gorevler;
            Arayuz.Sutunlar(_ikmal, (nameof(IkmalGorevi.Iplik), "İplik", 0), (nameof(IkmalGorevi.Lot), "Lot", 90),
                (nameof(IkmalGorevi.Kaynak), "Yedek göz", 100), (nameof(IkmalGorevi.Hedef), "Toplama gözü", 110),
                (nameof(IkmalGorevi.Kg), "İndirilecek kg", 110), (nameof(IkmalGorevi.ToplamaGozundeKg), "Aşağıda kalan kg", 130));
            await SiparisSecAsync();
        }
        catch (Exception ex) { Mesaj(ex.GetBaseException().Message, Gorunum.Kritik); }
    }

    private async Task SiparisSecAsync()
    {
        try
        {
            var no = Giris.Deger<string>(_siparis);
            if (no is null) { _kontrol = null; _paketIzgara.DataSource = null; return; }
            if (_kontrol?.SiparisNo == no) return;   // okutulmuş koliler sayfa yenilenince kaybolmasın
            await using var db = DbBaglanti.Olustur();
            _kontrol = await new PaketlemeServisi(db).HazirlaAsync(no);
            _paketIzgara.DataSource = _kontrol?.Satirlar;
            Arayuz.Sutunlar(_paket, (nameof(PaketSatiri.Kod), "Kod", 100), (nameof(PaketSatiri.Iplik), "İplik", 0), (nameof(PaketSatiri.Lot), "Lot", 90),
                (nameof(PaketSatiri.Kg), "Net kg", 70), (nameof(PaketSatiri.BrutKg), "Brüt kg", 75), (nameof(PaketSatiri.HacimM3), "m³", 55), (nameof(PaketSatiri.Koli), "Koli", 55), (nameof(PaketSatiri.Okunan), "Okunan", 70), (nameof(PaketSatiri.Durum), "Durum", 130));
            if (_kontrol is not null) Mesaj(_kontrol.Ozet, Gorunum.Metin);
        }
        catch (Exception ex) { Mesaj(ex.GetBaseException().Message, Gorunum.Kritik); }
    }

    /// <summary>Siparişin her paletine GS1 standardında tekil kimlik (SSCC) etiketi basar.</summary>
    private async Task PaletEtiketleriAsync()
    {
        if (_kontrol is not { } k) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var id = await db.Siparisler.Where(s => s.SiparisNo == k.SiparisNo).Select(s => s.Id).FirstAsync();
            Baski.Etiketler(this, Enumerable.Range(1, k.Palet).Select(p => new EtiketBilgisi($"PALET {p}/{k.Palet}", $"{k.SiparisNo} · {k.Musteri}",
                "SSCC " + Sscc.Uret(id, p), "(00)" + Sscc.Uret(id, p), Gs1: true)).ToList());
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task YukleAsync()
    {
        if (_kontrol is not { Tamam: true } k) { Arayuz.Hata(this, "Araca yüklemeden önce bütün koliler okutulmalı."); return; }
        try
        {
            await using var db = DbBaglanti.Olustur();
            var arac = Giris.Liste((await db.TasimaAraclari.AsNoTracking().Where(a => a.AktifMi).ToListAsync()).Select(a => new Secenek(a.Id, $"{a.Tanim} · {a.TasiyiciFirma}")));
            var varis = Giris.Metin(); varis.Text = k.Musteri;
            var km = Giris.Sayi(); km.Value = 250;
            var cikis = new DateEdit { EditValue = DateTime.Now.AddHours(4) };
            cikis.Properties.MaskSettings.Set("mask", "g");
            if (Pencere.Goster(this, $"Araca yükleme · {k.SiparisNo}", 480, 360,
                    Giris.Form(DockStyle.Fill, 440, ("Araç", arac), ("Teslimat noktası (şehir)", varis), ("Mesafe (km)", km), ("Planlanan çıkış", cikis)),
                    "Giden sevkiyat oluştur", () => new SevkiyatServisi(db).SiparistenAsync(k.SiparisNo, Giris.Deger<int>(arac), varis.Text, km.Value, (DateTime)cikis.EditValue)))
                Mesaj("Sevkiyat oluşturuldu; Sevkiyatlar ekranından izlenebilir.", Gorunum.Normal);
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task IkmalAsync()
    {
        if (_ikmal.GetFocusedRow() is not IkmalGorevi g || !Arayuz.Onay(this, $"{g.Kg:#,##0.##} kg {g.Kaynak} gözünden {g.Hedef} gözüne indirilsin mi?")) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = await new IkmalServisi(db, new StokHareketServisi(db)).UygulaAsync(g, Oturum.Kullanici?.Id);
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
            await YenileAsync();
            Mesaj(sonuc.Mesaj, Gorunum.Normal);
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }
}
