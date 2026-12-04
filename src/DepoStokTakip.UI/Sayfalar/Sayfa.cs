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
        Padding = new Padding(Gorunum.O(26), Gorunum.O(18), Gorunum.O(26), Gorunum.O(18));
        SayfaZemininiUygula();
    }

    public abstract string Baslik { get; }

    /// <summary>Kartların öne çıkması için sayfa zemini hafif renkli.</summary>
    public void SayfaZemininiUygula()
    {
        Appearance.BackColor = Gorunum.SayfaZemin;
        Appearance.Options.UseBackColor = true;
    }

    /// <summary>Sayfa her gösterildiğinde ve tema değiştiğinde çağrılır.</summary>
    public virtual Task YenileAsync() => Task.CompletedTask;

    /// <summary>Başka bir sayfaya geçmek isteyen sayfa bu olayı tetikler (ör. "Kritik stok" kartı → Stok sayfası).</summary>
    public event EventHandler<string>? SayfayaGitIstendi;
    protected void SayfayaGit(string sayfaAnahtari) => SayfayaGitIstendi?.Invoke(this, sayfaAnahtari);

    /// <summary>Hedef ekrana süzgeçle git: "kritik" gibi bir anahtar ya da "bul:metin" (ana tabloda arar).</summary>
    protected void SayfayaGit(string sayfaAnahtari, string suzgec) => SayfayaGit($"{sayfaAnahtari}?{suzgec}");

    /// <summary>
    /// Başka ekrandan süzgeçle gelindiğinde, veri yüklendikten sonra çağrılır. Varsayılan: "bul:metin" ana tabloda
    /// arama kutusunu doldurur. Kendi süzgeç anahtarı olan sayfa (ör. stokta "kritik") bunu ezer.
    /// </summary>
    public virtual void SuzgecUygula(string suzgec)
    {
        if (suzgec.StartsWith("bul:") && AnaGorunum() is { } v) v.ApplyFindFilter($"\"{suzgec[4..]}\"");
    }

    /// <summary>Sayfanın ana tablosu: varsayılan olarak ilk bulunan ızgara.</summary>
    protected virtual DevExpress.XtraGrid.Views.Grid.GridView? AnaGorunum()
    {
        var bekleyen = new Queue<Control>([this]);
        while (bekleyen.Count > 0)
        {
            var c = bekleyen.Dequeue();
            if (c is DevExpress.XtraGrid.GridControl { MainView: DevExpress.XtraGrid.Views.Grid.GridView g }) return g;
            foreach (Control alt in c.Controls) bekleyen.Enqueue(alt);
        }
        return null;
    }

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

        var resim = Gorunum.IkonEtiketi(ikon, 56);
        resim.Dock = DockStyle.Fill;

        var b = Etiket(baslik, Gorunum.BaslikFont); b.Dock = DockStyle.Fill;
        b.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        var a = Etiket(aciklama, Gorunum.AltBaslikFont, Gorunum.Ikincil);
        a.Dock = DockStyle.Fill; a.AutoSizeMode = LabelAutoSizeMode.None;
        a.Appearance.TextOptions.HAlignment = HorzAlignment.Center;

        ortala.Controls.Add(resim, 0, 1);
        ortala.Controls.Add(b, 0, 2);
        ortala.Controls.Add(a, 0, 3);
        Controls.Add(ortala);
    }

    public override string Baslik => _baslik;
}
