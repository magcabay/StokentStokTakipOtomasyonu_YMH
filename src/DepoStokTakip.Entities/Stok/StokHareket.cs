using DepoStokTakip.Entities.Ortak;
using DepoStokTakip.Entities.Urunler;

namespace DepoStokTakip.Entities.Stok;

public enum HareketTuru { Giris = 1, Cikis = 2, Transfer = 3, SayimDuzeltme = 4, Fire = 5, Iade = 6, TedarikciIade = 7, DepoSevk = 8, DepoKabul = 9 }

/// <summary>Hareket türünün stok miktarına yönü (toplu hesaplarda kullanılır). Sayım düzeltmesinde yön farkın işaretidir.</summary>
public static class HareketYonu
{
    public static int Of(HareketTuru t) => t switch
    {
        HareketTuru.Giris or HareketTuru.Iade or HareketTuru.DepoKabul => 1,
        HareketTuru.Cikis or HareketTuru.Fire or HareketTuru.TedarikciIade or HareketTuru.DepoSevk => -1,
        _ => 0   // transfer depo içinde yer değiştirir; sayım düzeltmesi ayrıca hesaplanır
    };
}

public enum FireNedeni { Hasarli = 1, SktGecti = 2, Kayip = 3, Bozuldu = 4, Diger = 9 }

/// <summary>Bir hareketin bir gözdeki stok miktarına etkisi (+ artış, - azalış).</summary>
public readonly record struct StokEtkisi(int GozId, decimal Degisim);

/// <summary>
/// Tüm stok hareketlerinin soyut tabanı.
/// Çok biçimlilik: Her hareket türü stoğu nasıl etkilediğini <see cref="StokEtkileri"/> ile kendisi söyler.
/// Servis, türü bilmeden tüm hareketleri aynı şekilde uygular.
/// Hareketler değiştirilmez/silinmez; hata olursa ters hareket yapılır.
/// </summary>
public abstract class StokHareket : BaseEntity, IDepoBagli
{
    public int? DepoId { get; set; }
    public string HareketNo { get; set; } = "";
    public DateTime Tarih { get; set; } = DateTime.UtcNow;

    public int UrunId { get; set; }
    public Urun? Urun { get; set; }

    /// <summary>Her zaman pozitif; yön, hareketin türünden gelir.</summary>
    public decimal Miktar { get; set; }

    public string LotNo { get; set; } = "";
    public DateOnly? Skt { get; set; }

    public int? KullaniciId { get; set; }
    public string? BelgeNo { get; set; }
    public string? Aciklama { get; set; }

    public abstract HareketTuru Tur { get; }
    public abstract IReadOnlyList<StokEtkisi> StokEtkileri();
}

public class GirisHareketi : StokHareket
{
    public int HedefGozId { get; set; }
    public int? TedarikciId { get; set; }
    public int? SevkiyatId { get; set; }

    public override HareketTuru Tur => HareketTuru.Giris;
    public override IReadOnlyList<StokEtkisi> StokEtkileri() => [new(HedefGozId, Miktar)];
}

public class CikisHareketi : StokHareket
{
    public int KaynakGozId { get; set; }
    public int? MusteriId { get; set; }
    public int? SiparisId { get; set; }

    public override HareketTuru Tur => HareketTuru.Cikis;
    public override IReadOnlyList<StokEtkisi> StokEtkileri() => [new(KaynakGozId, -Miktar)];
}

public class TransferHareketi : StokHareket
{
    public int KaynakGozId { get; set; }
    public int HedefGozId { get; set; }

    public override HareketTuru Tur => HareketTuru.Transfer;
    public override IReadOnlyList<StokEtkisi> StokEtkileri() =>
        [new(KaynakGozId, -Miktar), new(HedefGozId, Miktar)];
}

public class SayimDuzeltmeHareketi : StokHareket
{
    public int GozId { get; set; }
    public decimal SistemMiktari { get; set; }
    public decimal SayilanMiktar { get; set; }
    public int? SayimOturumuId { get; set; }

    public decimal Fark => SayilanMiktar - SistemMiktari;

    public override HareketTuru Tur => HareketTuru.SayimDuzeltme;
    public override IReadOnlyList<StokEtkisi> StokEtkileri() => [new(GozId, Fark)];
}

public class FireHareketi : StokHareket
{
    public int GozId { get; set; }
    public FireNedeni Neden { get; set; }

    public override HareketTuru Tur => HareketTuru.Fire;
    public override IReadOnlyList<StokEtkisi> StokEtkileri() => [new(GozId, -Miktar)];
}

public class IadeHareketi : StokHareket
{
    public int HedefGozId { get; set; }
    public int? MusteriId { get; set; }
    public string? IadeNedeni { get; set; }

    public override HareketTuru Tur => HareketTuru.Iade;
    public override IReadOnlyList<StokEtkisi> StokEtkileri() => [new(HedefGozId, Miktar)];
}

/// <summary>Kusurlu malın tedarikçiye geri gönderilmesi (satış sayılmaz, tahmine girmez).</summary>
public class TedarikciIadeHareketi : StokHareket
{
    public int KaynakGozId { get; set; }
    public int? TedarikciId { get; set; }
    public override HareketTuru Tur => HareketTuru.TedarikciIade;
    public override IReadOnlyList<StokEtkisi> StokEtkileri() => [new(KaynakGozId, -Miktar)];
}

/// <summary>Başka depoya gönderilen mal (satış sayılmaz, tahmine girmez). BelgeNo = transfer numarası.</summary>
public class DepoSevkHareketi : StokHareket
{
    public int KaynakGozId { get; set; }
    public override HareketTuru Tur => HareketTuru.DepoSevk;
    public override IReadOnlyList<StokEtkisi> StokEtkileri() => [new(KaynakGozId, -Miktar)];
}

/// <summary>Başka depodan gelen malın teslim alınması.</summary>
public class DepoKabulHareketi : StokHareket
{
    public int HedefGozId { get; set; }
    public override HareketTuru Tur => HareketTuru.DepoKabul;
    public override IReadOnlyList<StokEtkisi> StokEtkileri() => [new(HedefGozId, Miktar)];
}