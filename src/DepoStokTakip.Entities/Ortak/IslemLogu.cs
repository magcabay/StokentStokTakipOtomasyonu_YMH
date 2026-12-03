namespace DepoStokTakip.Entities.Ortak;

/// <summary>Kim, ne zaman, ne yaptı. Denetim (audit) kaydı.</summary>
public class IslemLogu
{
    public long Id { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
    public int? KullaniciId { get; set; }
    public string Islem { get; set; } = "";
    public string? Detay { get; set; }
}
