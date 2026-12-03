using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Depolar arası transfer istekleri ve fazla/eksik stok dengeleme önerileri.</summary>
public class TransferSayfasi : Sayfa
{
    private readonly GridControl _izgara = new(), _oneriIzgara = new();
    private readonly GridView _liste, _oneri;
    private readonly LabelControl _durum;

    public override string Baslik => "Depolar arası transfer";

    public TransferSayfasi()
    {
        _durum = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_durum);
        baslik.Controls.Add(Etiket(Baslik, Gorunum.BaslikFont));
        var sekmeler = new XtraTabControl { Dock = DockStyle.Fill };

        _liste = Arayuz.Izgara(_izgara, "Bu depoda transfer yok");
        Sekme(sekmeler, "Transferler", Arayuz.Bolum("İstek → kaynak depo sevk eder → hedef depo teslim alır", _izgara),
            Arayuz.Cubuk(52,
                Arayuz.Birincil(Arayuz.Dugme("Mal iste", 110, async (_, _) => await IsteAsync())),
                Arayuz.Dugme("Sevk et", 100, async (_, _) => await AdimAsync((s, id) => s.SevkEtAsync(id, Oturum.Kullanici?.Id), "sevk edilsin mi? Stok bu depodan düşer.")),
                Arayuz.Dugme("Teslim al", 110, async (_, _) => await AdimAsync((s, id) => s.TeslimAlAsync(id, Oturum.Kullanici?.Id), "teslim alınsın mı? Stok bu depoya girer.")),
                Arayuz.Dugme("Reddet", 90, async (_, _) => await AdimAsync((s, id) => s.ReddetAsync(id), "reddedilsin mi?")),
                Arayuz.Dugme("Listeyi yazdır", 130, (_, _) => Baski.Onizle(this, _izgara, "Depolar arası transfer listesi", Oturum.Depo?.Ad ?? "", imza: true))));

        _oneri = Arayuz.Izgara(_oneriIzgara, "Dengelenecek stok yok");
        _oneri.OptionsView.ShowAutoFilterRow = true;
        Sekme(sekmeler, "Dengeleme önerileri", Arayuz.Bolum("Asgarinin altındaki depoya, fazlası olan en yakın depodan", _oneriIzgara),
            Arayuz.Cubuk(52, Arayuz.Birincil(Arayuz.Dugme("Seçili öneri için istek aç", 210, async (_, _) => await OneridenAsync()))));

        Controls.Add(sekmeler);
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
            await using var db = DbBaglanti.Olustur();
            var servis = new DepoTransferServisi(db);
            var liste = await servis.ListeAsync(depo.Id);
            _izgara.DataSource = liste;
            Arayuz.Sutunlar(_liste, (nameof(TransferSatiri.No), "Transfer no", 240), (nameof(TransferSatiri.Yon), "Yön", 70),
                (nameof(TransferSatiri.Kaynak), "Kaynak", 110), (nameof(TransferSatiri.Hedef), "Hedef", 110), (nameof(TransferSatiri.Iplik), "İplik", 0),
                (nameof(TransferSatiri.Kg), "Kg", 70), (nameof(TransferSatiri.Durum), "Durum", 90), (nameof(TransferSatiri.Tarih), "Tarih", 90));
            // Genel merkez bütün depoların önerisini, diğerleri yalnız kendi deposununkini görür
            var oneriler = await servis.OnerilerAsync(Oturum.Profil.TumDepolar ? null : depo.Id);
            _oneriIzgara.DataSource = oneriler;
            Arayuz.Sutunlar(_oneri, (nameof(DengeOnerisi.Hedef), "Eksik depo", 110), (nameof(DengeOnerisi.Iplik), "İplik", 0),
                (nameof(DengeOnerisi.HedefStok), "Stok kg", 80), (nameof(DengeOnerisi.Asgari), "Asgari", 80), (nameof(DengeOnerisi.Kaynak), "Kaynak depo", 110),
                (nameof(DengeOnerisi.Kg), "Önerilen kg", 100), (nameof(DengeOnerisi.MesafeKm), "Km", 60));
            _durum.Text = $"{depo.Ad} · {liste.Count(t => t.Durum is "İstendi" or "Yolda")} açık transfer · {oneriler.Count} dengeleme önerisi";
        }
        catch (Exception ex) { _durum.Text = ex.GetBaseException().Message; }
    }

    private async Task AdimAsync(Func<DepoTransferServisi, int, Task<Sonuc>> adim, string soru)
    {
        if (_liste.GetFocusedRow() is not TransferSatiri t || !Arayuz.Onay(this, $"{t.No} · {t.Kg:#,##0.##} kg {t.Iplik}\n{soru}")) return;
        await CalistirAsync(s => adim(s, t.Id));
    }

    private async Task OneridenAsync()
    {
        if (_oneri.GetFocusedRow() is not DengeOnerisi o || !Arayuz.Onay(this, $"{o.Kaynak} → {o.Hedef}: {o.Kg:#,##0} kg {o.Iplik}\nTransfer isteği açılsın mı?")) return;
        await CalistirAsync(s => s.IsteAsync(o.KaynakDepoId, o.HedefDepoId, o.UrunId, o.Kg, Oturum.Kullanici?.Id));
    }

    private async Task CalistirAsync(Func<DepoTransferServisi, Task<Sonuc>> islem)
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = await islem(new DepoTransferServisi(db));
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
            await YenileAsync();
            _durum.Text = sonuc.Mesaj;
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task IsteAsync()
    {
        if (Oturum.Depo is not { } depo) return;
        await using var db = DbBaglanti.Olustur();
        var kaynak = Giris.Liste(Oturum.Depolar.Count > 0
            ? Oturum.Depolar.Where(d => d.Id != depo.Id).Select(d => new Secenek(d.Id, d.Ad)) : []);
        var urun = Giris.Liste((await db.Urunler.AsNoTracking().Where(u => u.AktifMi).OrderBy(u => u.Ad).ToListAsync()).Select(u => new Secenek(u.Id, u.Ad)));
        var kg = Giris.Sayi();
        var form = Giris.Form(DockStyle.Fill, 420, ("Hangi depodan", kaynak), ("İplik", urun), ("Miktar (kg)", kg));
        if (Pencere.Goster(this, $"Mal iste · {depo.Ad}", 460, 300, form, "İsteği aç", () =>
                new DepoTransferServisi(db).IsteAsync(Giris.Deger<int>(kaynak), depo.Id, Giris.Deger<int>(urun), kg.Value, Oturum.Kullanici?.Id)))
            await YenileAsync();
    }
}
