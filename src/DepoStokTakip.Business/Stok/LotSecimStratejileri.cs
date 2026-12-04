using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Stok;

namespace DepoStokTakip.Business.Stok;

/// <summary>
/// Toplamada stok satırlarının hangi sırayla tüketileceğine karar verir (Strategy).
/// Planlayıcı tek lot tercihini ve boya partisi devamlılığını kendisi uygular; strateji yalnız sıralar.
/// </summary>
public abstract class LotSecimStratejisi
{
    public abstract string Ad { get; }
    public abstract string Aciklama { get; }

    /// <summary>Stok satırlarını tüketim sırasına dizer (ilk eleman önce toplanır).</summary>
    public abstract IOrderedEnumerable<StokKaydi> Sirala(IEnumerable<StokKaydi> kayitlar);

    public override string ToString() => Ad;

    public static IReadOnlyList<LotSecimStratejisi> Tumu { get; } =
        [new FefoStratejisi(), new FifoStratejisi(), new EnYakinGozStratejisi(), new AzKalaniBitirStratejisi()];

    /// <summary>Uygulama genelinde seçili strateji (sipariş ekranından değiştirilir).</summary>
    public static LotSecimStratejisi Secili { get; set; } = Tumu[0];

    public static LotSecimStratejisi Bul(string ad) => Tumu.FirstOrDefault(s => s.Ad == ad) ?? Tumu[0];
}

/// <summary>Önce giren önce çıkar: en eski giriş önce toplanır.</summary>
public class FifoStratejisi : LotSecimStratejisi
{
    public override string Ad => "FIFO";
    public override string Aciklama => "Önce giren önce çıkar: depoya en eski giren lot önce toplanır.";
    public override IOrderedEnumerable<StokKaydi> Sirala(IEnumerable<StokKaydi> kayitlar) =>
        kayitlar.OrderBy(s => s.OlusturmaTarihi).ThenBy(s => s.Goz!.Tip);
}

/// <summary>Son kullanma tarihi en yakın olan önce çıkar; tarihi olmayanlar FIFO ile sona kalır.</summary>
public class FefoStratejisi : LotSecimStratejisi
{
    public override string Ad => "FEFO";
    public override string Aciklama => "İlk bozulacak önce çıkar: son kullanma tarihi en yakın lot önce, eşitse FIFO.";
    public override IOrderedEnumerable<StokKaydi> Sirala(IEnumerable<StokKaydi> kayitlar) =>
        kayitlar.OrderBy(s => s.Skt ?? DateOnly.MaxValue).ThenBy(s => s.OlusturmaTarihi).ThenBy(s => s.Goz!.Tip);
}

/// <summary>Yürüme mesafesini kısaltır: toplama gözü, alt kat ve depo girişine (0,0) yakın raf önce.</summary>
public class EnYakinGozStratejisi : LotSecimStratejisi
{
    public override string Ad => "En yakın göz";
    public override string Aciklama => "Yol kısa olsun: alt kattaki toplama gözleri ve sevkiyat kapısına yakın raflar önce.";
    public static decimal Mesafe(Goz g) => (g.Raf?.KonumX ?? 0) + (g.Raf?.KonumY ?? 0);
    public override IOrderedEnumerable<StokKaydi> Sirala(IEnumerable<StokKaydi> kayitlar) =>
        kayitlar.OrderBy(s => s.Goz!.Tip).ThenBy(s => s.Goz!.Kat).ThenBy(s => Mesafe(s.Goz!)).ThenBy(s => s.OlusturmaTarihi);
}

/// <summary>Göz boşaltır: en az kalan satır önce tüketilir, raf yeri açılır ve küçük artıklar birikmez.</summary>
public class AzKalaniBitirStratejisi : LotSecimStratejisi
{
    public override string Ad => "Az kalanı bitir";
    public override string Aciklama => "Artık bırakma: en az stok kalan göz önce boşaltılır, raf yeri açılır.";
    public override IOrderedEnumerable<StokKaydi> Sirala(IEnumerable<StokKaydi> kayitlar) =>
        kayitlar.OrderBy(s => s.KullanilabilirMiktar).ThenBy(s => s.OlusturmaTarihi);
}
