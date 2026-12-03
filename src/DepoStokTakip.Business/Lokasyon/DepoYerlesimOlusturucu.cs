using DepoStokTakip.Entities.Lokasyon;

namespace DepoStokTakip.Business.Lokasyon;

/// <summary>
/// Koridor/raf/kat/göz sayılarından raf ve gözleri otomatik üretir (3D konumlarıyla birlikte).
/// Kullanıcı yüzlerce gözü tek tek girmek zorunda kalmaz.
/// </summary>
public static class DepoYerlesimOlusturucu
{
    public record Ayarlar(
        IReadOnlyList<string> Koridorlar,
        int KoridorBasinaRaf,
        int KatSayisi,
        int KattakiGozSayisi,
        decimal BaslangicX = 2m,
        decimal BaslangicY = 4m,
        decimal KoridorGenislikM = 3.5m,
        decimal GozGenislikM = 1.2m,
        decimal KatYukseklikM = 1.5m,
        decimal DerinlikM = 1.0m,
        int ToplamaKatSayisi = 2,
        string GozOnEki = "");

    public static List<Raf> RaflariOlustur(Bolge bolge, Ayarlar a)
    {
        var raflar = new List<Raf>();
        var rafUzunlugu = a.KattakiGozSayisi * a.GozGenislikM;

        for (var k = 0; k < a.Koridorlar.Count; k++)
        {
            // Her koridorun iki yanında sırt sırta raf dizileri: koridor genişliği + 2 raf derinliği
            var y = a.BaslangicY + k * (a.KoridorGenislikM + 2 * a.DerinlikM);
            for (var r = 1; r <= a.KoridorBasinaRaf; r++)
            {
                var raf = new Raf
                {
                    Bolge = bolge,
                    Koridor = a.Koridorlar[k],
                    RafNo = r,
                    KatSayisi = a.KatSayisi,
                    KattakiGozSayisi = a.KattakiGozSayisi,
                    KonumX = a.BaslangicX + (r - 1) * (rafUzunlugu + 0.2m),
                    KonumY = y,
                    GozGenislikM = a.GozGenislikM,
                    KatYukseklikM = a.KatYukseklikM,
                    DerinlikM = a.DerinlikM
                };
                for (var kat = 1; kat <= a.KatSayisi; kat++)
                for (var sira = 1; sira <= a.KattakiGozSayisi; sira++)
                {
                    var kod = a.GozOnEki + Goz.KodOlustur(raf.Koridor, raf.RafNo, kat, sira);
                    raf.Gozler.Add(new Goz
                    {
                        Kat = kat,
                        Sira = sira,
                        Kod = kod,
                        Barkod = "G" + kod.Replace("-", ""),
                        Tip = kat <= a.ToplamaKatSayisi ? GozTipi.Toplama : GozTipi.Yedek,
                        KapasiteDm3 = a.GozGenislikM * 10 * a.DerinlikM * 10 * (a.KatYukseklikM - 0.2m) * 10,
                        MaxAgirlikKg = kat == 1 ? 1000m : 500m
                    });
                }
                raflar.Add(raf);
            }
        }
        return raflar;
    }
}
