using DepoStokTakip.Business.Kartlar;
using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Silme;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Cariler;
using DepoStokTakip.Entities.Ortak;
using DepoStokTakip.Entities.Urunler;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>
/// Kart ekranlarının ortak tabanı: solda liste, sağda form, Yeni / Kaydet / Sil.
/// Alt sınıflar yalnızca listeyi, formu ve kayıt işini anlatır (şablon metot).
/// </summary>
public abstract class KartSayfasi : Sayfa
{
    private readonly GridControl _izgara = new();
    private readonly LabelControl _durum;
    protected readonly GridView Gorunumu;
    private readonly string _baslik;
    private bool _kuruldu;

    protected KartSayfasi(string baslik)
    {
        _baslik = baslik;
        _durum = Etiket("Listeden kart seçip düzenleyin veya Yeni'ye basın.", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        Gorunumu = Arayuz.Izgara(_izgara);
        Gorunumu.OptionsView.ShowAutoFilterRow = true;
    }

    public override string Baslik => _baslik;

    protected abstract (string Etiket, Control Kutu)[] Alanlar();
    protected abstract Task<System.Collections.IList> ListeAsync(DepoDbContext db);
    protected abstract void Sutunlar();
    protected abstract void FormaYaz(object? kart);
    /// <summary>Alt sınıfın araç çubuğuna eklediği düğmeler (ör. içe aktarma).</summary>
    protected virtual Control[] EkDugmeler() => [];
    protected void DurumYaz(string metin, Color renk) { _durum.Text = metin; _durum.Appearance.ForeColor = renk; }
    protected abstract Task<Sonuc> KaydetAsync(DepoDbContext db, object? secili);
    /// <summary>Bu kart türünün silme kuralı.</summary>
    protected abstract IKayitSilici Silici(DepoDbContext db);

    private async Task SilAsync(object? kart)
    {
        if (kart is not BaseEntity k) { Arayuz.Hata(this, "Önce listeden bir kayıt seçin."); return; }
        if (await SilmeIslemi.SilAsync(this, Silici, k.Id)) await YenileAsync();
    }

    private object? _secili;

    private void Kur()
    {
        _kuruldu = true;
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_durum);
        baslik.Controls.Add(Etiket(_baslik, Gorunum.BaslikFont));
        var cubuk = Arayuz.Cubuk(52,
            Arayuz.Dugme("Yeni", 90, (_, _) => { _secili = null; FormaYaz(null); }),
            Arayuz.Birincil(Arayuz.Dugme("Kaydet", 110, async (_, _) => await IslemAsync(db => KaydetAsync(db, _secili)))),
            Arayuz.Dugme("Sil", 70, async (_, _) => await SilAsync(_secili)),
            Arayuz.Dugme("Pasif kayıtlar", 120, async (_, _) =>
            {
                if (await SilmeIslemi.GeriAlAsync(this, Silici, "Pasif kayıtlar")) await YenileAsync();
            }));
        cubuk.Controls.Add(Arayuz.Dugme("Geçmiş", 90, async (_, _) =>
        {
            try { await GecmisGorunumu.GosterAsync(this, _secili); }
            catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
        }));
        cubuk.Controls.AddRange(EkDugmeler());
        Gorunumu.FocusedRowObjectChanged += (_, _) => { _secili = Gorunumu.GetFocusedRow(); FormaYaz(_secili); };
        SatirEylemleri.Bagla(Gorunumu, o =>
        [
            new SatirEylemi("Değişiklik geçmişi", () => GecmisGorunumu.GosterAsync(this, o)),
            new SatirEylemi("Sil", () => SilAsync(o), Ayrac: true)
        ]);
        Controls.Add(Arayuz.Bolum("Kayıtlar", _izgara));
        Controls.Add(Giris.Form(DockStyle.Right, 330, Alanlar()));
        Controls.Add(cubuk);
        Controls.Add(baslik);
    }

    public override async Task YenileAsync()
    {
        if (!_kuruldu) Kur();
        try
        {
            await using var db = DbBaglanti.Olustur();
            _izgara.DataSource = await ListeAsync(db);
            Sutunlar();
            _secili = Gorunumu.GetFocusedRow();
            FormaYaz(_secili);
        }
        catch (Exception ex) { _durum.Text = ex.GetBaseException().Message; }
    }

    private async Task IslemAsync(Func<DepoDbContext, Task<Sonuc>> islem)
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = await islem(db);
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
            _durum.Text = sonuc.Mesaj;
            await YenileAsync();
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }
}

