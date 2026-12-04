using Microsoft.EntityFrameworkCore;
using DepoStokTakip.Business.Asistan;
using DepoStokTakip.DataAccess;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Depo asistanı: hazır senaryolar ve serbest soru. GEMINI_API_KEY tanımlıysa cevabı Gemini yazar.</summary>
public class AsistanSayfasi : Sayfa
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    private readonly RichTextBox _yazisma = new() { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 10.5f) };
    private readonly TextEdit _soru = new() { Dock = DockStyle.Fill };
    private readonly SimpleButton _gonder, _goster;
    private string? _konum;
    private readonly LabelControl _mod;

    public override string Baslik => "Asistan";

    private static string? Anahtar =>
        Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY", EnvironmentVariableTarget.User);

    public AsistanSayfasi()
    {
        _mod = Etiket(string.IsNullOrWhiteSpace(Anahtar)
            ? "Yerel mod: cevaplar depo verisinden üretilir. Gemini için GEMINI_API_KEY tanımlayın."
            : "Gemini bağlı: model yalnızca salt okunur araç fonksiyonlarını çağırır; sorunuz ve araç sonuçları Google'a gider.", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_mod);
        baslik.Controls.Add(Etiket("Depo asistanı", Gorunum.BaslikFont));

        var senaryolar = Arayuz.Cubuk(52);
        foreach (var (ad, soru, en) in new[]
                 {
                     ("Hangi iplik bitiyor?", "Hangi iplikler bitmek üzere?", 160),
                     ("En çok çıkan 5", "Geçen ay en çok çıkan 5 iplik hangisi?", 130),
                     ("Koridor doluluğu", "Koridorların doluluğu ne?", 140),
                     ("Yerleşim önerisi", "Yerleşimi nasıl iyileştiririz, çok çıkanları kapıya yakın alalım mı?", 140),
                     ("İplik bozuk çıkarsa?", "Ne 30/1 pamuk penye iplik bozuk çıkarsa ne yapmalıyım?", 160),
                     ("Siparişler karşılanır mı?", "Açık siparişleri karşılayabiliyor muyuz?", 185)
                 })
        {
            var metin = soru;
            senaryolar.Controls.Add(Arayuz.Dugme(ad, en, async (_, _) => await SorAsync(metin)));
        }

        _soru.Properties.NullValuePrompt = "Sorunuzu yazın… (örnek: P26-0101 lotu hatalı)";
        _soru.Properties.Appearance.Font = new Font("Segoe UI", 12f);
        _soru.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await SorAsync(_soru.Text);
        };
        _gonder = Arayuz.Birincil(Arayuz.Dugme("Gönder", 110, async (_, _) => await SorAsync(_soru.Text)));
        _gonder.Dock = DockStyle.Right;
        var alt = Arayuz.Panel(DockStyle.Bottom, 38);
        alt.Controls.Add(_soru);
        alt.Controls.Add(_gonder);

        var govde = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Gorunum.O(14)) };
        govde.Controls.Add(_yazisma);

        _goster = Arayuz.Dugme("3D'de göster", 130, (_, _) => { Depo3BSayfasi.AramaIstegi = _konum; SayfayaGit("depo3b"); });
        _goster.Enabled = false;
        senaryolar.Controls.Add(_goster);

        Controls.Add(new KartPanel("", govde));
        Controls.Add(alt);
        Controls.Add(senaryolar);
        Controls.Add(baslik);
    }

    public override Task YenileAsync()
    {
        _yazisma.BackColor = _yazisma.Parent!.BackColor = Gorunum.KartZemin;
        _yazisma.ForeColor = Gorunum.Metin;
        if (_yazisma.TextLength == 0)
            Ekle("Asistan", "Merhaba! Stok tükenmesi, en çok çıkanlar, koridor doluluğu, yerleşim önerisi, bozuk iplik, lot takibi, sevkiyat ve siparişler hakkında sorabilirsiniz. \"Ne 30/1 penye nerede?\" diye sorarsanız 3D'de de gösteririm.", Gorunum.Mor);
        return Task.CompletedTask;
    }

    public async Task SorAsync(string soru)
    {
        if (string.IsNullOrWhiteSpace(soru) || !_gonder.Enabled) return;
        _gonder.Enabled = false;
        _soru.Text = "";
        Ekle("Siz", soru, Gorunum.GirisRengi);
        try
        {
            await using var db = DbBaglanti.Olustur();
            var yerel = new YerelAsistan(db);
            IAsistan asistan = Anahtar is { Length: > 0 } a
                ? new GeminiAsistan(Http, a, Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? GeminiAsistan.VarsayilanModel, yerel)
                : yerel;
            var cevap = await asistan.CevaplaAsync(soru);
            Ekle(asistan.Ad, cevap, Gorunum.Mor);
            // Cevapta (veya soruda) geçen göz kodu, lot ya da iplik adı 3D'de gösterilebilir
            var kod = System.Text.RegularExpressions.Regex.Match(soru + " " + cevap, @"\bP\d{2}-\d+\b|\b[A-Z]-\d{2}-\d-\d\b");
            _konum = kod.Success ? kod.Value
                : (await db.Urunler.Where(u => u.AktifMi).Select(u => u.Ad).ToListAsync()).FirstOrDefault(cevap.Contains);
            _goster.Enabled = _konum is not null;
        }
        catch (Exception ex) { Ekle("Hata", ex.GetBaseException().Message, Gorunum.Kritik); }
        finally { _gonder.Enabled = true; }
    }

    private void Ekle(string kim, string metin, Color renk)
    {
        _yazisma.SelectionStart = _yazisma.TextLength;
        _yazisma.SelectionColor = renk;
        _yazisma.SelectionFont = new Font("Segoe UI Semibold", 10.5f);
        _yazisma.AppendText(kim + "\n");
        _yazisma.SelectionColor = Gorunum.Metin;
        _yazisma.SelectionFont = _yazisma.Font;
        _yazisma.AppendText(metin + "\n\n");
        _yazisma.ScrollToCaret();
    }
}
