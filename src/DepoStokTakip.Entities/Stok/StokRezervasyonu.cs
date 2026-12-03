using DepoStokTakip.Entities.Ortak;
using DepoStokTakip.Entities.Urunler;

namespace DepoStokTakip.Entities.Stok;

/// <summary>Bir sipariş için bir gözde ayrılmış (başkasının alamayacağı) stok.</summary>
public class StokRezervasyonu : BaseEntity
{
    public int SiparisId { get; set; }
    public int UrunId { get; set; }
    public Urun? Urun { get; set; }
    public int GozId { get; set; }
    public Lokasyon.Goz? Goz { get; set; }
    public string LotNo { get; set; } = "";
    public decimal Miktar { get; set; }
}
