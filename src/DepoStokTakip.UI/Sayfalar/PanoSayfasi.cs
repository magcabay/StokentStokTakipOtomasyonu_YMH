using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Pano;
using DepoStokTakip.Business.Siparisler;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using Microsoft.Web.WebView2.WinForms;

namespace DepoStokTakip.UI.Sayfalar;

public enum Seviye { Normal, Dikkat, Kritik, Yolda, Pasif }

/// <summary>
/// Ana ekran: bugün ne oluyor ve neye dikkat etmeli, tek bakışta. Veri servislerden toplanır, görünümü gömülü
/// pano.html çizer; karta veya satıra tıklanınca ilgili ekran süzgeciyle açılır.
/// </summary>
public class PanoSayfasi : Sayfa
{
    /// <summary>Şef ve personel grafik yerine kendi iş listesini görür.</summary>
    private static bool Saha => Oturum.Kullanici?.Rol is KullaniciRolu.Operator or KullaniciRolu.BirimSefi;
    private static readonly string[] Baglantilar =
        ["uyari", "stok", "sayim", "depo3b", "giris", "satinalma", "rampa", "cikis", "sevkiyat", "rapor", "tahmin", "asistan"];

    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };
    private readonly LabelControl _hata = Etiket("", Gorunum.AltBaslikFont, Gorunum.Kritik);

    public override string Baslik => "Pano";

    public PanoSayfasi()
    {
        _hata.Visible = false;
        Controls.Add(_web);
        Controls.Add(_hata);
        WebSayfa.GitDinle(_web, SayfayaGit);
    }

    public override async Task YenileAsync()
    {
        try
        {
            var veri = await VeriAsync();
            _hata.Visible = false;
            await WebSayfa.GosterVeyaGuncelleAsync(_web, "Web.pano.html", veri);
        }
        catch (Exception ex)
        {
            _hata.Text = "Pano yüklenemedi: " + ex.GetBaseException().Message;
            _hata.Visible = true;
        }
    }

    private static async Task<object> VeriAsync()
    {
        await using var db = DbBaglanti.Olustur();
        var servis = new PanoServisi(db);
        var ozet = await servis.OzetAsync();
        var rampalar = await servis.BugunkuRampalarAsync();
        var acik = await new SatisSiparisServisi(db, new StokHareketServisi(db)).AcikSiparislerAsync();
        var an = TimeZoneInfo.ConvertTime(DateTime.UtcNow, PanoServisi.TurkiyeSaati());
        var selam = an.Hour < 12 ? "Günaydın" : an.Hour < 18 ? "İyi günler" : "İyi akşamlar";
        return new
        {
            saha = Saha,
            selam = $"{selam}, {Oturum.AdSoyad}",
            altBaslik = $"{an:d MMMM dddd} · {Oturum.Depo?.Ad}",
            ekranlar = Baglantilar.Where(Oturum.Profil.Gorur),
            ozet = new { kritik = ozet.KritikUrunSayisi, doluluk = ozet.DolulukYuzdesi, yolda = ozet.YoldakiAracSayisi, siparis = acik.Count, gelen = ozet.BugunGelenAracSayisi, giden = ozet.BugunGidenAracSayisi },
            hareketler = Saha ? [] : (await servis.GunlukHareketlerAsync(30)).Select(h => new { gun = h.Gun.ToString("yyyy-MM-dd"), h.Giris, h.Cikis }).ToList(),
            kategoriler = Saha ? [] : (await servis.KategoriDegerleriAsync(6)).Select(k => new { ad = k.Kategori, miktar = k.Deger }).ToList(),
            tukenecek = (await servis.YakindaTukenecekAsync(5)).Select(t => new { urun = t.UrunAdi, stok = t.Stok, asgari = t.MinStok, kalan = t.KalanGun is { } g ? $"{g} gün" : "asgari altında", seviye = Ad(TukenmeSeviyesi(t)) }),
            rampalar = rampalar.Take(6).Select(RampaSatiriYaz),
            uyarilar = (await new UyariServisi(db).ListeAsync()).Take(5).Select(u => new { u.Tur, u.Mesaj, u.Sayfa, seviye = u.Seviye.ToString().ToLowerInvariant() }),
            gorevler = Saha ? await new GorevServisi(db).ListeAsync(Oturum.Kullanici?.Birim) : []
        };
    }

    private static string Ad(Seviye s) => s.ToString().ToLowerInvariant();

    private static Seviye TukenmeSeviyesi(TukenmeSatiri t) => t.KalanGun switch
    {
        null or <= 3 => Seviye.Kritik,
        <= 7 => Seviye.Dikkat,
        _ => Seviye.Normal
    };

    private static object RampaSatiriYaz(RampaSatiri r)
    {
        var tur = r.TasimaTuru switch { TasimaTuru.Tir => "Tır", TasimaTuru.Gemi => "Konteyner", TasimaTuru.Ucak => "Hava kargo", _ => "" };
        var (durum, seviye) = r.Gecikme > TimeSpan.FromHours(1)
            ? ($"{(int)r.Gecikme.TotalHours} sa gecikme", Seviye.Dikkat)
            : r.Durum switch
            {
                SevkiyatDurumu.Rampada => ("Rampada", Seviye.Normal),
                SevkiyatDurumu.DepoKapisinda => ("Kapıda", Seviye.Normal),
                SevkiyatDurumu.Yolda or SevkiyatDurumu.LimandaGumrukte => ("Yolda", Seviye.Yolda),
                SevkiyatDurumu.Hazirlaniyor => ("Hazırlanıyor", Seviye.Yolda),
                SevkiyatDurumu.Yuklendi => ("Yüklendi", Seviye.Yolda),
                SevkiyatDurumu.Bosaltildi or SevkiyatDurumu.Tamamlandi => ("Tamamlandı", Seviye.Pasif),
                SevkiyatDurumu.Iptal => ("İptal", Seviye.Pasif),
                _ => ("Planlandı", Seviye.Pasif)
            };
        return new
        {
            saat = TimeZoneInfo.ConvertTime(r.Baslangic, PanoServisi.TurkiyeSaati()).ToString("HH:mm"), rampa = r.RampaKodu, no = r.SevkiyatNo,
            arac = $"{tur} · {r.AracTanimi}{(r.Yon == SevkiyatYonu.Giden ? " · giden" : "")}", durum, seviye = Ad(seviye)
        };
    }
}
