using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Ortak;
using DepoStokTakip.Entities.Urunler;

namespace DepoStokTakip.Entities.Sayim;

/// <summary>Tam = yıllık sayım, Dongusel = koridor, Aylik = vadesi gelen (ABC) ürünler.</summary>
public enum SayimTipi { Tam = 1, Dongusel = 2, Aylik = 3 }

public enum SayimDurumu { Acik = 1, Tamamlandi = 2, Iptal = 99 }

public class SayimOturumu : BaseEntity, IDepoBagli
{
    public int? DepoId { get; set; }
    public string SayimNo { get; set; } = "";
    public SayimTipi Tip { get; set; } = SayimTipi.Dongusel;
    public SayimDurumu Durum { get; set; } = SayimDurumu.Acik;
    public DateTime Baslangic { get; set; } = DateTime.UtcNow;
    public DateTime? Bitis { get; set; }
    public int? BolgeId { get; set; }

    public List<SayimSatiri> Satirlar { get; set; } = new();
}

public class SayimSatiri : BaseEntity
{
    public int SayimOturumuId { get; set; }
    public SayimOturumu? SayimOturumu { get; set; }

    public int GozId { get; set; }
    public Goz? Goz { get; set; }
    public int UrunId { get; set; }
    public Urun? Urun { get; set; }
    public string LotNo { get; set; } = "";

    public decimal SistemMiktari { get; set; }
    public decimal? SayilanMiktar { get; set; }
    public int? SayanKullaniciId { get; set; }

    public int SayimAdedi { get; set; }
    /// <summary>İlk sayımda fark büyükse satır ikinci kez sayılmadan kapanamaz.</summary>
    public bool IkinciSayimBekliyor { get; set; }

    public decimal? Fark => SayilanMiktar - SistemMiktari;
    public bool BuyukFark => Fark is { } f && Math.Abs(f) > Math.Max(5m, SistemMiktari * 0.02m);
    public bool Sayilacak => SayilanMiktar is null || IkinciSayimBekliyor;
}
