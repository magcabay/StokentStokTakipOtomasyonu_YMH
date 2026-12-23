using DepoStokTakip.Business.Terminal;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.Entities.Urunler;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>
/// El terminali: barkod okut (gerçek okuyucu klavye gibi yazıp Enter basar), lotları gör,
/// göze taşı, karantinaya al, koli etiketi bas. Sağda denemek için örnek barkodlu iplikler.
/// </summary>
public class TerminalSayfasi : Sayfa
{
    private readonly TextEdit _barkod = new() { Dock = DockStyle.Top }, _hedef = new() { Dock = DockStyle.Fill };
    private readonly LabelControl _bilgi = new() { Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None };
    private readonly GridControl _lotIzgara = new(), _ornekIzgara = new();
    private readonly GridView _lotlar, _ornekler;
    private IplikUrunu? _urun;
    private TerminalAkisi? _akis;   // null: sorgu modu
    private readonly ComboBoxEdit _mod = Giris.Liste([new Secenek("S", "Sorgu / transfer"), new Secenek("T", "Toplama"), new Secenek("K", "Mal kabul"), new Secenek("Y", "Sayım")]);

    public override string Baslik => "El terminali";

    public TerminalSayfasi()
    {
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(Etiket("Barkod okutun veya sağdaki listeden çift tıklayın", Gorunum.AltBaslikFont, Gorunum.Ikincil));
        baslik.Controls.Add(Etiket("El terminali", Gorunum.BaslikFont));

        _barkod.Properties.NullValuePrompt = "Barkod okutun + Enter";
        _barkod.Properties.Appearance.Font = new Font("Segoe UI", 14f);
        _barkod.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await OkutAsync(_barkod.Text);
        };
        _bilgi.Height = Gorunum.O(112);
        _bilgi.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _bilgi.Appearance.Font = Gorunum.AltBaslikFont;
        _bilgi.Padding = new Padding(2, 8, 2, 4);

        _lotlar = Arayuz.Izgara(_lotIzgara, "Henüz barkod okutulmadı");

        var tasi = Arayuz.Dugme("Göze taşı", 110, async (_, _) => await TasiAsync());
        tasi.Dock = DockStyle.Right;
        _hedef.Properties.NullValuePrompt = "Hedef göz (örn. B-02-1-1)";
        var tasima = Arayuz.Panel(DockStyle.Bottom, 36);
        tasima.Controls.Add(_hedef);
        tasima.Controls.Add(tasi);

        var karantina = Arayuz.Dugme("Bozuk iplik: lotu karantinaya al", 100, async (_, _) => await KarantinaAsync());
        karantina.Dock = DockStyle.Bottom;
        karantina.Height = Gorunum.O(42);
        karantina.Appearance.BackColor = Color.FromArgb(200, 55, 55);
        karantina.Appearance.ForeColor = Color.White;
        karantina.Appearance.Options.UseBackColor = karantina.Appearance.Options.UseForeColor = true;
        var etiket = Arayuz.Birincil(Arayuz.Dugme("Koli etiketlerini yazdır", 100, (_, _) => UrunEtiketi()));
        etiket.Dock = DockStyle.Bottom;
        etiket.Height = Gorunum.O(42);

        var ekran = new PanelControl { Dock = DockStyle.Fill, Padding = new Padding(Gorunum.O(10)) };
        ekran.Controls.Add(_lotIzgara);
        ekran.Controls.Add(_bilgi);
        ekran.Controls.Add(_barkod);
        _mod.Dock = DockStyle.Top;
        ekran.Controls.Add(_mod);
        _mod.SelectedIndexChanged += async (_, _) =>
        {
            _akis = Giris.Deger<string>(_mod) switch
            {
                "T" => new ToplamaAkisi(Oturum.Kullanici?.Id), "K" => new KabulAkisi(Oturum.Kullanici?.Id),
                "Y" => new SayimAkisi(Oturum.Kullanici?.Id), _ => null
            };
            var sorgu = _akis is null;
            _lotIzgara.Visible = tasima.Visible = karantina.Visible = etiket.Visible = sorgu;
            _bilgi.Dock = sorgu ? DockStyle.Top : DockStyle.Fill;
            if (sorgu) { _bilgi.Height = Gorunum.O(112); _bilgi.Appearance.Font = Gorunum.AltBaslikFont; _bilgi.Appearance.ForeColor = Gorunum.Metin; _bilgi.Text = ""; }
            else
            {
                _bilgi.Appearance.Font = new Font("Segoe UI Semibold", 13f);
                _bilgi.BringToFront();
                await AkisAsync(null);
            }
            _barkod.Focus();
        };
        ekran.Controls.Add(tasima);
        ekran.Controls.Add(karantina);
        ekran.Controls.Add(etiket);

