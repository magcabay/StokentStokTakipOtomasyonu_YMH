using DepoStokTakip.Business.Guvenlik;
using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Terminal;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;

namespace DepoStokTakip.UI.Formlar;

/// <summary>
/// Ayrı, telefon boyutunda el terminali. Her pencerenin kendi kullanıcısı ve deposu vardır;
/// aynı anda birkaç operatör için birden fazla açılabilir. Giriş → ana menü → iş akışı.
/// </summary>
public class TerminalPenceresi : XtraForm
{
    private static int _sayac;
    private readonly Panel _ekran = new() { Dock = DockStyle.Fill };
    private Kullanici? _kullanici;
    private int? _depoId;
    private TerminalAkisi? _akis;

    public TerminalPenceresi()
    {
        Text = $"El terminali {++_sayac}";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(Gorunum.O(380), Math.Min(Gorunum.O(700), Screen.PrimaryScreen!.WorkingArea.Height - Gorunum.O(60)));
        var alan = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(Math.Max(0, alan.Right - Width - Gorunum.O(20) - (_sayac - 1) % 4 * Gorunum.O(120)), alan.Top + Gorunum.O(10));
        Padding = new Padding(Gorunum.O(14));
        Appearance.BackColor = Color.FromArgb(31, 36, 48);   // cihaz gövdesi
        Appearance.Options.UseBackColor = true;
        _ekran.BackColor = Gorunum.KartZemin;
        _ekran.Padding = new Padding(Gorunum.O(12));
        Controls.Add(_ekran);
        GirisEkrani();
    }

    private DepoDbContext Db()
    {
        var db = DbBaglanti.Olustur();
        db.AktifDepoId = _depoId;
        return db;
    }

    /// <summary>Ekrandaki parçaları yukarıdan aşağı sıralar.</summary>
    private void Goster(params Control[] parcalar)
    {
        var eskiler = _ekran.Controls.Cast<Control>().ToList();
        _ekran.Controls.Clear();
        foreach (var e in eskiler) BeginInvokeGuvenli(e.Dispose);
        foreach (var p in parcalar.Reverse())
        {
            if (p.Dock != DockStyle.Fill) p.Dock = DockStyle.Top;
            _ekran.Controls.Add(p);
        }
        // Dolgu parça en son yerleşsin
        foreach (var p in parcalar.Where(p => p.Dock == DockStyle.Fill)) p.BringToFront();
    }

    private void BeginInvokeGuvenli(Action is_) { if (IsHandleCreated) BeginInvoke(is_); else is_(); }

    private static LabelControl Yazi(string metin, Font font, int yukseklik, Color? renk = null)
    {
        var l = new LabelControl { Text = metin, AutoSizeMode = LabelAutoSizeMode.None, Height = Gorunum.O(yukseklik) };
        l.Appearance.Font = font;
        l.Appearance.ForeColor = renk ?? Gorunum.Metin;
        l.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        l.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;
        l.Appearance.Options.UseTextOptions = true;
        return l;
    }

    private static Control Aralikli(Control c, int yukseklik)
    {
        var p = new Panel { Height = Gorunum.O(yukseklik + 8), Padding = new Padding(0, 0, 0, Gorunum.O(8)), BackColor = Color.Transparent };
        c.Dock = DockStyle.Fill;
        p.Controls.Add(c);
        return p;
    }

    private static Control Buyuk(string metin, int yukseklik, EventHandler tikla, bool birincil = false)
    {
        var d = Arayuz.Dugme(metin, 100, tikla);
        d.Appearance.Font = Gorunum.BolumBaslikFont;
        d.Appearance.Options.UseFont = true;
        if (birincil) Arayuz.Birincil(d);
        return Aralikli(d, yukseklik);
    }

