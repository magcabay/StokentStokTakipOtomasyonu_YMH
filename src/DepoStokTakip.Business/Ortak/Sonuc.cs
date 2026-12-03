namespace DepoStokTakip.Business.Ortak;

/// <summary>
/// Servislerin dönüş tipi. Arayüz katmanı exception yakalamak yerine Basarili/Mesaj ile çalışır.
/// </summary>
public class Sonuc
{
    public bool Basarili { get; }
    public string Mesaj { get; }

    protected Sonuc(bool basarili, string mesaj) { Basarili = basarili; Mesaj = mesaj; }

    public static Sonuc Tamam(string mesaj = "") => new(true, mesaj);
    public static Sonuc Hata(string mesaj) => new(false, mesaj);
}

public class Sonuc<T> : Sonuc
{
    public T? Veri { get; }

    private Sonuc(bool basarili, string mesaj, T? veri) : base(basarili, mesaj) { Veri = veri; }

    public static Sonuc<T> Tamam(T veri, string mesaj = "") => new(true, mesaj, veri);
    public static new Sonuc<T> Hata(string mesaj) => new(false, mesaj, default);
}

public static class NumaraUretici
{
    /// <summary>Örn. "GRS-20261203-153012-482"</summary>
    public static string Uret(string onek) =>
        $"{onek}-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Random.Shared.Next(100, 1000)}";
}
