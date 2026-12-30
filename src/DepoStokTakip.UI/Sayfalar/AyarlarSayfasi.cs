using DepoStokTakip.Business.Guvenlik;
using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Silme;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Herkes kendi şifresini değiştirir; kullanıcı yönetimi yalnızca yöneticiye açıktır.</summary>
public class AyarlarSayfasi : Sayfa
{
    private readonly TextEdit _eski = Gizli(), _yeni = Gizli(), _kod = Giris.Metin("en az 3 karakter"), _ad = Giris.Metin(), _sifre = Gizli();
    private readonly ComboBoxEdit _rol = Giris.Liste<KullaniciRolu>(RolAdi);
    private readonly GridControl _izgara = new();
    private readonly GridView _gorunum;

    public override string Baslik => "Ayarlar";

    public AyarlarSayfasi()
    {
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(Etiket($"{Firma.Ad} · {Firma.Adres}", Gorunum.AltBaslikFont, Gorunum.Ikincil));
        baslik.Controls.Add(Etiket("Ayarlar", Gorunum.BaslikFont));

        var yonetici = Oturum.Kullanici?.Rol == KullaniciRolu.Yonetici;
        var alanlar = new List<(string, Control)>
        {
            ("Mevcut şifre", _eski), ("Yeni şifre", _yeni),
            ("", Arayuz.Dugme("Şifremi değiştir", 200, async (_, _) => await IslemAsync(db => new KullaniciServisi(db).SifreDegistirAsync(Oturum.Kullanici!.Id, _eski.Text, _yeni.Text))))
        };
        if (yonetici)
            alanlar.AddRange(
            [
                ("Yeni kullanıcı adı", _kod), ("Ad soyad", _ad), ("Şifre", _sifre), ("Rol", _rol),
                ("", Arayuz.Birincil(Arayuz.Dugme("Kullanıcı ekle", 200, async (_, _) => await IslemAsync(async db =>
                    {
                    var sonuc = await new GirisServisi(db).KullaniciOlusturAsync(_kod.Text, _ad.Text, _sifre.Text, Giris.Deger<KullaniciRolu>(_rol));
                    if (sonuc is { Basarili: true, Veri: { Rol: not KullaniciRolu.Yonetici } k }) { k.DepoId = Oturum.Depo?.Id; await db.SaveChangesAsync(); }
                    return sonuc;
                })))),
                ("", Arayuz.Dugme("Seçili kullanıcıyı aç / kapat", 200, async (_, _) =>
                {
                    if (_gorunum!.GetFocusedRow() is Satir s) await IslemAsync(db => new KullaniciServisi(db).AktiflikDegistirAsync(s.Id, Oturum.Kullanici!.Id));
                })),
                ("", Arayuz.Dugme("Seçili kullanıcıyı sil", 200, async (_, _) =>
                {
                    if (_gorunum!.GetFocusedRow() is not Satir s) return;
                    if (s.Durum == "Kapalı") { Arayuz.Hata(this, "Bu hesap zaten kapalı."); return; }
                    if (await SilmeIslemi.SilAsync(this, db => new PersonelSilici(db, Oturum.Kullanici!), s.Id)) await YenileAsync();
                })),
                ("", Arayuz.Dugme("Veritabanını yedekle", 200, async (d, _) => await YedekleAsync((SimpleButton)d!)))
            ]);

        _gorunum = Arayuz.Izgara(_izgara);
        if (yonetici) Controls.Add(Arayuz.Bolum("Kullanıcılar", _izgara));
        Controls.Add(Giris.Form(DockStyle.Left, 340, alanlar.ToArray()));
        Controls.Add(baslik);
    }

    private static TextEdit Gizli() { var t = new TextEdit(); t.Properties.UseSystemPasswordChar = true; return t; }

    private static string RolAdi(KullaniciRolu r) => YetkiProfili.RolAdi(r);

    public override async Task YenileAsync()
    {
        if (Oturum.Kullanici?.Rol != KullaniciRolu.Yonetici) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            _izgara.DataSource = (await db.Kullanicilar.AsNoTracking().OrderBy(k => k.KullaniciAdi).ToListAsync())
                .Select(k => new Satir(k.Id, k.KullaniciAdi, k.AdSoyad, RolAdi(k.Rol), k.AktifMi ? "Açık" : "Kapalı",
                    k.SonGirisTarihi?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? "-")).ToList();
            Arayuz.Sutunlar(_gorunum, (nameof(Satir.Kullanici), "Kullanıcı", 120), (nameof(Satir.AdSoyad), "Ad soyad", 0),
                (nameof(Satir.Rol), "Rol", 130), (nameof(Satir.Durum), "Durum", 70), (nameof(Satir.SonGiris), "Son giriş", 130));
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task YedekleAsync(SimpleButton dugme)
    {
        using var pencere = new SaveFileDialog { Filter = "PostgreSQL yedeği|*.dump", FileName = $"depo-yedek-{DateTime.Now:yyyyMMdd-HHmm}.dump" };
        if (pencere.ShowDialog(FindForm()) != DialogResult.OK) return;
        dugme.Enabled = false;
        try
        {
            var bayt = await VeritabaniYedegi.AlAsync(pencere.FileName);
            XtraMessageBox.Show(FindForm(), $"Yedek alındı ({bayt / 1048576.0:0.#} MB):\n{pencere.FileName}", "Tamam");
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
        finally { dugme.Enabled = true; }
    }

    private async Task IslemAsync(Func<DepoDbContext, Task<Sonuc>> islem)
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = await islem(db);
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
            _eski.Text = _yeni.Text = _sifre.Text = _kod.Text = _ad.Text = "";
            XtraMessageBox.Show(FindForm(), sonuc.Mesaj.Length > 0 ? sonuc.Mesaj : "Kaydedildi.", "Tamam");
            await YenileAsync();
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private sealed record Satir(int Id, string Kullanici, string AdSoyad, string Rol, string Durum, string SonGiris);
}
