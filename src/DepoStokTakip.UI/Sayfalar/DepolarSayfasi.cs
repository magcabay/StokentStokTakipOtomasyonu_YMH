using DepoStokTakip.Business.Lojistik;
using DepoStokTakip.Business.Lokasyon;
using DepoStokTakip.Business.Silme;
using DepoStokTakip.DataAccess;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Genel merkez görünümü: bütün tesisler yan yana, yeni depo açma ve depoya geçiş.</summary>
public class DepolarSayfasi : Sayfa
{
    private readonly GridControl _izgara = new();
    private readonly GridView _gorunum;
    private readonly LabelControl _ozet;
    /// <summary>Yeni eklenen deponun kodu: sayfa yenilenince o satır seçilir.</summary>
    private static string? _yeniKod;

    public override string Baslik => "Depolar (genel merkez)";

    public DepolarSayfasi()
    {
        _ozet = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_ozet);
        baslik.Controls.Add(Etiket(Baslik, Gorunum.BaslikFont));

        _gorunum = Arayuz.Izgara(_izgara, "Depo yok");
        _gorunum.OptionsView.ShowAutoFilterRow = true;
        // Yalnız satıra çift tıklanınca (başlık ve süzgeç satırı sayılmaz)
        _gorunum.DoubleClick += (_, _) => { if (_gorunum.CalcHitInfo(_izgara.PointToClient(MousePosition)).InDataRow) Gec(); };

        var cubuk = Arayuz.Cubuk(52,
            Arayuz.Birincil(Arayuz.Dugme("Yeni depo ekle", 150, async (_, _) => await EkleAsync())),
            Arayuz.Dugme("Depoyu aç", 110, (_, _) => Gec()),
            Arayuz.Dugme("Depoyu düzenle", 140, async (_, _) => await DuzenleAsync()),
            Arayuz.Dugme("Sil / kapat", 105, async (_, _) =>
            {
                if (_gorunum.GetFocusedRow() is DepoOzeti d && await SilmeIslemi.SilAsync(this, db => new DepoSilici(db), d.Id)) Oturum.DepolarGuncellendi();
            }),
            Arayuz.Dugme("Kapalı depolar", 125, async (_, _) =>
            {
                if (await SilmeIslemi.GeriAlAsync(this, db => new DepoSilici(db), "Kapalı depolar")) Oturum.DepolarGuncellendi();
            }),
            Arayuz.Dugme("İç yapı (göz, koridor)", 180, (_, _) => Gec("depo")),
            Arayuz.Dugme("Yenile", 90, async (_, _) => await YenileAsync()),
            Arayuz.Dugme("Karşılaştırma raporu", 180, (_, _) => Baski.Onizle(this, _izgara, "Depo karşılaştırma raporu", _ozet.Text, imza: false)));