    private void GirisEkrani(string mesaj = "")
    {
        _kullanici = null; _akis = null;
        var ad = new TextEdit(); ad.Properties.NullValuePrompt = "Kullanıcı adı"; ad.Properties.Appearance.Font = Gorunum.BolumBaslikFont;
        var sifre = new TextEdit(); sifre.Properties.NullValuePrompt = "Şifre"; sifre.Properties.UseSystemPasswordChar = true; sifre.Properties.Appearance.Font = Gorunum.BolumBaslikFont;
        async Task Gir()
        {
            try
            {
                await using var db = DbBaglanti.TumDepolar();
                var s = await new GirisServisi(db).GirisYapAsync(ad.Text, sifre.Text);
                if (!s.Basarili) { Hata(); GirisEkrani(s.Mesaj); return; }
                _kullanici = s.Veri!;
                _depoId = _kullanici.DepoId ?? Oturum.Depo?.Id;
                Menu();
            }
            catch (Exception ex) { GirisEkrani(ex.GetBaseException().Message); }
        }
        sifre.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await Gir(); } };
        Goster(Yazi(Business.Ortak.Uygulama.Ad.ToUpper() + " TERMİNAL", Gorunum.BaslikFont, 60), Yazi("Operatör girişi", Gorunum.AltBaslikFont, 34, Gorunum.Ikincil),
            Aralikli(ad, 36), Aralikli(sifre, 36), Buyuk("Giriş yap", 48, async (_, _) => await Gir(), birincil: true),
            Yazi(mesaj, Gorunum.AltBaslikFont, 70, Gorunum.Kritik));
        BeginInvokeGuvenli(() => ad.Focus());
    }

    private void Menu()
    {
        _akis = null;
        var profil = YetkiProfili.Icin(_kullanici!);
        var id = _kullanici!.Id;
        (string Ad, string Sayfa, Func<TerminalAkisi> Yarat)[] isler =
        [
            ("Mal kabul", "giris", () => new KabulAkisi(id)), ("Yerleştirme", "stok", () => new YerlestirmeAkisi(id)),
            ("Toplama", "cikis", () => new ToplamaAkisi(id)), ("Transfer", "stok", () => new TransferAkisi(id)),
            ("Sayım", "sayim", () => new SayimAkisi(id)), ("Ürün / göz sorgu", "terminal", () => new SorguAkisi())
        ];
        var parcalar = new List<Control> { Yazi(_kullanici.AdSoyad, Gorunum.BolumBaslikFont, 30), Yazi("Ne yapacaksınız?", Gorunum.AltBaslikFont, 34, Gorunum.Ikincil) };
        parcalar.AddRange(isler.Where(i => profil.Gorur(i.Sayfa)).Select(i => Buyuk(i.Ad, 52, async (_, _) => await BaslatAsync(i.Yarat()))));
        parcalar.Add(Buyuk("Çıkış", 36, (_, _) => GirisEkrani()));
        Goster(parcalar.ToArray());
    }

    private async Task BaslatAsync(TerminalAkisi akis)
    {
        _akis = akis;
        try { await using var db = Db(); await akis.BaslatAsync(db); AkisEkrani(null); }
        catch (Exception ex) { AkisEkrani(Sonuc.Hata(ex.GetBaseException().Message)); }
    }

    private void AkisEkrani(Sonuc? son)
    {
        if (_akis is not { } akis) return;
        var barkod = new TextEdit(); barkod.Properties.NullValuePrompt = "Okut / yaz + Enter"; barkod.Properties.Appearance.Font = new Font("Segoe UI", 15f);
        async Task Okut()
        {
            if (string.IsNullOrWhiteSpace(barkod.Text)) return;
            var girdi = barkod.Text;
            barkod.Enabled = false;
            Sonuc sonuc;
            try
            {
                await using var db = Db();
                sonuc = await akis.OkutAsync(db, girdi);
                if (!sonuc.Basarili) await new LogServisi(db).YazAsync(_kullanici?.Id, "Hatalı okutma", $"{girdi}: {sonuc.Mesaj}");
            }
            catch (Exception ex) { sonuc = Sonuc.Hata(ex.GetBaseException().Message); }
            if (IsDisposed || _akis != akis) return;
            if (!sonuc.Basarili) Hata(); else System.Media.SystemSounds.Asterisk.Play();
            AkisEkrani(sonuc);
        }
        barkod.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await Okut(); } };

        var talimat = Yazi(akis.Talimat, new Font("Segoe UI Semibold", 13f), 100);
        talimat.Dock = DockStyle.Fill;
        var geri = Buyuk("← Ana menü", 36, (_, _) => Menu());
        var ornek = Buyuk("Örnek okut (deneme)", 40, async (_, _) =>
        {
            try { await using var db = Db(); barkod.Text = await akis.OrnekAsync(db); barkod.Focus(); await Okut(); }
            catch (Exception ex) { AkisEkrani(Sonuc.Hata(ex.GetBaseException().Message)); }
        });
        var serit = Yazi(son?.Mesaj ?? "", Gorunum.AltBaslikFont, 58, Color.White);
        serit.Appearance.BackColor = son is { Basarili: false } ? Color.FromArgb(198, 40, 40) : Color.FromArgb(46, 125, 50);
        serit.Appearance.Options.UseBackColor = true;
        serit.Padding = new Padding(Gorunum.O(8));
        var parcalar = new List<Control> { Yazi(akis.Ad, Gorunum.BaslikFont, 52) };
        if (son is { Mesaj.Length: > 0 }) parcalar.Add(Aralikli(serit, 58)); else serit.Dispose();
        parcalar.AddRange([Aralikli(barkod, 40), ornek, geri, talimat]);
        Goster(parcalar.ToArray());
        BeginInvokeGuvenli(() => barkod.Focus());
    }

    /// <summary>Hatalı okutma: uyarı sesi ve cihazın titremesi.</summary>
    private async void Hata()
    {
        System.Media.SystemSounds.Hand.Play();
        var ilk = Location;
        for (var i = 0; i < 8 && !IsDisposed; i++)
        {
            Location = new Point(ilk.X + (i % 2 == 0 ? 7 : -7), ilk.Y);
            await Task.Delay(30);
        }
        if (!IsDisposed) Location = ilk;
    }
}