public class IplikKartSayfasi : KartSayfasi
{
    private readonly TextEdit _sku = Giris.Metin("PA-3001-P"), _barkod = Giris.Metin("boş bırakılırsa üretilir"),
        _numara = Giris.Metin("30/1"), _harman = Giris.Metin("%100 Pamuk"), _renk = Giris.Metin("Ham");
    private readonly ComboBoxEdit _grup = Giris.Liste(), _sistem = Giris.Liste<NumaraSistemi>(),
        _egirme = Giris.Liste<EgirmeTipi>(e => new IplikUrunu { EgirmeTipi = e }.EgirmeAdi);
    private readonly SpinEdit _bobin = Giris.Sayi(50), _koli = Giris.Sayi(200), _fiyat = Giris.Sayi(), _min = Giris.Sayi(), _max = Giris.Sayi();

    private readonly PictureEdit _foto = new() { Height = Gorunum.O(150) };
    private string? _fotoYolu;

    public IplikKartSayfasi() : base("İplik kartları") { }

    protected override Control[] EkDugmeler() =>
    [
        Arayuz.Dugme("Excel'den içe aktar", 150, async (_, _) => await IceAktarAsync()),
        Arayuz.Dugme("Şablon", 90, (_, _) =>
        {
            using var p = new SaveFileDialog { Filter = "CSV (Excel)|*.csv", FileName = "iplik-sablonu.csv" };
            if (p.ShowDialog(FindForm()) == DialogResult.OK) File.WriteAllText(p.FileName, IplikIceAktarici.Sablon, new System.Text.UTF8Encoding(true));
        })
    ];

    /// <summary>Excel'de "CSV (noktalı virgülle ayrılmış)" olarak kaydedilmiş iplik listesini yükler.</summary>
    private async Task IceAktarAsync()
    {
        using var p = new OpenFileDialog { Filter = "CSV (Excel)|*.csv|Tüm dosyalar|*.*" };
        if (p.ShowDialog(FindForm()) != DialogResult.OK) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            using var okuyucu = new StreamReader(p.FileName, System.Text.Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            var sonuc = await new IplikIceAktarici(db).IceAktarAsync(okuyucu);
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
            DurumYaz(sonuc.Mesaj, sonuc.Veri!.Hatalar.Count > 0 ? Gorunum.Dikkat : Gorunum.Normal);
            if (sonuc.Veri.Hatalar.Count > 0) Arayuz.Hata(this, string.Join(Environment.NewLine, sonuc.Veri.Hatalar.Take(15)));
            await YenileAsync();
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private void FotoGoster(string? yol)
    {
        _fotoYolu = yol;
        _foto.Image?.Dispose();
        _foto.Image = yol is not null && File.Exists(yol) ? Image.FromStream(new MemoryStream(File.ReadAllBytes(yol))) : null;
    }

    private SimpleButton FotoDugmesi() => Arayuz.Dugme("Fotoğraf seç", 130, (_, _) =>
    {
        using var d = new OpenFileDialog { Filter = "Resim|*.jpg;*.jpeg;*.png" };
        if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
        var klasor = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "depoStokTakip", "foto");
        Directory.CreateDirectory(klasor);
        var hedef = Path.Combine(klasor, $"{Guid.NewGuid():N}{Path.GetExtension(d.FileName)}");
        File.Copy(d.FileName, hedef);
        FotoGoster(hedef);
    });

    protected override (string, Control)[] Alanlar() =>
    [
        ("Kod", _sku), ("Barkod", _barkod), ("Elyaf grubu", _grup), ("Numara sistemi", _sistem), ("Numara", _numara),
        ("Harman", _harman), ("Eğirme", _egirme), ("Renk", _renk), ("Bobin ağırlığı (kg)", _bobin), ("Kolideki bobin", _koli),
        ("Birim fiyat (₺/kg)", _fiyat), ("Asgari stok (kg)", _min), ("Azami stok (kg)", _max),
        ("", FotoDugmesi()), ("", _foto)
    ];

    protected override async Task<System.Collections.IList> ListeAsync(DepoDbContext db)
    {
        Giris.Doldur(_grup, (await db.Kategoriler.AsNoTracking().OrderBy(k => k.Ad).ToListAsync()).Select(k => new Secenek(k.Id, k.Ad)));
        return await db.Urunler.AsNoTracking().OfType<IplikUrunu>().Where(u => u.AktifMi).OrderBy(u => u.Sku).ToListAsync();
    }

    protected override void Sutunlar() => Arayuz.Sutunlar(Gorunumu, (nameof(IplikUrunu.Sku), "Kod", 100),
        (nameof(IplikUrunu.Ad), "İplik", 0), (nameof(IplikUrunu.Barkod), "Barkod", 125), (nameof(IplikUrunu.MinStok), "Min. kg", 70));

    protected override void FormaYaz(object? kart)
    {
        var u = kart as IplikUrunu ?? new IplikUrunu();
        _sku.Text = u.Sku; _barkod.Text = u.Barkod; _numara.Text = u.Numara; _harman.Text = u.Harman; _renk.Text = u.Renk;
        if (u.KategoriId != 0) Giris.Sec(_grup, u.KategoriId);
        Giris.Sec(_sistem, u.NumaraSistemi); Giris.Sec(_egirme, u.EgirmeTipi);
        _bobin.Value = u.BobinKg; _koli.Value = u.KolidekiBobin; _fiyat.Value = u.BirimFiyat; _min.Value = u.MinStok; _max.Value = u.MaxStok;
        FotoGoster(u.FotografYolu);
    }

    protected override async Task<Sonuc> KaydetAsync(DepoDbContext db, object? secili)
    {
        var id = (secili as IplikUrunu)?.Id ?? 0;
        var u = id == 0 ? new IplikUrunu { EnCm = 17, BoyCm = 17, YukseklikCm = 16, AgirlikKg = 1 }
            : await db.Urunler.OfType<IplikUrunu>().FirstAsync(x => x.Id == id);
        u.Sku = _sku.Text; u.Barkod = _barkod.Text; u.Numara = _numara.Text; u.Harman = _harman.Text;
        u.Renk = _renk.Text.Trim().Length == 0 ? "Ham" : _renk.Text.Trim();
        u.KategoriId = Giris.Deger<int>(_grup);
        u.NumaraSistemi = Giris.Deger<NumaraSistemi>(_sistem); u.EgirmeTipi = Giris.Deger<EgirmeTipi>(_egirme);
        u.BobinKg = _bobin.Value; u.KolidekiBobin = (int)_koli.Value; u.BirimFiyat = _fiyat.Value; u.MinStok = _min.Value; u.MaxStok = _max.Value;
        u.FotografYolu = _fotoYolu;
        return await new KartServisi(db).IplikKaydetAsync(u);
    }

    protected override IKayitSilici Silici(DepoDbContext db) => new UrunSilici(db);
}

public class CariKartSayfasi : KartSayfasi
{
    private readonly ComboBoxEdit _tur = Giris.Liste([new Secenek("T", "Tedarikçi"), new Secenek("M", "Müşteri")]);
    private readonly TextEdit _kod = Giris.Metin("T006"), _unvan = Giris.Metin(), _sehir = Giris.Metin(), _ulke = Giris.Metin("Türkiye"),
        _telefon = Giris.Metin(), _eposta = Giris.Metin(), _adres = Giris.Metin();
    private readonly SpinEdit _sure = Giris.Sayi(365);

