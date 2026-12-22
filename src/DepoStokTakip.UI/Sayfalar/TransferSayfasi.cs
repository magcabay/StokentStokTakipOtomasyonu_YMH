using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>
/// Depolar arası transfer tek ekranda: solda dört seçimle yeni transfer (iplik, nereden, nereye, kg),
/// sağda açık transferler ve seçili satır için tek "sıradaki adım" düğmesi.
/// </summary>
public class TransferSayfasi : Sayfa
{
    private readonly GridControl _izgara = new(), _oneriIzgara = new();
    private readonly GridView _liste, _oneri;
    private readonly LabelControl _durum, _aciklama = new() { AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly ComboBoxEdit _urun = Giris.Liste(), _nereden = Giris.Liste(), _nereye = Giris.Liste();
    private readonly SpinEdit _kg = Giris.Sayi();
    private readonly SimpleButton _adim, _reddet;
    private List<KaynakAdayi> _adaylar = [];
    private bool _dolduruluyor;
    private static bool Merkez => Oturum.Profil.TumDepolar;

    public override string Baslik => "Depolar arası transfer";

    /// <summary>Genel merkez her deponun adımını yapabilir; diğerleri yalnız kendi deposunun bağlamıyla çalışır.</summary>
    private static DepoDbContext Db() => Merkez ? DbBaglanti.TumDepolar() : DbBaglanti.Olustur();

    public TransferSayfasi()
    {
        _durum = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_durum);
        baslik.Controls.Add(Etiket(Baslik, Gorunum.BaslikFont));

        // ---- Yeni transfer paneli ----
        var alanlar = new List<(string, Control)>
        {
            ("1) Hangi iplik?", _urun), ("2) Nereden? (stoğu olan depolar, yakından uzağa)", _nereden),
            ("3) Nereye?", _nereye), ("4) Kaç kg?", _kg)
        };
        if (Merkez) alanlar.Add(("", Arayuz.Birincil(Arayuz.Dugme("Hemen aktar", 280, async (_, _) => await YeniAsync(hemen: true)))));
        var istek = Arayuz.Dugme(Merkez ? "Yalnız istek aç" : "Transfer isteği aç", 280, async (_, _) => await YeniAsync(false));
        alanlar.Add(("", Merkez ? istek : Arayuz.Birincil(istek)));
        var form = Giris.Form(DockStyle.Top, 320, alanlar.ToArray());
        form.Height = Gorunum.O(Merkez ? 390 : 340);
        _aciklama.Dock = DockStyle.Top;
        _aciklama.Appearance.Font = Gorunum.KartEtiketFont;
        _aciklama.Appearance.ForeColor = Gorunum.Ikincil;
        _aciklama.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _aciklama.Text = Merkez ? "Hemen aktar: stok kaynaktan düşer, hedefe girer.\r\nİstek aç: sevk ve teslim adımları sonra yapılır."
            : "İsteği açınca kaynak depo sevk eder, mal gelince siz teslim alırsınız.";
        var sol = new Panel { Dock = DockStyle.Left, Width = Gorunum.O(340), BackColor = Color.Transparent, Padding = new Padding(0, 0, Gorunum.O(10), 0) };
        sol.Controls.Add(_aciklama);
        sol.Controls.Add(form);
        _urun.SelectedIndexChanged += async (_, _) => await KaynaklariYukleAsync();
        _nereye.SelectedIndexChanged += async (_, _) => await KaynaklariYukleAsync();

        // ---- Listeler ----
        var sekmeler = new XtraTabControl { Dock = DockStyle.Fill };
        _liste = Arayuz.Izgara(_izgara, "Henüz transfer yok");
        _adim = Arayuz.Birincil(Arayuz.Dugme("Sıradaki adım", 240, async (_, _) => await SiradakiAsync()));
        _reddet = Arayuz.Dugme("İsteği reddet", 120, async (_, _) => await ReddetAsync());
        _liste.FocusedRowObjectChanged += (_, _) => AdimDugmesiniAyarla();
        Sekme(sekmeler, "Transferler", Arayuz.Bolum("Satırı seçin, sıradaki adım düğmesine basın", _izgara),
            Arayuz.Cubuk(52, _adim, _reddet,
                Arayuz.Dugme("Listeyi yazdır", 120, (_, _) => Baski.Onizle(this, _izgara, "Depolar arası transfer listesi", Oturum.Depo?.Ad ?? "", imza: true))));

        _oneri = Arayuz.Izgara(_oneriIzgara, "Dengelenecek stok yok");
        _oneri.OptionsView.ShowAutoFilterRow = true;
        Sekme(sekmeler, "Eksik stok önerileri", Arayuz.Bolum("Asgarinin altındaki depoya, fazlası olan en yakın depodan", _oneriIzgara),
            Arayuz.Cubuk(52, Arayuz.Birincil(Arayuz.Dugme(Merkez ? "Seçili öneriyi hemen aktar" : "Seçili öneri için istek aç", 250, async (_, _) => await OneridenAsync()))));

        Controls.Add(SekmeSeridi.Kapla(sekmeler));
        Controls.Add(sol);
        Controls.Add(baslik);
    }

