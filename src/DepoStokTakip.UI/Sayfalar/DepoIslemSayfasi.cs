using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Elle transfer, karantina kalite kararı ve depo yapısı.</summary>
public class DepoIslemSayfasi : Sayfa
{
    private readonly GridControl _stokIzgara = new(), _karantinaIzgara = new(), _gozIzgara = new();
    private readonly GridView _stok, _karantina, _goz;
    private readonly TextEdit _neden = Giris.Metin("İade / imha nedeni");
    /// <summary>Hedef göz: listeden seçilir (boş gözler önce) ya da kod/barkod yazılır.</summary>
    private readonly ComboBoxEdit _hedef = new();
    private readonly SpinEdit _kg = Giris.Sayi();
    private readonly ComboBoxEdit _tedarikci = Giris.Liste();
    private readonly LabelControl _durum;

    public override string Baslik => "Depo işlemleri";

    /// <summary>Son açık sekme hatırlanır; depo ekranındaki "İç yapı" düğmesi de bunu kullanır.</summary>
    public static int SonSekme { get; set; }
    public const int YapiSekmesi = 2;
    private readonly XtraTabControl _sekmeler = new() { Dock = DockStyle.Fill };

    public DepoIslemSayfasi()
    {
        _durum = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_durum);
        baslik.Controls.Add(Etiket(Baslik, Gorunum.BaslikFont));
        var sekmeler = _sekmeler;

        _hedef.Properties.NullValuePrompt = "Hedef göz (seçin veya okutun)";
        _hedef.Properties.AutoComplete = true;
        _hedef.Properties.DropDownRows = 14;
        _stok = Arayuz.Izgara(_stokIzgara, "Stok yok");
        _stok.OptionsView.ShowAutoFilterRow = true;
        _stok.FocusedRowObjectChanged += (_, _) => { if (_stok.GetFocusedRow() is StokSatiri s) _kg.Value = s.Kg; };
        Sekme(sekmeler, "Transfer", Arayuz.Bolum("Taşınacak stoğu seçin (üst satırdan süzebilirsiniz)", _stokIzgara),
            Cubuk((_hedef, 300), (_kg, 100), (Arayuz.Birincil(Arayuz.Dugme("Taşı", 110, async (_, _) =>
                await IslemAsync(_stok, (s, k) => s.TasiAsync(k, HedefKod(), _kg.Value, Oturum.Kullanici?.Id)))), 0)));

        _karantina = Arayuz.Izgara(_karantinaIzgara, "Karantinada mal yok");
        Sekme(sekmeler, "Karantina kararı", Arayuz.Bolum("Kalite kontrol bekleyen mal", _karantinaIzgara),
            Cubuk((Arayuz.Birincil(Arayuz.Dugme("Stoğa al", 100, async (_, _) =>
                    await IslemAsync(_karantina, (s, k) => s.StogaAlAsync(k, Oturum.Kullanici?.Id), "Mal sağlam kabul edilip stoğa alınsın mı?"))), 0),
                (_neden, 200), (_tedarikci, 210),
                (Arayuz.Dugme("Tedarikçiye iade", 140, async (_, _) => await IslemAsync(_karantina,
                    (s, k) => s.TedarikciyeIadeAsync(k, Giris.Deger<int>(_tedarikci), _neden.Text, Oturum.Kullanici?.Id), "Tedarikçiye iade edilsin mi?")), 0),
                (Arayuz.Dugme("İmha et", 90, async (_, _) => await IslemAsync(_karantina,
                    (s, k) => s.ImhaAsync(k, _neden.Text, Oturum.Kullanici?.Id), "Mal imha edilip stoktan düşülsün mü?")), 0)));

        _goz = Arayuz.Izgara(_gozIzgara, "Göz yok");
        _goz.OptionsView.ShowAutoFilterRow = true;
        _goz.OptionsSelection.MultiSelect = true;
        var yapi = new List<Control>
        {
            Arayuz.Dugme("Kilitle / aç", 120, async (_, _) =>
            {
                if (_goz.GetFocusedRow() is GozSatiri g) await CalistirAsync(s => s.KilitDegistirAsync(g.Id));
            }),
            Arayuz.Dugme("Seçili gözlerin etiketi", 190, (_, _) =>
            {
                var secili = _goz.GetSelectedRows().Select(h => _goz.GetRow(h)).OfType<GozSatiri>().ToList();
                if (secili.Count > 0) Baski.Etiketler(this, secili.Select(g => new EtiketBilgisi(g.Kod, g.Bolge, g.Tip, g.Barkod)).ToList());
            })
        };
        if (Oturum.Profil.PersonelEkler)   // depo yapısını yalnız müdür ve merkez değiştirir
        {
            yapi.Add(Arayuz.Birincil(Arayuz.Dugme("Koridor ekle", 130, async (_, _) => await KoridorAsync())));
            yapi.Add(Arayuz.Dugme("Koridor sil", 110, async (_, _) => await KoridorSilAsync()));
        }
        var yapiCubuk = Arayuz.Cubuk(52, yapi.ToArray());
        Sekme(sekmeler, "Depo yapısı", Arayuz.Bolum("Gözler", _gozIzgara), yapiCubuk);