        Controls.Add(Arayuz.Bolum("Çift tık: depoyu aç · Düzenlemek için satırı seçip \"Depoyu düzenle\"", _izgara));
        Controls.Add(cubuk);
        Controls.Add(baslik);
    }

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.TumDepolar();
            var liste = await new DepoYonetimServisi(db).OzetlerAsync();
            _izgara.DataSource = liste;
            Arayuz.Sutunlar(_gorunum, (nameof(DepoOzeti.Kod), "Kod", 55), (nameof(DepoOzeti.Ad), "Depo", 0), (nameof(DepoOzeti.Tur), "Tür", 130),
                (nameof(DepoOzeti.Mudur), "Müdür", 110), (nameof(DepoOzeti.Doluluk), "Doluluk %", 75), (nameof(DepoOzeti.StokKg), "Stok kg", 80),
                (nameof(DepoOzeti.KritikUrun), "Kritik", 55), (nameof(DepoOzeti.AcikSiparis), "Sipariş", 60),
                (nameof(DepoOzeti.AktifSevkiyat), "Sevkiyat", 65), (nameof(DepoOzeti.Personel), "Kişi", 45));
            YeniDepoyuSec(liste);
            _ozet.Text = $"{liste.Count} depo · {liste.Sum(d => d.Goz):#,##0} göz · {liste.Sum(d => d.StokKg) / 1000:#,##0} ton · " +
                         $"{liste.Sum(d => d.Personel)} çalışan";
        }
        catch (Exception ex) { _ozet.Text = ex.GetBaseException().Message; }
    }

    private void YeniDepoyuSec(List<DepoOzeti> liste)
    {
        var sira = liste.FindIndex(d => d.Kod == _yeniKod);
        _yeniKod = null;
        if (sira < 0) return;
        _gorunum.FocusedRowHandle = _gorunum.GetRowHandle(sira);
        _gorunum.MakeRowVisible(_gorunum.FocusedRowHandle);
    }

    /// <summary>Seçili depoya geçer ve istenen ekranı açar.</summary>
    private void Gec(string sayfa = "pano")
    {
        if (_gorunum.GetFocusedRow() is not DepoOzeti d) return;
        if (sayfa == "depo") DepoIslemSayfasi.SonSekme = DepoIslemSayfasi.YapiSekmesi;
        SayfayaGit(sayfa);          // önce ekran değişir; depo değişince o ekran yeni depoyla kurulur
        Oturum.DepoSec(d.Id);
    }

    private async Task DuzenleAsync()
    {
        if (_gorunum.GetFocusedRow() is not DepoOzeti secili) return;
        try
        {
            await using var db = DbBaglanti.TumDepolar();
            var d = await db.DepoBinalari.AsNoTracking().FirstAsync(x => x.Id == secili.Id);
            var ad = Giris.Metin(); ad.Text = d.Ad;
            var il = IlListesi(d.Il);
            var bolge = Giris.Liste(Bolgeler.Select(b => new Secenek(b, b)));
            Giris.Sec(bolge, d.CografiBolge);
            var adres = Giris.Metin("açık adres"); adres.Text = d.Adres ?? "";
            var form = Giris.Form(DockStyle.Fill, 420, ("Depo adı", ad), ("İl", il), ("Coğrafi bölge", bolge), ("Adres", adres));
            if (Pencere.Goster(this, $"{d.Kod} · {d.TurAdi}", 460, 400, form, "Kaydet", () =>
                    new DepoYonetimServisi(db).GuncelleAsync(d.Id, ad.Text, Giris.Deger<string>(il) ?? "", Giris.Deger<string>(bolge) ?? d.CografiBolge, adres.Text)))
                Oturum.DepolarGuncellendi();
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private static readonly string[] Bolgeler = ["Marmara", "Ege", "Akdeniz", "İç Anadolu", "Karadeniz", "Doğu Anadolu", "Güneydoğu Anadolu"];

    /// <summary>81 ilin açılır listesi. Yeni depoda boş gelir ki yanlışlıkla ilk il kaydedilmesin.</summary>
    private static ComboBoxEdit IlListesi(string? secili)
    {
        var iller = HaritaServisi.Iller.ToList();
        var ad = secili is null ? null : HaritaServisi.SehirBul(secili) ?? secili;   // "elazığ" → "Elazığ"
        if (ad is not null && !iller.Contains(ad)) iller.Insert(0, ad);              // Gemlik gibi il olmayan eski kayıt korunur
        var liste = Giris.Liste(iller.Select(i => new Secenek(i, i)));
        liste.Properties.DropDownRows = 14;
        liste.Properties.NullValuePrompt = "İl seçin";
        if (ad is null) liste.EditValue = null;
        else Giris.Sec(liste, ad);
        return liste;
    }

    private async Task EkleAsync()
    {
        await using var db = DbBaglanti.TumDepolar();
        var kod = Giris.Metin("örn. BLK");
        var ad = Giris.Metin("örn. Yumak İplik Balıkesir Deposu");
        var il = IlListesi(null);
        var bolge = Giris.Liste(Bolgeler.Select(b => new Secenek(b, b)));
        var tur = Giris.Liste(DepoYonetimServisi.Turler.Select((t, i) => new Secenek(i, t)));
        Giris.Sec(tur, 1);
        var koridor = Giris.Sayi(12); koridor.Value = 4;
        var raf = Giris.Sayi(20); raf.Value = 5;
        var kat = Giris.Sayi(6); kat.Value = 3;
        var goz = Giris.Sayi(10); goz.Value = 3;
        var form = Giris.Form(DockStyle.Fill, 420, ("Depo kodu", kod), ("Depo adı", ad), ("İl", il), ("Coğrafi bölge", bolge), ("Tür", tur),
            ("Koridor sayısı", koridor), ("Koridordaki raf", raf), ("Kat sayısı", kat), ("Kattaki göz", goz));
        if (!Pencere.Goster(this, "Yeni depo", 460, 640, form, "Depoyu oluştur", () =>
                new DepoYonetimServisi(db).EkleAsync(new YeniDepo(kod.Text, ad.Text, Giris.Deger<int>(tur), Giris.Deger<string>(il) ?? "", Giris.Deger<string>(bolge) ?? "",
                    (int)koridor.Value, (int)raf.Value, (int)kat.Value, (int)goz.Value)))) return;
        _yeniKod = kod.Text.Trim().ToUpperInvariant();
        Oturum.DepolarGuncellendi();   // üstteki depo listesi ve açık ekranlar da yenilenir
    }
}
