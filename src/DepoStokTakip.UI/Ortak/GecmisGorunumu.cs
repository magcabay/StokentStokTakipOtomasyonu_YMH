using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace DepoStokTakip.UI.Ortak;

/// <summary>İşlem izi (eski → yeni değer) tablosu: işlem kayıtları sekmesinde ve kartların "Geçmiş" penceresinde.</summary>
public static class GecmisGorunumu
{
    public static void Sutunlar(GridView v, bool kayitSutunlari)
    {
        var liste = new List<(string, string, int)> { (nameof(DegisiklikSatiri.Tarih), "Zaman", 125), (nameof(DegisiklikSatiri.Kullanici), "Kullanıcı", 140) };
        if (kayitSutunlari) liste.AddRange([(nameof(DegisiklikSatiri.Varlik), "Tür", 110), (nameof(DegisiklikSatiri.Kayit), "Kayıt", 200)]);
        liste.AddRange([(nameof(DegisiklikSatiri.Islem), "İşlem", 75), (nameof(DegisiklikSatiri.Alan), "Alan", 120),
            (nameof(DegisiklikSatiri.Eski), "Eski değer", 0), (nameof(DegisiklikSatiri.Yeni), "Yeni değer", 0)]);
        Arayuz.Sutunlar(v, liste.ToArray());
        var t = v.Columns[nameof(DegisiklikSatiri.Tarih)];
        t.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
        t.DisplayFormat.FormatString = "dd.MM.yyyy HH:mm";
    }

    /// <summary>Eski değer soluk ve üstü çizili, yeni değer vurgulu: neyin neye döndüğü bir bakışta okunur.</summary>
    public static void Renklendir(GridView v)
    {
        v.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(DegisiklikSatiri.Eski)) { e.Appearance.ForeColor = Gorunum.Ikincil; e.Appearance.Font = new Font(e.Appearance.Font, FontStyle.Strikeout); }
            else if (e.Column.FieldName == nameof(DegisiklikSatiri.Yeni)) e.Appearance.Font = new Font(e.Appearance.Font, FontStyle.Bold);
            else if (e.Column.FieldName == nameof(DegisiklikSatiri.Islem) && v.GetRow(e.RowHandle) is DegisiklikSatiri s)
                e.Appearance.ForeColor = s.Islem switch { "Eklendi" => Gorunum.Normal, "Silindi" => Gorunum.Kritik, _ => Gorunum.Dikkat };
        };
    }

    /// <summary>Seçili kaydın geçmişini pencerede gösterir.</summary>
    public static async Task GosterAsync(Control sahip, object? kayit)
    {
        if (kayit is null) { Arayuz.Hata(sahip, "Önce listeden bir kayıt seçin."); return; }
        await using var db = DbBaglanti.Olustur();
        Goster(sahip, DepoDbContext.KayitAdi(kayit), await new DegisiklikServisi(db).GecmisAsync(kayit));
    }

    /// <summary>Ekranda varlığın kendisi değil özet satırı varsa: kimlik ve olası sınıf adlarıyla.</summary>
    public static async Task GosterAsync(Control sahip, string ad, int id, params string[] varliklar)
    {
        await using var db = DbBaglanti.Olustur();
        Goster(sahip, ad, await new DegisiklikServisi(db).GecmisAsync(id, varliklar));
    }

    private static void Goster(Control sahip, string ad, List<DegisiklikSatiri> liste)
    {
        var izgara = new GridControl();
        var v = Arayuz.Izgara(izgara, "Bu kayıt için değişiklik izi yok (iz, bu özellik eklendikten sonraki işlemler için tutulur).");
        Renklendir(v);
        izgara.DataSource = liste;
        izgara.Load += (_, _) => Sutunlar(v, false);
        using var f = new XtraForm
        {
            Text = $"Geçmiş · {ad}", StartPosition = FormStartPosition.CenterParent, MinimizeBox = false,
            ClientSize = new Size(Gorunum.O(900), Gorunum.O(460)), Padding = new Padding(Gorunum.O(12))
        };
        izgara.Dock = DockStyle.Fill;
        f.Controls.Add(izgara);
        f.ShowDialog(sahip.FindForm());
    }
}