        // Cihaz gövdesi
        var cihaz = new Panel
        {
            Dock = DockStyle.Left, Width = Gorunum.O(430),
            Padding = new Padding(Gorunum.O(18), Gorunum.O(40), Gorunum.O(34), Gorunum.O(34)), BackColor = Color.Transparent
        };
        cihaz.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var govde = new Rectangle(1, 1, cihaz.Width - Gorunum.O(18), cihaz.Height - 3);
            using var yol = Gorunum.Yuvarlak(govde, Gorunum.O(26));
            using var koyu = new SolidBrush(Color.FromArgb(31, 36, 48));
            e.Graphics.FillPath(koyu, yol);
            TextRenderer.DrawText(e.Graphics, Business.Ortak.Uygulama.Ad.ToUpper() + " TERMİNAL  ●", Gorunum.KartEtiketFont,
                new Rectangle(govde.X, govde.Y, govde.Width, Gorunum.O(40)), Color.FromArgb(180, 190, 210),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            using var tetik = new SolidBrush(Color.FromArgb(245, 170, 40));
            e.Graphics.FillEllipse(tetik, govde.X + govde.Width / 2 - Gorunum.O(30), govde.Bottom - Gorunum.O(27), Gorunum.O(60), Gorunum.O(18));
        };
        cihaz.Controls.Add(ekran);

        _ornekler = Arayuz.Izgara(_ornekIzgara);
        _ornekler.DoubleClick += async (_, _) => { if (_ornekler.GetFocusedRow() is IplikUrunu u) await OkutAsync(u.Barkod); };
        var tumu = Arayuz.Cubuk(52, Arayuz.Birincil(Arayuz.Dugme("Ayrı terminal penceresi aç", 220, (_, _) => new Formlar.TerminalPenceresi().Show(FindForm()))),
            Arayuz.Dugme("Tüm ürün etiketlerini yazdır", 230, (_, _) =>
        {
            if (_ornekIzgara.DataSource is List<IplikUrunu> l)
                Baski.Etiketler(this, l.Select(u => new EtiketBilgisi(u.Ad, $"Kod {u.Sku} · bobin {u.BobinKg:0.##} kg", $"Koli {u.KoliKg:0.#} kg", u.Barkod)).ToList());
        }));

        var sag = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        sag.Controls.Add(Arayuz.Bolum("Örnek barkodlu iplikler (çift tık = okut)", _ornekIzgara));
        sag.Controls.Add(tumu);

