using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Güncel uyarılar (çift tıkla ilgili ekrana git) ve işlem kayıtları.</summary>
public class UyariSayfasi : Sayfa
{
    private readonly GridControl _uyariIzgara = new(), _logIzgara = new(), _izIzgara = new();
    private readonly GridView _uyari, _log, _iz;
    private readonly LabelControl _ozet;

    public override string Baslik => "Uyarılar ve kayıtlar";

    public UyariSayfasi()
    {
        _ozet = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_ozet);
        baslik.Controls.Add(Etiket(Baslik, Gorunum.BaslikFont));
        var sekmeler = new XtraTabControl { Dock = DockStyle.Fill };

        _uyari = Arayuz.Izgara(_uyariIzgara, "Uyarı yok, her şey yolunda");
        Arayuz.Rozet(_uyari, nameof(Uyari.Tur), o => o is Uyari u ? u.Seviye == UyariSeviyesi.Kritik ? Seviye.Kritik : Seviye.Dikkat : null);
        _uyari.DoubleClick += (_, _) => { if (_uyari.GetFocusedRow() is Uyari u) SayfayaGit(u.Sayfa); };
        Sekme(sekmeler, "Uyarılar", Arayuz.Bolum("Çift tıklayınca ilgili ekran açılır", _uyariIzgara));

        _log = Arayuz.Izgara(_logIzgara, "Kayıt yok");
        _log.OptionsView.ShowAutoFilterRow = true;
        Sekme(sekmeler, "İşlem kayıtları", Arayuz.Bolum("Kim, ne zaman, ne yaptı", _logIzgara),
            Arayuz.Cubuk(52, Arayuz.Dugme("Yazdır / PDF", 130, (_, _) => Baski.Onizle(this, _logIzgara, "İşlem kayıtları", "", imza: false))));


        _iz = Arayuz.Izgara(_izIzgara, "Henüz değişiklik izi yok");
        _iz.OptionsView.ShowAutoFilterRow = true;
        GecmisGorunumu.Renklendir(_iz);
        Sekme(sekmeler, "Değişiklik geçmişi", Arayuz.Bolum("Kart, sipariş ve sevkiyatlarda hangi alan neyden neye değişti", _izIzgara),
            Arayuz.Cubuk(52, Arayuz.Dugme("Yazdır / PDF", 130, (_, _) => Baski.Onizle(this, _izIzgara, "Değişiklik geçmişi", "", imza: false))));

        Controls.Add(SekmeSeridi.Kapla(sekmeler));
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
        try
        {
            await using var db = DbBaglanti.Olustur();
            var uyarilar = await new UyariServisi(db).ListeAsync();
            _ozet.Text = $"{uyarilar.Count(u => u.Seviye == UyariSeviyesi.Kritik)} kritik · {uyarilar.Count(u => u.Seviye == UyariSeviyesi.Dikkat)} dikkat";
            _uyariIzgara.DataSource = uyarilar;
            Arayuz.Sutunlar(_uyari, (nameof(Uyari.Tur), "Tür", 160), (nameof(Uyari.Mesaj), "Açıklama", 0));
            _logIzgara.DataSource = await new LogServisi(db).ListeAsync();
            Arayuz.Sutunlar(_log, (nameof(LogSatiri.Zaman), "Zaman", 140), (nameof(LogSatiri.Kullanici), "Kullanıcı", 160),
                (nameof(LogSatiri.Islem), "İşlem", 190), (nameof(LogSatiri.Detay), "Ayrıntı", 0));
            _log.Columns[nameof(LogSatiri.Zaman)].DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            _log.Columns[nameof(LogSatiri.Zaman)].DisplayFormat.FormatString = "dd.MM.yyyy HH:mm";
            _izIzgara.DataSource = await new DegisiklikServisi(db).SonAsync();
            GecmisGorunumu.Sutunlar(_iz, true);
        }
        catch (Exception ex) { _ozet.Text = ex.GetBaseException().Message; }
    }
}
