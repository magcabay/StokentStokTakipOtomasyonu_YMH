using DepoStokTakip.Entities.Cariler;
using DepoStokTakip.Entities.Ortak;
using DepoStokTakip.Entities.Urunler;

namespace DepoStokTakip.Entities.Siparisler;

public enum SiparisDurumu { Taslak = 1, Onaylandi = 2, KismenKarsilandi = 3, Tamamlandi = 4, Iptal = 99 }

public enum SiparisOnceligi { Dusuk = 1, Normal = 2, Yuksek = 3, Acil = 4 }

/// <summary>Satın alma ve satış siparişlerinin ortak tabanı.</summary>
public abstract class Siparis : BaseEntity, IDepoBagli, ISurumlu, IDenetlenir
{
    public int? DepoId { get; set; }
    public string SiparisNo { get; set; } = "";
    /// <summary>Eşzamanlılık sürümü (PostgreSQL xmin); elle değiştirilmez.</summary>
    public uint Surum { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
    public DateTime? IstenenTarih { get; set; }
    public SiparisDurumu Durum { get; set; } = SiparisDurumu.Taslak;
    public string? Aciklama { get; set; }

    public int CariId { get; set; }
    public Cari? Cari { get; set; }

    public List<SiparisKalemi> Kalemler { get; set; } = new();

    public decimal ToplamTutar => Kalemler.Sum(k => k.Tutar);
    public bool TamamenKarsilandiMi => Kalemler.Count > 0 && Kalemler.All(k => k.KalanMiktar <= 0);
}

public class SatinAlmaSiparisi : Siparis { }

public class SatisSiparisi : Siparis
{
    public SiparisOnceligi Oncelik { get; set; } = SiparisOnceligi.Normal;
}

public class SiparisKalemi : BaseEntity, IDenetlenir
{
    public int SiparisId { get; set; }
    public Siparis? Siparis { get; set; }
    public int UrunId { get; set; }
    public Urun? Urun { get; set; }

    public decimal Miktar { get; set; }
    public decimal KarsilananMiktar { get; set; }
    public decimal BirimFiyat { get; set; }

    public decimal KalanMiktar => Miktar - KarsilananMiktar;
    public decimal Tutar => Miktar * BirimFiyat;
}