        sekmeler.SelectedTabPageIndex = SonSekme;
        sekmeler.SelectedPageChanged += (_, _) => SonSekme = sekmeler.SelectedTabPageIndex;
        Controls.Add(SekmeSeridi.Kapla(sekmeler));
        Controls.Add(baslik);
    }

    /// <summary>Listeden seçilen satırın başındaki göz kodu; elle yazılan kod/barkod olduğu gibi gider.</summary>
    private string HedefKod() => _hedef.Text.Split('·')[0].Trim();

    private static FlowLayoutPanel Cubuk(params (Control Oge, int Genislik)[] ogeler)
    {
        foreach (var (o, g) in ogeler)
            if (g > 0) { o.Width = Gorunum.O(g); o.Margin = new Padding(0, 4, 8, 0); }
        return Arayuz.Cubuk(52, ogeler.Select(o => o.Oge).ToArray());
    }

    private static void Sekme(XtraTabControl t, string ad, params Control[] icerik)
    {
        var s = t.TabPages.Add(ad);
        s.Padding = new Padding(Gorunum.O(8));
        s.Controls.AddRange(icerik);
    }

    private static DepoIslemServisi Servis(DepoDbContext db) => new(db, new StokHareketServisi(db));

    public override async Task YenileAsync()
    {
        _sekmeler.SelectedTabPageIndex = SonSekme;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var s = Servis(db);
            _stokIzgara.DataSource = await s.StoklarAsync(false);
            _karantinaIzgara.DataSource = await s.StoklarAsync(true);
            foreach (var v in new[] { _stok, _karantina })
                Arayuz.Sutunlar(v, (nameof(StokSatiri.Goz), "Göz", 110), (nameof(StokSatiri.Iplik), "İplik", 0),
                    (nameof(StokSatiri.Lot), "Lot", 100), (nameof(StokSatiri.Kg), "Kg", 90));
            var gozler = await s.GozlerAsync();
            _gozIzgara.DataSource = gozler;
            // Kilitli gözler listede yok; boş gözler önce, sonra dolu olanlar
            _hedef.Properties.Items.Clear();
            foreach (var g in gozler.Where(g => g.Durum != "Kilitli").OrderBy(g => g.Durum == "Boş" ? 0 : 1).ThenBy(g => g.Kod))
                _hedef.Properties.Items.Add($"{g.Kod} · {g.Durum.ToLowerInvariant()}{(g.Kg > 0 ? $" ({g.Kg:#,##0} kg)" : "")} · {g.Bolge}");
            Arayuz.Sutunlar(_goz, (nameof(GozSatiri.Kod), "Göz", 110), (nameof(GozSatiri.Bolge), "Bölge", 0), (nameof(GozSatiri.Tip), "Tip", 100),
                (nameof(GozSatiri.Barkod), "Barkod", 120), (nameof(GozSatiri.Kg), "Kg", 90), (nameof(GozSatiri.Durum), "Durum", 90));
            Giris.Doldur(_tedarikci, (await db.Tedarikciler.AsNoTracking().Where(t => t.AktifMi).OrderBy(t => t.Unvan).ToListAsync())
                .Select(t => new Secenek(t.Id, t.Unvan)));
        }
        catch (Exception ex) { _durum.Text = ex.GetBaseException().Message; }
    }

    private async Task IslemAsync(GridView v, Func<DepoIslemServisi, StokSatiri, Task<Sonuc>> islem, string? onay = null)
    {
        if (v.GetFocusedRow() is not StokSatiri k || (onay is not null && !Arayuz.Onay(this, $"{k.Goz} · {k.Iplik} · {k.Kg:#,##0.##} kg\n{onay}"))) return;
        await CalistirAsync(s => islem(s, k));
    }

    private async Task CalistirAsync(Func<DepoIslemServisi, Task<Sonuc>> islem)
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = await islem(Servis(db));
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
            await YenileAsync();
            _durum.Text = sonuc.Mesaj;
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task KoridorSilAsync()
    {
        await using var db = DbBaglanti.Olustur();
        var koridor = Giris.Liste((await db.Raflar.AsNoTracking().Select(r => r.Koridor).Distinct().OrderBy(k => k).ToListAsync()).Select(k => new Secenek(k, k)));
        if (Pencere.Goster(this, "Koridor sil", 420, 170, Giris.Form(DockStyle.Fill, 380, ("Yalnız hiç mal konmamış koridor silinir", koridor)), "Koridoru sil",
                () => Servis(db).KoridorSilAsync(Giris.Deger<string>(koridor) ?? "")))
            await YenileAsync();
    }

    private async Task KoridorAsync()
    {
        await using var db = DbBaglanti.Olustur();
        var bolge = Giris.Liste((await db.Bolgeler.AsNoTracking().OrderBy(b => b.Id).ToListAsync()).Select(b => new Secenek(b.Id, b.Ad)));
        var harf = Giris.Metin("örn. E");
        var raf = Giris.Sayi(20); raf.Value = 4;
        var kat = Giris.Sayi(6); kat.Value = 3;
        var goz = Giris.Sayi(10); goz.Value = 3;
        if (Pencere.Goster(this, "Yeni koridor", 420, 390, Giris.Form(DockStyle.Fill, 380, ("Bölge", bolge), ("Koridor harfi", harf),
                ("Raf sayısı", raf), ("Kat sayısı", kat), ("Kattaki göz", goz)), "Koridoru oluştur",
                () => Servis(db).KoridorEkleAsync(Giris.Deger<int>(bolge), harf.Text, (int)raf.Value, (int)kat.Value, (int)goz.Value)))
            await YenileAsync();
    }
}
