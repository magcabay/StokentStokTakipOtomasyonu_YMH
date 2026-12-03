using DepoStokTakip.Entities.Ortak;
using DepoStokTakip.Entities.Urunler;

namespace DepoStokTakip.Entities.Stok;

public enum TransferDurumu { Istendi = 1, Yolda = 2, Tamamlandi = 3, Reddedildi = 99 }

/// <summary>Depolar arası mal isteği. Durum yalnız bu sınıfın metotlarıyla ve sırayla değişir.</summary>
public class DepoTransferi : BaseEntity
{
    public string No { get; set; } = "";
    public int KaynakDepoId { get; set; }
    public int HedefDepoId { get; set; }
    public int UrunId { get; set; }
    public Urun? Urun { get; set; }
    public decimal Miktar { get; set; }
    public TransferDurumu Durum { get; private set; } = TransferDurumu.Istendi;
    public int? IsteyenId { get; set; }
    public DateTime? SevkTarihi { get; private set; }
    public DateTime? KabulTarihi { get; private set; }

    public bool SevkEdilebilir => Durum == TransferDurumu.Istendi;
    public bool TeslimAlinabilir => Durum == TransferDurumu.Yolda;

    public void SevkEt() { Gerektir(SevkEdilebilir); Durum = TransferDurumu.Yolda; SevkTarihi = DateTime.UtcNow; }
    public void TeslimAl() { Gerektir(TeslimAlinabilir); Durum = TransferDurumu.Tamamlandi; KabulTarihi = DateTime.UtcNow; }
    public void Reddet() { Gerektir(SevkEdilebilir); Durum = TransferDurumu.Reddedildi; }

    private void Gerektir(bool uygun)
    {
        if (!uygun) throw new InvalidOperationException($"{No}: {Durum} durumundaki transferde bu işlem yapılamaz.");
    }
}