namespace DepoStokTakip.Entities.Ortak;

/// <summary>
/// İyimser eşzamanlılık: iki kullanıcı aynı satırı aynı anda değiştirirse ikincisi reddedilir.
/// PostgreSQL'de satırın sistem sütunu xmin'e bağlanır (her güncellemede kendiliğinden değişir), ek sütun gerekmez.
/// </summary>
public interface ISurumlu
{
    uint Surum { get; set; }
}
