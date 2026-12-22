using DepoStokTakip.Business.Lokasyon;
using DepoStokTakip.Business.Stok;
using Microsoft.EntityFrameworkCore;
using DepoStokTakip.DataAccess;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using Microsoft.Web.WebView2.WinForms;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Depo yerleşiminden otomatik üretilen 3D görünüm (WebView2 + three.js).</summary>
public class Depo3BSayfasi : Sayfa
{
    private readonly LabelControl _ozet;
    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };

    public override string Baslik => "3D depo";

    /// <summary>Başka ekrandan "3D'de göster" istenirse açılışta bu metin aranır.</summary>
    public static string? AramaIstegi { get; set; }

    private readonly HashSet<int> _degisen = new();
    private readonly System.Windows.Forms.Timer _biriktir = new() { Interval = 700 };

    public Depo3BSayfasi()
    {
        _biriktir.Tick += async (_, _) => await CanliGuncelleAsync();
        StokHareketServisi.GozlerDegisti += GozDegisti;
        _ozet = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_ozet);
        baslik.Controls.Add(Etiket("3D depo", Gorunum.BaslikFont));
        var cubuk = Arayuz.Cubuk(52, Arayuz.Dugme("Yenile", 90, async (_, _) => await YenileAsync()));

        Controls.Add(_web);
        Controls.Add(cubuk);
        Controls.Add(baslik);
    }

    /// <summary>"bul:A-01-2-1" ile gelindiğinde göz sahnede aranır; sahne henüz yükleniyorsa arama açılışa bırakılır.</summary>
    public override async void SuzgecUygula(string suzgec)
    {
        if (!suzgec.StartsWith("bul:")) return;
        AramaIstegi = suzgec[4..];
        await YenileAsync();
    }

    private void GozDegisti(IReadOnlyList<int> gozler)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() => { _degisen.UnionWith(gozler); _biriktir.Stop(); _biriktir.Start(); });
    }

    /// <summary>Sahneyi baştan kurmadan yalnız değişen gözleri yeniler.</summary>
    private async Task CanliGuncelleAsync()
    {
        _biriktir.Stop();
        if (_web.CoreWebView2 is null || _degisen.Count == 0) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var idler = _degisen.ToList();
            _degisen.Clear();
            var kodlar = (await db.Gozler.Where(g => idler.Contains(g.Id)).Select(g => g.Kod).ToListAsync()).ToHashSet();
            var yeni = (await new Depo3BServisi(db).GozlerAsync()).Where(g => kodlar.Contains(g.Kod)).ToList();
            if (yeni.Count > 0) await _web.CoreWebView2.ExecuteScriptAsync($"window.guncelle && guncelle({WebSayfa.JsonYaz(yeni)})");
        }
        catch (Exception ex) { _ozet.Text = "Canlı güncelleme yapılamadı: " + ex.GetBaseException().Message; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { StokHareketServisi.GozlerDegisti -= GozDegisti; _biriktir.Dispose(); }
        base.Dispose(disposing);
    }

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var gozler = await new Depo3BServisi(db).GozlerAsync();
            _ozet.Text = $"{gozler.Count} göz · {gozler.Count(g => g.Icerik.Count > 0)} dolu · bir göze tıklayınca içeriği görünür";

            await WebSayfa.GosterAsync(_web, "Web.depo3b.html", gozler, AramaIstegi ?? "");
            AramaIstegi = null;
        }
        catch (Exception ex) { _ozet.Text = "3D görünüm açılamadı: " + ex.GetBaseException().Message; }
    }
}
