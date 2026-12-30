using DepoStokTakip.Business.Guvenlik;
using DepoStokTakip.Business.Lokasyon;
using DepoStokTakip.Business.Silme;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Deponun organizasyonu: birimler, şefleri, bekleyen işleri ve personel. Şef yalnız kendi birimini görür.</summary>
public class PersonelSayfasi : Sayfa
{
    private readonly GridControl _birimIzgara = new(), _kisiIzgara = new();
    private readonly GridView _birim, _kisi;
    private readonly LabelControl _ozet;
    private static bool Sef => Oturum.Kullanici?.Rol == KullaniciRolu.BirimSefi;

    public override string Baslik => "Birimler ve personel";

    public PersonelSayfasi()
    {
        _ozet = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_ozet);
        baslik.Controls.Add(Etiket(Baslik, Gorunum.BaslikFont));

        _birim = Arayuz.Izgara(_birimIzgara, "Birim yok");
        _birim.FocusedRowObjectChanged += async (_, _) => await KisileriYukleAsync();
        _kisi = Arayuz.Izgara(_kisiIzgara, "Bu birimde kimse yok");

        var ust = Arayuz.Panel(DockStyle.Top, Sef ? 130 : 300);
        ust.Controls.Add(Arayuz.Bolum(Sef ? "Birimim" : "Birimler (seçince altta personeli gelir)", _birimIzgara));