    private static void Sekme(XtraTabControl t, string ad, params Control[] icerik)
    {
        var s = t.TabPages.Add(ad);
        s.Padding = new Padding(Gorunum.O(8));
        s.Controls.AddRange(icerik);
    }

    public override async Task YenileAsync()
    {
        if (Oturum.Depo is not { } depo) return;
        try
        {
            await using var db = Db();
            if (_urun.Properties.Items.Count == 0)
            {
                _dolduruluyor = true;
                Giris.Doldur(_urun, (await db.Urunler.AsNoTracking().Where(u => u.AktifMi).OrderBy(u => u.Ad).ToListAsync()).Select(u => new Secenek(u.Id, u.Ad)));
                Giris.Doldur(_nereye, Oturum.Depolar.Select(d => new Secenek(d.Id, d.Ad)));
                Giris.Sec(_nereye, depo.Id);
                _nereye.Enabled = Merkez;
                _dolduruluyor = false;
            }
            var servis = new DepoTransferServisi(db);
            var liste = await servis.ListeAsync(depo.Id);
            _izgara.DataSource = liste;
            Arayuz.Sutunlar(_liste, (nameof(TransferSatiri.Durum), "Durum", 85), (nameof(TransferSatiri.Kaynak), "Nereden", 85),
                (nameof(TransferSatiri.Hedef), "Nereye", 85), (nameof(TransferSatiri.Iplik), "İplik", 0), (nameof(TransferSatiri.Kg), "Kg", 60),
                (nameof(TransferSatiri.Siradaki), "Sırada", 165), (nameof(TransferSatiri.Tarih), "Tarih", 80));
            var oneriler = await servis.OnerilerAsync(Merkez ? null : depo.Id);
            _oneriIzgara.DataSource = oneriler;
            Arayuz.Sutunlar(_oneri, (nameof(DengeOnerisi.Hedef), "Eksik depo", 95), (nameof(DengeOnerisi.Iplik), "İplik", 0),
                (nameof(DengeOnerisi.HedefStok), "Stok kg", 65), (nameof(DengeOnerisi.Asgari), "Asgari", 65), (nameof(DengeOnerisi.Kaynak), "Kaynak", 95),
                (nameof(DengeOnerisi.Kg), "Öneri kg", 70), (nameof(DengeOnerisi.MesafeKm), "Km", 50));
            _durum.Text = $"{depo.Ad} · {liste.Count(t => t.DurumKodu is TransferDurumu.Istendi or TransferDurumu.Yolda)} açık transfer · {oneriler.Count} öneri";
            AdimDugmesiniAyarla();
            await KaynaklariYukleAsync();
        }
        catch (Exception ex) { _durum.Text = "Veriler yüklenemedi: " + ex.GetBaseException().Message; }
    }

    private async Task KaynaklariYukleAsync()
    {
        if (_dolduruluyor || Giris.Deger<int>(_urun) == 0 || Giris.Deger<int>(_nereye) == 0) return;
        try
        {
            await using var db = Db();
            _adaylar = await new DepoTransferServisi(db).KaynakAdaylariAsync(Giris.Deger<int>(_urun), Giris.Deger<int>(_nereye));
            Giris.Doldur(_nereden, _adaylar.Select(a => new Secenek(a.DepoId, $"{a.Il} · {a.Kg:#,##0} kg var · {a.Km} km")));
        }
        catch (Exception ex) { _durum.Text = "Kaynak depolar okunamadı: " + ex.GetBaseException().Message; }
    }

