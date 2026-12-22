using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Sayim;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Stok düzeltme işleri üç sekmede: döngüsel sayım, müşteri iadesi, fire / hurda.</summary>
public class SayimSayfasi : Sayfa
{
    private readonly ComboBoxEdit _koridor = Giris.Liste();
    private readonly GridControl _sayimIzgara = new(), _fireIzgara = new();
    private readonly GridView _sayim, _fire;
    private readonly LabelControl _durum;
    private readonly TextEdit _iadeBarkod = Giris.Metin("Barkod veya kod"), _iadeLot = Giris.Metin("P26-0101"), _iadeNeden = Giris.Metin("ton farkı, hasarlı koli…");
    private readonly SpinEdit _iadeKg = Giris.Sayi(), _fireKg = Giris.Sayi();
    private readonly ComboBoxEdit _iadeMusteri = Giris.Liste(),
        _iadeKarar = Giris.Liste([new Secenek(false, "Kalite kontrole (karantina)"), new Secenek(true, "Sağlam, stoğa dönsün")]),
        _fireNeden = Giris.Liste<FireNedeni>(n => n switch { FireNedeni.Hasarli => "Hasarlı", FireNedeni.SktGecti => "SKT geçti", FireNedeni.Kayip => "Kayıp", FireNedeni.Bozuldu => "Bozuldu / nemlendi", _ => "Diğer" });
    private int _oturumId;

    public override string Baslik => "Sayım, iade ve fire";

    public SayimSayfasi()
    {
        _durum = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_durum);
        baslik.Controls.Add(Etiket(Baslik, Gorunum.BaslikFont));
        var sekmeler = new XtraTabControl { Dock = DockStyle.Fill };

        // Sayım
        _sayim = Arayuz.Izgara(_sayimIzgara, "Açık sayım yok. Koridor seçip sayım başlatın.");
        _sayim.OptionsBehavior.Editable = true;
        _sayim.CellValueChanged += async (_, e) =>
        {
            if (e.Column.FieldName != nameof(SayimSatir.Sayilan) || _sayim.GetRow(e.RowHandle) is not SayimSatir { Sayilan: { } kg } s) return;
            await IslemAsync(async db =>
            {
                var sonuc = await Sayac(db).SayAsync(s.Id, kg, Oturum.Kullanici?.Id);
                if (sonuc.Basarili && sonuc.Mesaj.Length > 0) XtraMessageBox.Show(FindForm(), sonuc.Mesaj, "İkinci sayım");
                return sonuc;
            }, yenile: false);
        };
        _koridor.Width = Gorunum.O(110);
        _koridor.Margin = new Padding(0, 4, 8, 0);
        var cubuk = Arayuz.Cubuk(52, _koridor,
            Arayuz.Dugme("Koridor say", 110, async (_, _) => await IslemAsync(db => Sayac(db).BaslatAsync(Giris.Deger<string>(_koridor) ?? ""))),
            Arayuz.Birincil(Arayuz.Dugme("Aylık sayım", 120, async (_, _) => await IslemAsync(db => Sayac(db).PlanBaslatAsync(SayimTipi.Aylik)))),
            Arayuz.Dugme("Yıllık sayım", 110, async (_, _) =>
            {
                if (Arayuz.Onay(this, "Deponun bütün stoğu sayıma açılsın mı?")) await IslemAsync(db => Sayac(db).PlanBaslatAsync(SayimTipi.Tam));
            }),
            Arayuz.Dugme("Farkları uygula", 130, async (_, _) =>
            {
                _sayim.CloseEditor(); _sayim.UpdateCurrentRow();
                if (_oturumId != 0 && Arayuz.Onay(this, "Girilen sayımlara göre stok düzeltilsin mi?"))
                    await IslemAsync(db => Sayac(db).TamamlaAsync(_oturumId, Oturum.Kullanici?.Id));
            }),
            Arayuz.Dugme("İptal et", 90, async (_, _) =>
            {
                if (_oturumId != 0 && Arayuz.Onay(this, "Açık sayım iptal edilsin mi?"))
                    await IslemAsync(async db => { await Sayac(db).KapatAsync(_oturumId, SayimDurumu.Iptal); return Sonuc.Tamam("Sayım iptal edildi."); });
            }),
            Arayuz.Dugme("Tutanak yazdır", 130, (_, _) => Baski.Onizle(this, _sayimIzgara, "Sayım tutanağı", _durum.Text, imza: true)));
        Sekme(sekmeler, "Sayım", Arayuz.Bolum("Sayılan kg sütununa gerçek miktarı yazın", _sayimIzgara), cubuk);

        // İade
        var iade = Giris.Form(DockStyle.Left, 420, ("İplik barkodu veya kodu", _iadeBarkod), ("Lot (parti)", _iadeLot), ("Miktar (kg)", _iadeKg),
            ("Müşteri", _iadeMusteri), ("Karar", _iadeKarar), ("İade nedeni", _iadeNeden),
            ("", Arayuz.Birincil(Arayuz.Dugme("İadeyi kabul et", 200, async (_, _) => await IslemAsync(db =>
                new IadeServisi(db, new StokHareketServisi(db)).KabulEtAsync(_iadeBarkod.Text, _iadeLot.Text, _iadeKg.Value,
                    Giris.Deger<int>(_iadeMusteri), Giris.Deger<bool>(_iadeKarar), _iadeNeden.Text, Oturum.Kullanici?.Id))))));
        Sekme(sekmeler, "Müşteri iadesi", iade);