        Controls.Add(Arayuz.Bolum("Personel", _kisiIzgara));
        if (Oturum.Profil.PersonelEkler)
        {
            SatirEylemleri.Bagla(_kisi, _ =>
            [
                new SatirEylemi("Düzenle", DuzenleAsync),
                new SatirEylemi("Sil / işten çıkar", SilAsync, Ayrac: true)
            ]);
            Controls.Add(Arayuz.Cubuk(52, Arayuz.Birincil(Arayuz.Dugme("Personel ekle", 140, async (_, _) => await EkleAsync())),
                Arayuz.Dugme("Düzenle", 90, async (_, _) => await DuzenleAsync()),
                Arayuz.Dugme("Sil / işten çıkar", 140, async (_, _) => await SilAsync()),
                Arayuz.Dugme("Ayrılanlar", 105, async (_, _) =>
                {
                    if (await SilmeIslemi.GeriAlAsync(this, Silici, "İşten ayrılanlar")) await YenileAsync();
                }),
                Arayuz.Dugme("Listeyi yazdır", 130, (_, _) => Baski.Onizle(this, _kisiIzgara, "Personel listesi", _ozet.Text, imza: false))));
        }
        Controls.Add(ust);
        Controls.Add(baslik);
    }

    public override async Task YenileAsync()
    {
        if (Oturum.Depo is not { } depo) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var birimler = await new DepoYonetimServisi(db).BirimlerAsync(depo.Id);
            if (Sef) birimler = birimler.Where(b => b.Birim == Oturum.Kullanici!.Birim).ToList();
            _birimIzgara.DataSource = birimler;
            Arayuz.Sutunlar(_birim, (nameof(BirimOzeti.Ad), "Birim", 190), (nameof(BirimOzeti.Sef), "Sorumlu", 170),
                (nameof(BirimOzeti.Kisi), "Kişi", 60), (nameof(BirimOzeti.Isler), "Bekleyen iş", 0));
            _ozet.Text = $"{depo.Ad} · {depo.TurAdi} · {(Sef ? birimler.Sum(b => b.Kisi) : birimler.Sum(b => b.Kisi))} kişi";
            await KisileriYukleAsync();
        }
        catch (Exception ex) { _ozet.Text = ex.GetBaseException().Message; }
    }

    private async Task KisileriYukleAsync()
    {
        if (Oturum.Depo is not { } depo || _birim.GetFocusedRow() is not BirimOzeti b) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            _kisiIzgara.DataSource = await new DepoYonetimServisi(db).PersonelAsync(depo.Id, b.Birim);
            Arayuz.Sutunlar(_kisi, (nameof(PersonelSatiri.AdSoyad), "Ad soyad", 0), (nameof(PersonelSatiri.Gorev), "Görev", 140),
                (nameof(PersonelSatiri.KullaniciAdi), "Kullanıcı adı", 170), (nameof(PersonelSatiri.Islem30Gun), "İşlem (30 gün)", 110),
                (nameof(PersonelSatiri.SonGiris), "Son giriş", 130));
        }
        catch (Exception ex) { _ozet.Text = ex.GetBaseException().Message; }
    }

    private static IKayitSilici Silici(DepoDbContext db) => new PersonelSilici(db, Oturum.Kullanici!);

    private async Task SilAsync()
    {
        if (_kisi.GetFocusedRow() is not PersonelSatiri p) { Arayuz.Hata(this, "Önce personel listesinden bir kişi seçin."); return; }
        if (await SilmeIslemi.SilAsync(this, Silici, p.Id)) await YenileAsync();
    }

    private static List<KullaniciRolu> VerilebilirRoller()
    {
        var roller = new List<KullaniciRolu> { KullaniciRolu.Operator, KullaniciRolu.BirimSefi };
        if (Oturum.Profil.TumDepolar) roller.Add(KullaniciRolu.DepoSorumlusu);
        return roller;
    }

    private async Task DuzenleAsync()
    {
        if (Oturum.Kullanici is not { } yapan) return;
        if (_kisi.GetFocusedRow() is not PersonelSatiri p) { Arayuz.Hata(this, "Önce personel listesinden bir kişi seçin."); return; }
        try
        {
            await using var db = DbBaglanti.Olustur();
            var k = await db.Kullanicilar.AsNoTracking().FirstAsync(x => x.Id == p.Id);
            if (DepoYonetimServisi.YetkiEngeli(yapan, k) is { } engel) { Arayuz.Hata(this, engel); return; }
            var ad = Giris.Metin(); ad.Text = k.AdSoyad;
            var kod = Giris.Metin(); kod.Text = k.KullaniciAdi;
            var sifre = Giris.Metin("boş bırakılırsa değişmez"); sifre.Properties.UseSystemPasswordChar = true;
            var rol = Giris.Liste(VerilebilirRoller().Select(r => new Secenek(r, YetkiProfili.RolAdi(r))));
            Giris.Sec(rol, k.Rol);
            var birim = Giris.Liste<Birim>(YetkiProfili.BirimAdi);
            Giris.Sec(birim, k.Birim);
            var form = Giris.Form(DockStyle.Fill, 380, ("Ad soyad", ad), ("Kullanıcı adı", kod), ("Yeni şifre", sifre), ("Görev", rol), ("Birim", birim));
            if (Pencere.Goster(this, $"Personeli düzenle · {k.AdSoyad}", 420, 420, form, "Kaydet", () =>
                    new DepoYonetimServisi(db).PersonelGuncelleAsync(yapan, k.Id, kod.Text, ad.Text, sifre.Text,
                        Giris.Deger<KullaniciRolu>(rol), Giris.Deger<Birim>(birim))))
                await YenileAsync();
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task EkleAsync()
    {
        if (Oturum.Depo is not { } depo || Oturum.Kullanici is not { } yapan) return;
        await using var db = DbBaglanti.Olustur();
        var kod = Giris.Metin("en az 3 karakter");
        var ad = Giris.Metin();
        var sifre = new TextEdit(); sifre.Properties.UseSystemPasswordChar = true;
        var rol = Giris.Liste(VerilebilirRoller().Select(r => new Secenek(r, YetkiProfili.RolAdi(r))));
        var birim = Giris.Liste<Birim>(YetkiProfili.BirimAdi);
        if (_birim.GetFocusedRow() is BirimOzeti secili) Giris.Sec(birim, secili.Birim);
        var form = Giris.Form(DockStyle.Fill, 380, ("Ad soyad", ad), ("Kullanıcı adı", kod), ("Şifre", sifre), ("Görev", rol), ("Birim", birim));
        if (Pencere.Goster(this, $"Personel ekle · {depo.Ad}", 420, 420, form, "Ekle", () =>
                new DepoYonetimServisi(db).PersonelEkleAsync(yapan, depo.Id, kod.Text, ad.Text, sifre.Text,
                    Giris.Deger<KullaniciRolu>(rol), Giris.Deger<Birim>(birim))))
            await YenileAsync();
    }
}
