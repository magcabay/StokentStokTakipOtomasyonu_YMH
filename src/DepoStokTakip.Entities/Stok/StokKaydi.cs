using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Ortak;
using DepoStokTakip.Entities.Urunler;

namespace DepoStokTakip.Entities.Stok;

/// <summary>
/// Bir gözde, bir ürünün (ve varsa lotunun) anlık miktarı.
/// Kapsülleme: Miktar dışarıdan doğrudan değiştirilemez; sadece Ekle/Dus ile, kurallara uyarak değişir.
/// Bu metotları da yalnızca stok hareket servisi çağırır.
/// </summary>
public class StokKaydi : BaseEntity, ISurumlu
{
    public int UrunId { get; set; }
    public Urun? Urun { get; set; }

    public int GozId { get; set; }
    public Goz? Goz { get; set; }

    /// <summary>Lot takibi yoksa boş metin ("").</summary>
    public string LotNo { get; set; } = "";
    public DateOnly? Skt { get; set; }

    public decimal Miktar { get; private set; }
    public decimal RezerveMiktar { get; private set; }
    public decimal KullanilabilirMiktar => Miktar - RezerveMiktar;

    /// <summary>Eşzamanlılık sürümü (PostgreSQL xmin); elle değiştirilmez.</summary>
    public uint Surum { get; set; }

    public void Ekle(decimal miktar)
    {
        if (miktar <= 0) throw new ArgumentOutOfRangeException(nameof(miktar), "Eklenen miktar pozitif olmalı.");
        Miktar += miktar;
        GuncellemeTarihi = DateTime.UtcNow;
    }

    public void Dus(decimal miktar)
    {
        if (miktar <= 0) throw new ArgumentOutOfRangeException(nameof(miktar), "Düşülen miktar pozitif olmalı.");
        if (miktar > Miktar) throw new YetersizStokException(UrunId, GozId, Miktar, miktar);
        Miktar -= miktar;
        if (RezerveMiktar > Miktar) RezerveMiktar = Miktar;
        GuncellemeTarihi = DateTime.UtcNow;
    }

    public void RezerveEt(decimal miktar)
    {
        if (miktar <= 0) throw new ArgumentOutOfRangeException(nameof(miktar));
        if (miktar > KullanilabilirMiktar) throw new YetersizStokException(UrunId, GozId, KullanilabilirMiktar, miktar);
        RezerveMiktar += miktar;
    }

    public void RezervasyonuBirak(decimal miktar)
    {
        if (miktar <= 0) throw new ArgumentOutOfRangeException(nameof(miktar));
        RezerveMiktar = Math.Max(0, RezerveMiktar - miktar);
    }
}

public class YetersizStokException : InvalidOperationException
{
    public int UrunId { get; }
    public int GozId { get; }
    public decimal Mevcut { get; }
    public decimal Istenen { get; }

    public YetersizStokException(int urunId, int gozId, decimal mevcut, decimal istenen)
        : base($"Yetersiz stok: gözde {mevcut} var, {istenen} istendi.")
    {
        UrunId = urunId; GozId = gozId; Mevcut = mevcut; Istenen = istenen;
    }
}
