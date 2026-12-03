using DepoStokTakip.UI.Ortak;
using DevExpress.Utils;
using DevExpress.XtraEditors;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>
/// Ana pencerede gösterilen tüm sayfaların ortak tabanı (soyut sınıf).
/// Her sayfa başlığını verir ve verisini kendisi yeniler; ana form sayfanın türünü bilmeden onları yönetir.
/// </summary>
public abstract class Sayfa : XtraUserControl
{
    protected Sayfa()
    {
        Dock = DockStyle.Fill;
        Padding = new Padding(28, 20, 28, 20);
    }

    public abstract string Baslik { get; }

    /// <summary>Sayfa her gösterildiğinde ve tema değiştiğinde çağrılır.</summary>
    public virtual Task YenileAsync() => Task.CompletedTask;

    /// <summary>Başka bir sayfaya geçmek isteyen sayfa bu olayı tetikler (ör. "Kritik stok" kartı → Stok sayfası).</summary>
    public event EventHandler<string>? SayfayaGitIstendi;
    protected void SayfayaGit(string sayfaAnahtari) => SayfayaGitIstendi?.Invoke(this, sayfaAnahtari);

    protected static LabelControl Etiket(string metin, Font font, Color? renk = null)
    {
        var l = new LabelControl { Text = metin, AutoSizeMode = LabelAutoSizeMode.Vertical, Dock = DockStyle.Top };
        l.Appearance.Font = font;
        if (renk is not null) l.Appearance.ForeColor = renk.Value;
        l.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        return l;
    }
}

/// <summary>Henüz yapılmamış modüller için yol gösteren boş durum sayfası.</summary>
public class YakindaSayfasi : Sayfa
{
    private readonly string _baslik;

    public YakindaSayfasi(string baslik, string aciklama, string ikon)
    {
        _baslik = baslik;
        var ortala = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        ortala.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        ortala.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        ortala.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        ortala.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        ortala.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        var resim = new PictureEdit
        {
            SvgImage = Gorunum.Ikon(ikon), SvgImageSize = new Size(56, 56), Dock = DockStyle.Fill,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
        };
        resim.Properties.ShowMenu = false;
        resim.Properties.SizeMode = DevExpress.XtraEditors.Controls.PictureSizeMode.Squeeze;
        resim.Properties.PictureAlignment = ContentAlignment.MiddleCenter;
        resim.BackColor = Color.Transparent;

        var b = Etiket(baslik, Gorunum.BaslikFont); b.Dock = DockStyle.Fill;
        b.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        var a = Etiket(aciklama, Gorunum.AltBaslikFont, DevExpress.LookAndFeel.DXSkinColors.ForeColors.DisabledText);
        a.Dock = DockStyle.Fill; a.AutoSizeMode = LabelAutoSizeMode.None;
        a.Appearance.TextOptions.HAlignment = HorzAlignment.Center;

        ortala.Controls.Add(resim, 0, 1);
        ortala.Controls.Add(b, 0, 2);
        ortala.Controls.Add(a, 0, 3);
        Controls.Add(ortala);
    }

    public override string Baslik => _baslik;
}