        Controls.Add(sag);
        Controls.Add(cihaz);
        Controls.Add(baslik);
    }

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            _ornekIzgara.DataSource = await db.Urunler.AsNoTracking().OfType<IplikUrunu>().Where(u => u.AktifMi).OrderBy(u => u.Sku).ToListAsync();
            Arayuz.Sutunlar(_ornekler, (nameof(IplikUrunu.Sku), "Kod", 100), (nameof(IplikUrunu.Ad), "İplik", 0), (nameof(IplikUrunu.Barkod), "Barkod", 130));
            if (_urun is not null) await OkutAsync(_urun.Barkod);
        }
        catch (Exception ex) { _bilgi.Text = ex.GetBaseException().Message; }
    }

    public async Task OkutAsync(string kod)
    {
        if (string.IsNullOrWhiteSpace(kod)) return;
        if (_akis is not null) { await AkisAsync(kod); return; }
        try
        {
            await using var db = DbBaglanti.Olustur();
            _urun = await new StokSorguServisi(db).BarkodlaBulAsync(kod) as IplikUrunu;
            if (_urun is null)
            {
                _lotIzgara.DataSource = null;
                _bilgi.Text = $"'{kod}' barkodu bulunamadı.";
                System.Media.SystemSounds.Hand.Play();
                return;
            }
            var dagilim = await new StokSorguServisi(db).GozDagilimiAsync(_urun.Id);
            var toplam = dagilim.Sum(d => d.Miktar);
            _bilgi.Text = $"{_urun.Ad}{Environment.NewLine}Kod {_urun.Sku} · {_urun.Renk} · koli {_urun.KoliKg:0.#} kg{Environment.NewLine}" +
                          $"Stok {toplam:#,##0.##} kg · {_urun.BobinSayisi(toplam):N0} bobin";
            _lotIzgara.DataSource = dagilim;
            Arayuz.Sutunlar(_lotlar, (nameof(GozStokSatiri.GozKodu), "Göz", 90), (nameof(GozStokSatiri.LotNo), "Lot", 0), (nameof(GozStokSatiri.Miktar), "Kg", 70));
            _barkod.Text = "";
            _barkod.Focus();
        }
        catch (Exception ex) { _bilgi.Text = ex.GetBaseException().Message; }
    }

    private async Task AkisAsync(string? girdi)
    {
        if (_akis is not { } akis) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = girdi is null ? null : await akis.OkutAsync(db, girdi);
            if (girdi is null) await akis.BaslatAsync(db);
            _barkod.Text = "";
            if (sonuc is { Basarili: false }) await new DepoStokTakip.Business.Ortak.LogServisi(db).YazAsync(Oturum.Kullanici?.Id, "Hatalı okutma", $"{girdi}: {sonuc.Mesaj}");
            if (sonuc is { Basarili: false }) System.Media.SystemSounds.Hand.Play();
            else if (sonuc is not null) System.Media.SystemSounds.Asterisk.Play();
            _bilgi.Appearance.ForeColor = sonuc is { Basarili: false } ? Gorunum.Kritik : Gorunum.Metin;
            _bilgi.Text = (sonuc is { Mesaj.Length: > 0 } ? sonuc.Mesaj + Environment.NewLine + Environment.NewLine : "") + akis.Talimat;
        }
        catch (Exception ex) { _bilgi.Text = ex.GetBaseException().Message; }
    }

    private GozStokSatiri? Secili()
    {
        if (_urun is not null && _lotlar.GetFocusedRow() is GozStokSatiri s) return s;
        Arayuz.Hata(this, "Önce barkod okutup bir lot satırı seçin.");
        return null;
    }

    private async Task TasiAsync()
    {
        if (Secili() is not { } s) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var kod = _hedef.Text.Trim().ToUpperInvariant();
            var hedef = await db.Gozler.AsNoTracking().FirstOrDefaultAsync(g => g.Kod == kod || g.Barkod == kod);
            var kaynak = await db.Gozler.AsNoTracking().FirstAsync(g => g.Kod == s.GozKodu);
            if (hedef is null) { Arayuz.Hata(this, "Hedef göz bulunamadı."); return; }
            var sonuc = await new StokHareketServisi(db).UygulaAsync(new TransferHareketi
            {
                UrunId = _urun!.Id, LotNo = s.LotNo, Miktar = s.Miktar, KaynakGozId = kaynak.Id, HedefGozId = hedef.Id,
                KullaniciId = Oturum.Kullanici?.Id
            });
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
            _hedef.Text = "";
            await OkutAsync(_urun.Barkod);
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task KarantinaAsync()
    {
        if (Secili() is not { } s) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var servis = new KaliteServisi(db, new StokHareketServisi(db));
            var a = (await servis.LotAnaliziAsync(_urun!.Id, s.LotNo))!;
            var sevk = a.Sevkler.Count == 0 ? "Bu lottan sevkiyat yok."
                : "Sevk edilenler:" + Environment.NewLine + string.Join(Environment.NewLine, a.Sevkler.Select(x => $"  {x.Musteri}: {x.Miktar:N0} kg"));
            if (!Arayuz.Onay(this, $"{s.LotNo} lotunun {a.Serbest:N0} kg serbest stoğu karantinaya alınsın mı?{Environment.NewLine}{Environment.NewLine}{sevk}")) return;
            var sonuc = await servis.KarantinayaAlAsync(_urun.Id, s.LotNo, Oturum.Kullanici?.Id, "terminalden bozuk iplik bildirimi");
            if (!sonuc.Basarili) Arayuz.Hata(this, sonuc.Mesaj);
            else XtraMessageBox.Show(FindForm(), sonuc.Mesaj, "Karantina");
            await OkutAsync(_urun.Barkod);
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private void UrunEtiketi()
    {
        if (_urun is null || _lotIzgara.DataSource is not List<GozStokSatiri> { Count: > 0 } l)
        { Arayuz.Hata(this, "Önce stoğu olan bir iplik okutun."); return; }
        Baski.Etiketler(this, l.Select(s => new EtiketBilgisi(_urun.Ad, $"Göz {s.GozKodu} · {s.Miktar:#,##0.##} kg", $"LOT {s.LotNo}", _urun.Barkod)).ToList());
    }
}
