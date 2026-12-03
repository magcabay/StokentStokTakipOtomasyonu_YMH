using System.Text.Json;
using DepoStokTakip.Business.Lojistik;
using DepoStokTakip.DataAccess;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using Microsoft.Web.WebView2.WinForms;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Açık sevkiyatların haritası (Leaflet + OpenStreetMap; internet gerekir).</summary>
public class HaritaSayfasi : Sayfa
{
    private readonly LabelControl _ozet;
    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };

    public override string Baslik => "Harita";

    public HaritaSayfasi()
    {
        _ozet = Etiket("", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_ozet);
        baslik.Controls.Add(Etiket("Sevkiyat haritası", Gorunum.BaslikFont));
        var cubuk = Arayuz.Cubuk(52, Arayuz.Dugme("Yenile", 90, async (_, _) => await YenileAsync()));
        Controls.Add(_web);
        Controls.Add(cubuk);
        Controls.Add(baslik);
    }

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sevkler = await new HaritaServisi(db).ListeAsync();
            _ozet.Text = $"{sevkler.Count} açık sevkiyat · konumlar çıkış ve tahmini varış zamanından hesaplanan benzetimdir (GPS değil)";
            await WebSayfa.GosterAsync(_web, "Web.harita.html", sevkler, depolar:
                Oturum.Depolar.Select(d => new { d.Ad, Konum = new[] { d.Enlem, d.Boylam }, Secili = d.Id == Oturum.Depo?.Id }));
        }
        catch (Exception ex) { _ozet.Text = "Harita açılamadı: " + ex.GetBaseException().Message; }
    }
}
