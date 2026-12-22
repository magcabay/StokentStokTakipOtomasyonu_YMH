using System.Text.Json;
using System.Text.RegularExpressions;
using DepoStokTakip.Business.Asistan;
using DepoStokTakip.DataAccess;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Web.WebView2.WinForms;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>
/// Depo asistanı sohbeti. Cevabı yerel model üretir; GEMINI_API_KEY tanımlanırsa aynı ekran Gemini ile çalışır
/// (strateji: ekran yalnız <see cref="IAsistan"/> arayüzünü bilir).
/// </summary>
public class AsistanSayfasi : Sayfa
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    /// <summary>Ekrandaki bir ileti; adları sohbet.html ile ortaktır.</summary>
    private sealed record Ileti(string Metin, bool Ben = false, bool Hata = false, string? Ekran = null, string? Konum = null, IReadOnlyList<string>? Oneriler = null);

    /// <summary>Kullanıcının süren sohbeti: tema değişip sayfa yeniden kurulunca kaybolmaz, başka kullanıcıya geçmez.</summary>
    private sealed class Sohbet
    {
        public int? KullaniciId { get; init; }
        public List<Ileti> Iletiler { get; } = [];
        public SohbetHafizasi Hafiza { get; } = new();
    }

    private static Sohbet _sohbet = new();

    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };
    private readonly LabelControl _hata = Etiket("", Gorunum.AltBaslikFont, Gorunum.Kritik);
    private bool _cevapBekleniyor;

    public override string Baslik => "Asistan";

    private static string? Anahtar =>
        Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY", EnvironmentVariableTarget.User);

    public AsistanSayfasi()
    {
        if (_sohbet.KullaniciId != Oturum.Kullanici?.Id) SohbetiSifirla();
        _hata.Visible = false;
        Controls.Add(_web);
        Controls.Add(_hata);
        WebSayfa.GitDinle(_web, SayfayaGit);
        WebSayfa.MesajDinle(_web, async m => await MesajAsync(m));
    }

    private static void SohbetiSifirla() => _sohbet = new Sohbet { KullaniciId = Oturum.Kullanici?.Id };

    public override async Task YenileAsync()
    {
        try
        {
            await WebSayfa.GosterVeyaGuncelleAsync(_web, "Web.sohbet.html", new
            {
                mod = string.IsNullOrWhiteSpace(Anahtar)
                    ? "Yerel model · internet gerekmez, veriler bu bilgisayardan çıkmaz"
                    : "Gemini bağlı · sorunuz ve araç sonuçları Google'a gider",
                gecmis = _sohbet.Iletiler
            });
            _hata.Visible = false;
        }
        catch (Exception ex)
        {
            _hata.Text = "Asistan yüklenemedi: " + ex.GetBaseException().Message;
            _hata.Visible = true;
        }
    }

    private async Task MesajAsync(JsonElement m)
    {
        if (m.TryGetProperty("yeni", out _)) { SohbetiSifirla(); return; }
        if (!m.TryGetProperty("soru", out var s) || s.GetString() is not { Length: > 0 } soru || _cevapBekleniyor) return;
        _cevapBekleniyor = true;
        try
        {
            _sohbet.Iletiler.Add(new Ileti(soru, Ben: true));
            Ileti cevap;
            try { cevap = await YanitlaAsync(soru); }
            catch (Exception ex) { cevap = new Ileti("Cevap verilemedi: " + ex.GetBaseException().Message, Hata: true); }
            _sohbet.Iletiler.Add(cevap);
            if (!IsDisposed && _web.CoreWebView2 is not null) await _web.CoreWebView2.ExecuteScriptAsync($"cevap({WebSayfa.JsonYaz(cevap)})");
        }
        finally { _cevapBekleniyor = false; }
    }

    private static async Task<Ileti> YanitlaAsync(string soru)
    {
        await using var db = DbBaglanti.Olustur();
        var yerel = new YerelAsistan(db, _sohbet.Hafiza);
        IAsistan asistan = Anahtar is { Length: > 0 } a
            ? new GeminiAsistan(Http, a, Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? GeminiAsistan.VarsayilanModel, yerel)
            : yerel;
        // İlk soruda model kurulur; arayüz donmasın diye iş arka planda yürür
        var cevap = await Task.Run(() => asistan.YanitlaAsync(soru));
        // Cevapta (veya soruda) geçen göz kodu, lot ya da iplik adı 3D depoda gösterilebilir
        string? konum = null;
        if (Oturum.Profil.Gorur("depo3b"))
        {
            var kod = Regex.Match(soru + " " + cevap.Metin, @"\bP\d{2}-\d+\b|\b[A-Z]-\d{2}-\d-\d\b");
            konum = kod.Success ? kod.Value : (await db.Urunler.Where(u => u.AktifMi).Select(u => u.Ad).ToListAsync()).FirstOrDefault(cevap.Metin.Contains);
        }
        var ekran = cevap.Ekran is { } e && e != "depo3b" && Oturum.Profil.Gorur(e.Split('?')[0]) ? e : null;
        return new Ileti(cevap.Metin, Ekran: ekran, Konum: konum, Oneriler: cevap.Oneriler);
    }
}
