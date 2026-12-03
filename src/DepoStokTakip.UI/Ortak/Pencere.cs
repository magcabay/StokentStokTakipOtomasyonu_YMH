using DepoStokTakip.Business.Ortak;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;

namespace DepoStokTakip.UI.Ortak;

/// <summary>Küçük veri girişi pencereleri: içerik + "Kaydet / Vazgeç". Hata dönerse pencere açık kalır.</summary>
public static class Pencere
{
    public static bool Goster(Control sahip, string baslik, int genislik, int yukseklik, Control icerik, string onayMetni,
        Func<Task<Sonuc>> kaydet, params Control[] ekDugmeler)
    {
        using var f = new XtraForm
        {
            Text = baslik, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false,
            ClientSize = new Size(Gorunum.O(genislik), Gorunum.O(yukseklik)), Padding = new Padding(Gorunum.O(14))
        };
        SimpleButton onay = null!;
        onay = Arayuz.Birincil(Arayuz.Dugme(onayMetni, 190, async (_, _) =>
        {
            onay.Enabled = false;
            try
            {
                var sonuc = await kaydet();
                if (!sonuc.Basarili) { Arayuz.Hata(f, sonuc.Mesaj); onay.Enabled = true; return; }
                if (sonuc.Mesaj.Length > 0) XtraMessageBox.Show(f, sonuc.Mesaj, "Tamam");
                f.DialogResult = DialogResult.OK;
            }
            catch (Exception ex) { Arayuz.Hata(f, ex.GetBaseException().Message); onay.Enabled = true; }
        }));
        var cubuk = Arayuz.Cubuk(52, [onay, Arayuz.Dugme("Vazgeç", 100, (_, _) => f.DialogResult = DialogResult.Cancel), .. ekDugmeler]);
        cubuk.Dock = DockStyle.Bottom;
        icerik.Dock = DockStyle.Fill;
        f.Controls.Add(icerik);
        f.Controls.Add(cubuk);
        return f.ShowDialog(sahip.FindForm()) == DialogResult.OK;
    }

    /// <summary>Ürün + kg ekleyerek kalem listesi oluşturan alan (sipariş ve sevkiyat pencerelerinde).</summary>
    public static Control KalemAlani(IEnumerable<Secenek> urunler, List<Kalem> kalemler)
    {
        var urun = Giris.Liste(urunler); urun.Width = Gorunum.O(330);
        var kg = Giris.Sayi(); kg.Width = Gorunum.O(100);
        urun.Margin = kg.Margin = new Padding(0, 4, 8, 0);
        var izgara = new GridControl();
        var v = Arayuz.Izgara(izgara, "Henüz kalem eklenmedi");
        void Listele()
        {
            izgara.DataSource = kalemler.ToList();
            Arayuz.Sutunlar(v, (nameof(Kalem.Urun), "İplik", 0), (nameof(Kalem.Kg), "Kg", 100));
        }
        var cubuk = Arayuz.Cubuk(50, urun, kg, Arayuz.Dugme("Kalem ekle", 110, (_, _) =>
        {
            if (urun.EditValue is not Secenek { Deger: int id } s || kg.Value <= 0) return;
            kalemler.Add(new Kalem(id, s.Ad, kg.Value));
            kg.Value = 0;
            Listele();
        }));
        var p = Arayuz.Panel(DockStyle.Fill);
        p.Controls.Add(izgara);
        p.Controls.Add(cubuk);
        izgara.Load += (_, _) => Listele();   // sütunlar ancak ızgara ekrana gelince ayarlanabiliyor
        return p;
    }

    public record Kalem(int UrunId, string Urun, decimal Kg);
}