    private async Task YeniAsync(bool hemen)
    {
        var aday = _adaylar.FirstOrDefault(a => a.DepoId == Giris.Deger<int>(_nereden));
        if (aday is null) { Arayuz.Hata(this, "Bu ipliğin stoğu başka bir depoda yok."); return; }
        if (_kg.Value <= 0) { Arayuz.Hata(this, "Kaç kg aktarılacağını yazın (4. kutu)."); return; }
        var (urun, hedef, kg) = (Giris.Deger<int>(_urun), Giris.Deger<int>(_nereye), _kg.Value);
        var hedefAdi = Oturum.Depolar.First(d => d.Id == hedef).Il;
        if (!Arayuz.Onay(this, $"{aday.Il} → {hedefAdi}\n{kg:#,##0.##} kg {_urun.Text}\n\n{(hemen ? "Stok hemen aktarılsın mı?" : "Transfer isteği açılsın mı?")}")) return;
        if (await CalistirAsync(s => hemen ? s.HemenAktarAsync(aday.DepoId, hedef, urun, kg, Oturum.Kullanici?.Id)
                : s.IsteAsync(aday.DepoId, hedef, urun, kg, Oturum.Kullanici?.Id)))
            _kg.Value = 0;
    }

    private TransferSatiri? Secili() => _liste.GetFocusedRow() as TransferSatiri;

    /// <summary>Düğme, seçili transferde sırada ne varsa onu yazar; başka deponun işiyse kapalıdır.</summary>
    private void AdimDugmesiniAyarla()
    {
        var t = Secili();
        var (metin, yapan) = t?.DurumKodu switch
        {
            TransferDurumu.Istendi => ($"Sevk et ({t.Kaynak} gönderir)", t.KaynakDepoId),
            TransferDurumu.Yolda => ($"Teslim al ({t.Hedef} alır)", t.HedefDepoId),
            _ => ("Yapılacak adım yok", 0)
        };
        _adim.Text = metin;
        _adim.Enabled = yapan != 0 && (Merkez || yapan == Oturum.Depo?.Id);
        _reddet.Enabled = t?.DurumKodu == TransferDurumu.Istendi;
    }

    private async Task SiradakiAsync()
    {
        if (Secili() is not { } t) return;
        var sevk = t.DurumKodu == TransferDurumu.Istendi;
        if (!Arayuz.Onay(this, $"{t.Kaynak} → {t.Hedef}: {t.Kg:#,##0.##} kg {t.Iplik}\n\n{(sevk ? $"Sevk edilsin mi? Stok {t.Kaynak} deposundan düşer." : $"Teslim alınsın mı? Stok {t.Hedef} deposuna girer.")}")) return;
        await CalistirAsync(s => sevk ? s.SevkEtAsync(t.Id, Oturum.Kullanici?.Id) : s.TeslimAlAsync(t.Id, Oturum.Kullanici?.Id));
    }

    private async Task ReddetAsync()
    {
        if (Secili() is { } t && Arayuz.Onay(this, $"{t.No} reddedilsin mi?")) await CalistirAsync(s => s.ReddetAsync(t.Id));
    }

    private async Task OneridenAsync()
    {
        if (_oneri.GetFocusedRow() is not DengeOnerisi o || !Arayuz.Onay(this, $"{o.Kaynak} → {o.Hedef}: {o.Kg:#,##0} kg {o.Iplik}\n\n{(Merkez ? "Hemen aktarılsın mı?" : "Transfer isteği açılsın mı?")}")) return;
        await CalistirAsync(s => Merkez ? s.HemenAktarAsync(o.KaynakDepoId, o.HedefDepoId, o.UrunId, o.Kg, Oturum.Kullanici?.Id)
            : s.IsteAsync(o.KaynakDepoId, o.HedefDepoId, o.UrunId, o.Kg, Oturum.Kullanici?.Id));
    }

    private async Task<bool> CalistirAsync(Func<DepoTransferServisi, Task<Sonuc>> islem)
    {
        try
        {
            await using var db = Db();
            var sonuc = await islem(new DepoTransferServisi(db));
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return false; }
            await YenileAsync();
            _durum.Text = "✔ " + sonuc.Mesaj;
            return true;
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); return false; }
    }
}