        // Fire
        _fire = Arayuz.Izgara(_fireIzgara);
        _fire.OptionsView.ShowAutoFilterRow = true;
        var fireForm = Giris.Form(DockStyle.Right, 300, ("Düşülecek miktar (kg)", _fireKg), ("Neden", _fireNeden),
            ("", Arayuz.Birincil(Arayuz.Dugme("Fire olarak düş", 200, async (_, _) => await FireAsync()))));
        Sekme(sekmeler, "Fire / hurda", Arayuz.Bolum("Stok satırı seçin", _fireIzgara), fireForm);

        Controls.Add(SekmeSeridi.Kapla(sekmeler));
        Controls.Add(baslik);
    }

    private static void Sekme(XtraTabControl t, string ad, params Control[] icerik)
    {
        var s = t.TabPages.Add(ad);
        s.Padding = new Padding(Gorunum.O(8));
        s.Controls.AddRange(icerik);
    }

    private static SayimServisi Sayac(DepoDbContext db) => new(db, new StokHareketServisi(db));

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            Giris.Doldur(_koridor, (await db.Raflar.Select(r => r.Koridor).Distinct().OrderBy(k => k).ToListAsync()).Select(k => new Secenek(k, k + " koridoru")));
            Giris.Doldur(_iadeMusteri, (await db.Musteriler.AsNoTracking().Where(m => m.AktifMi).OrderBy(m => m.Unvan).ToListAsync()).Select(m => new Secenek(m.Id, m.Unvan)));

            var oturum = await Sayac(db).AcikOturumAsync();
            _oturumId = oturum?.Id ?? 0;
            _durum.Text = oturum is null ? "Açık sayım yok" : $"{oturum.SayimNo} · {oturum.Satirlar.Count(s => s.SayilanMiktar != null)}/{oturum.Satirlar.Count} satır sayıldı";
            _sayimIzgara.DataSource = oturum?.Satirlar.OrderBy(s => s.Goz!.Kod).Select(s => new SayimSatir
            { Id = s.Id, Goz = s.Goz!.Kod, Iplik = s.Urun!.Ad, Lot = s.LotNo, Sistem = s.SistemMiktari, Sayilan = s.SayilanMiktar,
              Not = s.IkinciSayimBekliyor ? "Tekrar say" : s.SayilanMiktar is null ? "" : "Sayıldı" }).ToList();
            if (oturum is not null)
            {
                Arayuz.Sutunlar(_sayim, (nameof(SayimSatir.Goz), "Göz", 100), (nameof(SayimSatir.Iplik), "İplik", 0), (nameof(SayimSatir.Lot), "Lot", 90),
                    (nameof(SayimSatir.Sistem), "Sistem kg", 90), (nameof(SayimSatir.Sayilan), "Sayılan kg", 100), (nameof(SayimSatir.Not), "Durum", 100));
                // Kör sayım: sayan personel sistemdeki miktarı görmez
                if (Oturum.Kullanici?.Rol == Entities.Kullanicilar.KullaniciRolu.Operator) _sayim.Columns[nameof(SayimSatir.Sistem)].Visible = false;
                foreach (DevExpress.XtraGrid.Columns.GridColumn c in _sayim.Columns) c.OptionsColumn.AllowEdit = c.FieldName == nameof(SayimSatir.Sayilan);
            }

            _fireIzgara.DataSource = (await db.StokKayitlari.AsNoTracking().Where(s => s.Miktar > 0)
                    .Select(s => new { s.UrunId, s.GozId, Goz = s.Goz!.Kod, Iplik = s.Urun!.Ad, Lot = s.LotNo, Kg = s.Miktar }).ToListAsync())
                .OrderBy(s => s.Goz).Select(s => new FireSatir(s.UrunId, s.GozId, s.Goz, s.Iplik, s.Lot, s.Kg)).ToList();
            Arayuz.Sutunlar(_fire, (nameof(FireSatir.Goz), "Göz", 100), (nameof(FireSatir.Iplik), "İplik", 0), (nameof(FireSatir.Lot), "Lot", 90), (nameof(FireSatir.Kg), "Kg", 80));
        }
        catch (Exception ex) { _durum.Text = ex.GetBaseException().Message; }
    }

    private async Task FireAsync()
    {
        if (_fire.GetFocusedRow() is not FireSatir s) return;
        if (!Arayuz.Onay(this, $"{s.Goz} · {s.Lot} satırından {_fireKg.Value:#,##0.##} kg fire düşülsün mü?")) return;
        await IslemAsync(async db => await new StokHareketServisi(db).UygulaAsync(new FireHareketi
        {
            UrunId = s.UrunId, GozId = s.GozId, LotNo = s.Lot, Miktar = _fireKg.Value, Neden = Giris.Deger<FireNedeni>(_fireNeden), KullaniciId = Oturum.Kullanici?.Id
        }));
    }

    private async Task IslemAsync(Func<DepoDbContext, Task<Sonuc>> islem, bool yenile = true)
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = await islem(db);
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
            if (!yenile) return;
            if (sonuc.Mesaj.Length > 0) XtraMessageBox.Show(FindForm(), sonuc.Mesaj, "Tamam");
            await YenileAsync();
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private sealed class SayimSatir
    {
        public int Id { get; init; }
        public string Goz { get; init; } = "";
        public string Iplik { get; init; } = "";
        public string Lot { get; init; } = "";
        public decimal Sistem { get; init; }
        public decimal? Sayilan { get; set; }
        public string Not { get; init; } = "";
    }

    private sealed record FireSatir(int UrunId, int GozId, string Goz, string Iplik, string Lot, decimal Kg);
}
