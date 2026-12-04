using DepoStokTakip.UI.Ortak;
using DevExpress.XtraTab;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Bir menü başlığı altındaki ekran.</summary>
public record AltSayfa(string Anahtar, string Baslik, Func<Sayfa> Fabrika);

/// <summary>
/// Sol menüdeki bir başlık: altındaki ekranları sekme olarak gösterir (bileşik yapı).
/// Ekranlar ilk açıldıklarında kurulur; tek ekranlık başlıkta sekme şeridi gizlenir.
/// </summary>
public class SekmeliSayfa : Sayfa
{
    private readonly string _baslik;
    private readonly List<AltSayfa> _altlar;
    private readonly Dictionary<string, Sayfa> _kurulan = new();
    private readonly XtraTabControl _sekmeler = new() { Dock = DockStyle.Fill };
    private bool _seciliyor;

    public SekmeliSayfa(string baslik, List<AltSayfa> altlar)
    {
        _baslik = baslik;
        _altlar = altlar;
        Padding = new Padding(Gorunum.O(18), Gorunum.O(10), Gorunum.O(18), Gorunum.O(12));
        _sekmeler.ShowTabHeader = altlar.Count > 1 ? DevExpress.Utils.DefaultBoolean.True : DevExpress.Utils.DefaultBoolean.False;
        _sekmeler.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        _sekmeler.BorderStylePage = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        _sekmeler.AppearancePage.Header.Font = Gorunum.KartEtiketFont;
        foreach (var a in altlar) _sekmeler.TabPages.Add(a.Baslik).Tag = a.Anahtar;
        _sekmeler.SelectedPageChanged += async (_, _) => { if (!_seciliyor) await AktifiYenileAsync(); };
        Controls.Add(_sekmeler);
    }

    public override string Baslik => Aktif?.Baslik ?? _baslik;
    public string AktifAnahtar => (string)_sekmeler.SelectedTabPage.Tag;
    /// <summary>Şu an görünen ekran (yalnız kurulmuşsa).</summary>
    public Sayfa? Aktif => _kurulan.GetValueOrDefault(AktifAnahtar);
    public bool Icerir(string anahtar) => _altlar.Any(a => a.Anahtar == anahtar);

    /// <summary>Ana pencere başlığı için ekran değişince haber verir.</summary>
    public event EventHandler? EkranDegisti;

    public async Task SecAsync(string anahtar, string? suzgec = null)
    {
        var sayfa = _sekmeler.TabPages.FirstOrDefault(p => (string)p.Tag == anahtar);
        if (sayfa is null) return;
        _seciliyor = true;
        _sekmeler.SelectedTabPage = sayfa;
        _seciliyor = false;
        await AktifiYenileAsync();
        if (suzgec is { Length: > 0 } && _kurulan.TryGetValue(anahtar, out var hedef)) hedef.SuzgecUygula(suzgec);
    }

    public override Task YenileAsync() => AktifiYenileAsync();

    private async Task AktifiYenileAsync()
    {
        var sekme = _sekmeler.SelectedTabPage;
        var anahtar = (string)sekme.Tag;
        if (!_kurulan.TryGetValue(anahtar, out var sayfa))
        {
            sayfa = _altlar.First(a => a.Anahtar == anahtar).Fabrika();
            sayfa.Padding = new Padding(0, Gorunum.O(_altlar.Count > 1 ? 12 : 4), 0, 0);
            sayfa.SayfayaGitIstendi += (_, hedef) => SayfayaGit(hedef);
            sekme.Controls.Add(sayfa);
            _kurulan[anahtar] = sayfa;
        }
        sayfa.SayfaZemininiUygula();
        sekme.Appearance.PageClient.BackColor = Gorunum.SayfaZemin;
        sekme.Appearance.PageClient.Options.UseBackColor = true;
        EkranDegisti?.Invoke(this, EventArgs.Empty);
        await sayfa.YenileAsync();
    }
}
