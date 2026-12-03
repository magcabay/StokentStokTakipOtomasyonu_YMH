using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace DepoStokTakip.UI.Ortak;

/// <summary>Açılır listede gösterilen ad ile arkasındaki değeri birlikte tutar.</summary>
public record Secenek(object Deger, string Ad)
{
    public override string ToString() => Ad;
}

/// <summary>Veri girişi ekranlarının ortak alanları: üstte etiket, altta kutu.</summary>
public static class Giris
{
    public static TextEdit Metin(string ipucu = "") { var t = new TextEdit(); t.Properties.NullValuePrompt = ipucu; return t; }

    public static SpinEdit Sayi(decimal enCok = 10_000_000)
    {
        var s = new SpinEdit();
        s.Properties.MinValue = 0;
        s.Properties.MaxValue = enCok;
        s.Properties.IsFloatValue = true;
        // Kutuya girince eski sayı seçilir; yazılan rakam yanına eklenmez
        s.Enter += (_, _) => { if (s.IsHandleCreated) s.BeginInvoke(s.SelectAll); };
        s.MouseUp += (_, _) => { if (s.Value == 0) s.SelectAll(); };
        return s;
    }

    public static ComboBoxEdit Liste(IEnumerable<Secenek>? secenekler = null)
    {
        var c = new ComboBoxEdit();
        c.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        if (secenekler is not null) Doldur(c, secenekler);
        return c;
    }

    public static ComboBoxEdit Liste<T>(Func<T, string>? ad = null) where T : struct, Enum =>
        Liste(Enum.GetValues<T>().Select(v => new Secenek(v, ad?.Invoke(v) ?? v.ToString())));

    public static void Doldur(ComboBoxEdit c, IEnumerable<Secenek> secenekler)
    {
        var eski = (c.EditValue as Secenek)?.Deger;
        c.Properties.Items.Clear();
        foreach (var s in secenekler) c.Properties.Items.Add(s);
        c.EditValue = c.Properties.Items.Cast<Secenek>().FirstOrDefault(s => Equals(s.Deger, eski))
                      ?? c.Properties.Items.Cast<Secenek>().FirstOrDefault();
    }

    public static void Sec(ComboBoxEdit c, object deger) =>
        c.EditValue = c.Properties.Items.Cast<Secenek>().FirstOrDefault(s => Equals(s.Deger, deger));

    public static T? Deger<T>(ComboBoxEdit c) => c.EditValue is Secenek { Deger: T t } ? t : default;

    /// <summary>Alanları yukarıdan aşağı dizen, gerekirse kayan form paneli.</summary>
    public static XtraScrollableControl Form(DockStyle yer, int genislik, params (string Etiket, Control Kutu)[] alanlar)
    {
        var f = new XtraScrollableControl { Dock = yer, Width = Gorunum.O(genislik), Padding = new Padding(Gorunum.O(6), 0, Gorunum.O(14), 0) };
        foreach (var (etiket, kutu) in alanlar.Reverse())
        {
            var dugme = kutu is SimpleButton;
            var p = Arayuz.Panel(DockStyle.Top, kutu is PictureEdit ? 160 : dugme ? 48 : etiket.Length == 0 ? 34 : 56);
            p.Padding = new Padding(0, dugme ? 6 : 2, 0, 0);
            kutu.Dock = DockStyle.Top;
            if (dugme) kutu.Height = Gorunum.O(38);
            p.Controls.Add(kutu);
            if (etiket.Length > 0)
            {
                var l = new LabelControl { Text = etiket, Dock = DockStyle.Top };
                l.Appearance.Font = Gorunum.KartEtiketFont;
                p.Controls.Add(l);
            }
            f.Controls.Add(p);
        }
        return f;
    }
}
