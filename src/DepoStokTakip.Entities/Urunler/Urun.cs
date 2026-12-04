using DepoStokTakip.Entities.Ortak;

namespace DepoStokTakip.Entities.Urunler;

public enum Birim { Adet = 1, Kutu = 2, Koli = 3, Kg = 4, Litre = 5, Metre = 6, Palet = 7 }

public class Kategori : BaseEntity, IDenetlenir
{
    public string Ad { get; set; } = "";
    public int? UstKategoriId { get; set; }
    public Kategori? UstKategori { get; set; }
    public List<Kategori> AltKategoriler { get; set; } = new();
}

public class Urun : BaseEntity, IDenetlenir
{
    public string Sku { get; set; } = "";
    public string Barkod { get; set; } = "";
    public string Ad { get; set; } = "";
    public string? Aciklama { get; set; }

    public int KategoriId { get; set; }
    public Kategori? Kategori { get; set; }

    public Birim Birim { get; set; } = Birim.Adet;
    public decimal BirimFiyat { get; set; }

    // Fiziksel özellikler (yerleştirme ve 3D için)
    public decimal AgirlikKg { get; set; }
    public decimal EnCm { get; set; }
    public decimal BoyCm { get; set; }
    public decimal YukseklikCm { get; set; }
    public decimal HacimDm3 => EnCm * BoyCm * YukseklikCm / 1000m;

    // Stok seviyeleri
    public decimal MinStok { get; set; }
    public decimal MaxStok { get; set; }

    // İzlenebilirlik
    public bool LotTakibi { get; set; }
    public bool SktTakibi { get; set; }

    /// <summary>Soğuk zincir ürünü mü? (Sadece soğuk bölgeye/rampaya gider.)</summary>
    public bool SogukZincir { get; set; }

    public string? FotografYolu { get; set; }
}
