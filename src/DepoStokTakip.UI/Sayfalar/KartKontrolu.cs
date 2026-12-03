using DepoStokTakip.UI.Ortak;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Panodaki özet kartı: küçük etiket, büyük değer, altında kısa açıklama. Tıklanınca ilgili listeye gider.</summary>
public class KartKontrolu : PanelControl
{
    private readonly LabelControl _etiket = new();
    private readonly LabelControl _deger = new();
    private readonly LabelControl _alt = new();

    public KartKontrolu(string etiket)
    {
        Dock = DockStyle.Fill;
        Margin = new Padding(0, 0, 12, 0);
        Padding = new Padding(16, 12, 16, 12);
        Cursor = Cursors.Hand;

        Hazirla(_alt, Gorunum.KartEtiketFont);
        Hazirla(_deger, Gorunum.KartDegerFont);
        Hazirla(_etiket, Gorunum.KartEtiketFont);
        _etiket.Text = etiket;
        _deger.Text = "–";

        // Dock sırası tersten eklenir: en üstte etiket görünsün
        Controls.Add(_alt);
        Controls.Add(_deger);
        Controls.Add(_etiket);

        foreach (Control c in Controls) c.Click += (_, _) => OnClick(EventArgs.Empty);
    }

    private static void Hazirla(LabelControl l, Font font)
    {
        l.Dock = DockStyle.Top;
        l.AutoSizeMode = LabelAutoSizeMode.Vertical;
        l.Appearance.Font = font;
        l.Appearance.TextOptions.WordWrap = WordWrap.NoWrap;
        l.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        l.Cursor = Cursors.Hand;
    }

    public void Ayarla(string deger, string altMetin, Color? degerRengi = null)
    {
        _deger.Text = deger;
        _alt.Text = altMetin;
        _deger.Appearance.ForeColor = degerRengi ?? DXSkinColors.ForeColors.ControlText;
        _etiket.Appearance.ForeColor = DXSkinColors.ForeColors.DisabledText;
        _alt.Appearance.ForeColor = DXSkinColors.ForeColors.DisabledText;
    }
}
