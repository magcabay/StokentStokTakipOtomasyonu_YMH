namespace DepoStokTakip.Business.Lojistik;

/// <summary>
/// GS1 SSCC-18: her paletin dünyada tekil 18 haneli kimliği (uzatma hanesi + firma öneki + seri + kontrol hanesi).
/// Firma öneki demodur; gerçek kullanımda GS1 Türkiye'den alınan önek yazılır.
/// </summary>
public static class Sscc
{
    public const string FirmaOneki = "8690000";

    /// <summary>Aynı sipariş ve palet için hep aynı numara üretilir; etiket yeniden basılınca palet kimliği değişmez.</summary>
    public static string Uret(int siparisId, int paletNo)
    {
        if (siparisId is < 0 or > 9_999_999) throw new ArgumentOutOfRangeException(nameof(siparisId));
        if (paletNo is < 1 or > 99) throw new ArgumentOutOfRangeException(nameof(paletNo));
        var govde = $"0{FirmaOneki}{siparisId:0000000}{paletNo:00}";
        return govde + KontrolHanesi(govde);
    }

    /// <summary>GS1 mod 10: sağdan başlayarak haneler sırayla 3 ve 1 ile çarpılır.</summary>
    public static int KontrolHanesi(string govde)
    {
        var toplam = 0;
        for (var i = 0; i < govde.Length; i++) toplam += (govde[^(i + 1)] - '0') * (i % 2 == 0 ? 3 : 1);
        return (10 - toplam % 10) % 10;
    }

    public static bool Gecerli(string kod) =>
        kod.Length == 18 && kod.All(char.IsAsciiDigit) && KontrolHanesi(kod[..17]) == kod[17] - '0';
}