    public CariKartSayfasi() : base("Cari kartlar") { }

    protected override (string, Control)[] Alanlar() =>
    [
        ("Tür", _tur), ("Kod", _kod), ("Ünvan", _unvan), ("Şehir", _sehir), ("Ülke", _ulke), ("Telefon", _telefon),
        ("E-posta", _eposta), ("Adres", _adres), ("Tedarik süresi (gün, tedarikçi)", _sure)
    ];

    protected override async Task<System.Collections.IList> ListeAsync(DepoDbContext db) =>
        await db.Cariler.AsNoTracking().Where(c => c.AktifMi).OrderBy(c => c.Kod).ToListAsync();

    protected override void Sutunlar() => Arayuz.Sutunlar(Gorunumu, (nameof(Cari.Kod), "Kod", 70), (nameof(Cari.Unvan), "Ünvan", 0),
        (nameof(Cari.CariTuruAdi), "Tür", 90), (nameof(Cari.Sehir), "Şehir", 120));

    protected override void FormaYaz(object? kart)
    {
        var c = kart as Cari;
        _tur.Enabled = c is null;
        Giris.Sec(_tur, c is Musteri ? "M" : "T");
        _kod.Text = c?.Kod; _unvan.Text = c?.Unvan; _sehir.Text = c?.Sehir; _ulke.Text = c?.Ulke ?? "Türkiye";
        _telefon.Text = c?.Telefon; _eposta.Text = c?.Eposta; _adres.Text = c?.Adres;
        _sure.Value = (c as Tedarikci)?.OrtalamaTedarikSuresiGun ?? 7;
    }

    protected override async Task<Sonuc> KaydetAsync(DepoDbContext db, object? secili)
    {
        var id = (secili as Cari)?.Id ?? 0;
        Cari c = id != 0 ? await db.Cariler.FirstAsync(x => x.Id == id) : Giris.Deger<string>(_tur) == "M" ? new Musteri() : new Tedarikci();
        c.Kod = _kod.Text; c.Unvan = _unvan.Text; c.Sehir = _sehir.Text; c.Ulke = _ulke.Text;
        c.Telefon = _telefon.Text; c.Eposta = _eposta.Text; c.Adres = _adres.Text;
        if (c is Tedarikci t) t.OrtalamaTedarikSuresiGun = (int)_sure.Value;
        return await new KartServisi(db).CariKaydetAsync(c);
    }

    protected override IKayitSilici Silici(DepoDbContext db) => new CariSilici(db);
}
