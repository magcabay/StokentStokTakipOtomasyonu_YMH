using DepoStokTakip.Business.Pano;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;

namespace DepoStokTakip.UI.Formlar;

/// <summary>Arama kutusunun altında açılan sonuç listesi. Yukarı/aşağı + Enter ile seçilir, Esc ile kapanır.</summary>
public class AramaSonuclariFormu : XtraForm
{
    private readonly ListBoxControl _liste = new();
    public AramaSonucu? Secilen { get; private set; }

    public AramaSonuclariFormu(string aranan, IReadOnlyList<AramaSonucu> sonuclar)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        KeyPreview = true;
        Height = Math.Clamp(sonuclar.Count, 1, 12) * 40 + 8;
        Padding = new Padding(1);

        _liste.Dock = DockStyle.Fill;
        _liste.ItemHeight = 40;
        _liste.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple;
        if (sonuclar.Count == 0)
        {
            _liste.Items.Add($"\"{aranan}\" için sonuç yok");
            _liste.Enabled = false;
        }
        else
        {
            foreach (var s in sonuclar) _liste.Items.Add(new Satir(s));
        }
        Controls.Add(_liste);

        _liste.DoubleClick += (_, _) => Sec();
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Sec(); }
            if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
        };
        Deactivate += (_, _) => { if (Visible) Close(); };
        Shown += (_, _) => { _liste.Focus(); if (_liste.ItemCount > 0) _liste.SelectedIndex = 0; };
    }

    private void Sec()
    {
        if (_liste.SelectedItem is not Satir s) return;
        Secilen = s.Sonuc;
        DialogResult = DialogResult.OK;
        Close();
    }

    private sealed record Satir(AramaSonucu Sonuc)
    {
        public override string ToString()
        {
            var tur = Sonuc.Tur switch
            {
                AramaSonucTuru.Urun => "Ürün",
                AramaSonucTuru.Goz => "Göz",
                AramaSonucTuru.Sevkiyat => "Sevkiyat",
                AramaSonucTuru.Cari => "Cari",
                _ => ""
            };
            return $"{tur}   ·   {Sonuc.Baslik}   —   {Sonuc.Aciklama}";
        }
    }
}
