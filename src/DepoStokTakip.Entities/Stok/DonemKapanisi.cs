using DepoStokTakip.Entities.Ortak;

namespace DepoStokTakip.Entities.Stok;

/// <summary>
/// Kapatılmış ay: dönem sonu envanteri arşive kopyalanır ve bu tarihten önceye stok hareketi girilemez.
/// DepoId boşsa kapanış tüm şirketi kapsar.
/// </summary>
public class DonemKapanisi : BaseEntity, IDepoBagli
{
    public int? DepoId { get; set; }
    public int Yil { get; set; }
    public int Ay { get; set; }
    public DateTime Baslangic { get; set; }
    public DateTime Bitis { get; set; }
    public int? KapatanKullaniciId { get; set; }
    public List<DonemKapanisSatiri> Satirlar { get; set; } = new();

    public string Ad => $"{Ay:00}.{Yil}";
}

/// <summary>Arşivlenmiş dönem satırı: kapanış anındaki değerler; sonradan değişmez.</summary>
public class DonemKapanisSatiri : BaseEntity
{
    public int DonemKapanisiId { get; set; }
    public DonemKapanisi? DonemKapanisi { get; set; }
    public int UrunId { get; set; }
    public string Sku { get; set; } = "";
    public string UrunAdi { get; set; } = "";
    public decimal Acilis { get; set; }
    public decimal Giris { get; set; }
    public decimal SatisCikisi { get; set; }
    public decimal Transfer { get; set; }
    public decimal FireIade { get; set; }
    public decimal SayimFarki { get; set; }
    public decimal Kapanis { get; set; }
    public decimal BirimFiyat { get; set; }
}
