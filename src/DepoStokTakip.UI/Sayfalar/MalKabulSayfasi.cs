using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Urunler;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Barkod okut → miktar gir → Enter. Göz önerisini sistem yapar.</summary>
public class MalKabulSayfasi : Sayfa
{
    private readonly TextEdit _barkod = new();
    private readonly SpinEdit _miktar = new();
    private readonly TextEdit _lot = new();
    private readonly DateEdit _skt = new();
    private readonly LookUpEdit _tedarikci = new();
    private readonly LabelControl _urunBilgi, _sonucMetni;
    private readonly SimpleButton _kaydet;
    private readonly GridControl _izgara = new();
    private readonly GridView _gorunum;
    private readonly List<Satir> _yapilanlar = new();
    private Urun? _urun;
    private readonly List<EtiketBilgisi> _paletler = new();

    public override string Baslik => "Mal kabul";

    public MalKabulSayfasi()
    {
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(Etiket("Barkodu okutun, miktarı girip Enter'a basın. Uygun göz otomatik seçilir.",
            Gorunum.AltBaslikFont, Gorunum.Ikincil));
        baslik.Controls.Add(Etiket("Mal kabul", Gorunum.BaslikFont));

        _barkod.Properties.NullValuePrompt = "Barkod veya SKU";
        _barkod.Properties.Appearance.Font = Gorunum.BolumBaslikFont;
        _barkod.Properties.AutoHeight = false;
        _barkod.Height = Gorunum.O(36);
        _skt.EditValue = null;
        _miktar.Properties.MinValue = 0;
        _miktar.Properties.MaxValue = 1_000_000;
        _miktar.Properties.IsFloatValue = true;
        _skt.Properties.NullValuePrompt = "gg.aa.yyyy";
        _tedarikci.Properties.DisplayMember = "Unvan";
        _tedarikci.Properties.ValueMember = "Id";
        _tedarikci.Properties.NullText = "(isteğe bağlı)";
        _tedarikci.Properties.ShowHeader = false;
        _tedarikci.Properties.Columns.Add(new LookUpColumnInfo("Unvan"));

        _urunBilgi = Etiket("", Gorunum.AltBaslikFont);
        _sonucMetni = Etiket("", Gorunum.AltBaslikFont);
        _kaydet = Arayuz.Dugme("Kabul et ve yerleştir", 200, async (_, _) => await KaydetAsync());
        Arayuz.Birincil(_kaydet);
        _kaydet.Dock = DockStyle.Top;
        _kaydet.Height = Gorunum.O(42);
        _kaydet.Appearance.Font = Gorunum.BolumBaslikFont;
        _kaydet.Enabled = false;

        var form = Arayuz.Panel(DockStyle.Left, 380);
        form.Padding = new Padding(0, 0, 20, 0);
        // Dock=Top olduğu için ekranda üstte görünecek öğe en son eklenir
        var ogeler = new Control[]
        {
            Alan("İplik barkodu veya kodu", _barkod), Bosluk(_urunBilgi), Alan("Net ağırlık (kg)", _miktar), Alan("Lot (parti) numarası", _lot),
            Alan("Son kullanma tarihi", _skt), Alan("Tedarikçi", _tedarikci), Bosluk(_kaydet), Bosluk(Arayuz.Dugme("Son palet etiketini yazdır", 200, (_, _) =>
            {
                if (_paletler.Count == 0) Arayuz.Hata(this, "Önce bir mal kabul yapın.");
                else Baski.Etiketler(this, _paletler);
            })), Bosluk(_sonucMetni)
        };
        foreach (var o in ogeler.Reverse()) form.Controls.Add(o);

        _barkod.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await UrunBulAsync();
        };
        foreach (BaseEdit kutu in new BaseEdit[] { _miktar, _lot, _skt })
            kutu.KeyDown += async (_, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                await KaydetAsync();
            };

        _gorunum = Arayuz.Izgara(_izgara, "Bu oturumda henüz mal kabul yapılmadı");
        Controls.Add(Arayuz.Bolum("Bu oturumda yerleştirilenler", _izgara));
        Controls.Add(form);
        Controls.Add(baslik);
        Listele();
    }

    private static PanelControl Alan(string etiket, BaseEdit kutu)
    {
        var p = Arayuz.Panel(DockStyle.Top, 70);
        p.Padding = new Padding(0, 4, 0, 0);
        kutu.Dock = DockStyle.Top;
        p.Controls.Add(kutu);
        p.Controls.Add(Etiket(etiket, Gorunum.KartEtiketFont));
        return p;
    }

    private static PanelControl Bosluk(Control icerik)
    {
        var p = Arayuz.Panel(DockStyle.Top, 56);
        p.Padding = new Padding(0, 8, 0, 0);
        p.Controls.Add(icerik);
        return p;
    }

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var secili = _tedarikci.EditValue;
            _tedarikci.Properties.DataSource = await db.Tedarikciler.AsNoTracking().Where(t => t.AktifMi).OrderBy(t => t.Unvan).ToListAsync();
            _tedarikci.EditValue = secili;
        }
        catch (Exception ex) { Mesaj(ex.GetBaseException().Message, Gorunum.Kritik); }
        _barkod.Focus();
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
            _barkod.SelectAll();
            return;
        }
        _urunBilgi.Text = _urun is IplikUrunu ip ? $"{_urun.Ad} · koli {ip.KoliKg:0.#} kg ({ip.KolidekiBobin} bobin)" : $"{_urun.Ad} · {_urun.Birim}";
        _urunBilgi.Appearance.ForeColor = Gorunum.Normal;
        _lot.Enabled = _urun.LotTakibi;
        _skt.Enabled = _urun.SktTakibi;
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
            var servis = new MalKabulServisi(db, new StokHareketServisi(db), new AyniUrunYaninaStratejisi(db));
            var urun = await db.Urunler.FirstAsync(u => u.Id == _urun.Id);
            DateOnly? skt = urun.SktTakibi && _skt.EditValue is DateTime t ? DateOnly.FromDateTime(t) : null;
            var palet = $"PLT-{DateTime.Now:yyMMddHHmmss}";
            var sonuc = await servis.KabulEtAsync(urun, _miktar.Value, Oturum.Kullanici?.Id,
                urun.LotTakibi ? _lot.Text.Trim() : "", skt, _tedarikci.EditValue as int?, aciklama: "Palet " + palet);

            if (!sonuc.Basarili) { Mesaj(sonuc.Mesaj, Gorunum.Kritik); _kaydet.Enabled = true; return; }

            _yapilanlar.InsertRange(0, sonuc.Veri!.Select(p => new Satir
            {
                Saat = DateTime.Now.ToString("HH:mm"), Urun = urun.Ad, Goz = p.GozKodu, Miktar = p.Miktar
            }));
            Listele();
            _paletler.Clear();
            _paletler.Add(new EtiketBilgisi(urun.Ad, $"Göz {string.Join(", ", sonuc.Veri!.Select(p => p.GozKodu))} · {_miktar.Value:#,##0.##} kg",
                $"LOT {_lot.Text.Trim()} · {palet}", palet));
            Mesaj(sonuc.Mesaj, Gorunum.Normal);
            _urun = null;
            _barkod.Text = _lot.Text = _urunBilgi.Text = "";
            _skt.EditValue = null;
            _miktar.Value = 0;
            _barkod.Focus();
        }
        catch (Exception ex) { Mesaj(ex.GetBaseException().Message, Gorunum.Kritik); _kaydet.Enabled = true; }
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
