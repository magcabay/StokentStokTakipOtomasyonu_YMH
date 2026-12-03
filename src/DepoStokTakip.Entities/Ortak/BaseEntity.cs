namespace DepoStokTakip.Entities.Ortak;

/// <summary>
/// Tüm varlıkların ortak tabanı. Kimlik, zaman damgaları ve "pasife alma" (soft delete) burada.
/// Kayıtlar silinmez, pasife alınır; böylece geçmiş hareketler bozulmaz.
/// </summary>
public abstract class BaseEntity
{
    public int Id { get; set; }
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
    public DateTime? GuncellemeTarihi { get; set; }
    public bool AktifMi { get; private set; } = true;

    public void PasifeAl() => AktifMi = false;
    public void AktifEt() => AktifMi = true;
}
