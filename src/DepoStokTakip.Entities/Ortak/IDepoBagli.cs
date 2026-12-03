namespace DepoStokTakip.Entities.Ortak;

/// <summary>Belirli bir depoya ait kayıt. Aktif depo seçiliyken yalnız o deponunkiler görünür.</summary>
public interface IDepoBagli
{
    int? DepoId { get; set; }
}