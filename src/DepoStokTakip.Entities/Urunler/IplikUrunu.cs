namespace DepoStokTakip.Entities.Urunler;

/// <summary>İplik numarası sistemleri. Ne ve Nm'de sayı büyüdükçe iplik incelir; Denye ve dtex'te kalınlaşır.</summary>
public enum NumaraSistemi { Ne = 1, Nm = 2, Denye = 3, Dtex = 4 }

public enum EgirmeTipi { RingKarde = 1, RingPenye = 2, Kompakt = 3, OpenEnd = 4, Vortex = 5, Filament = 6 }

public enum KullanimAlani { Orme = 1, Dokuma = 2, OrmeVeDokuma = 3 }

/// <summary>
/// İplik: stoğu kg olarak tutulur, depoda bobin ve koli halinde durur, her partisi (lot) ayrı izlenir.
/// Kalıtım: ürünün tüm özelliklerini alır, ipliğe özgü olanları ekler.
/// </summary>
public class IplikUrunu : Urun
{
    public IplikUrunu()
    {
        Birim = Birim.Kg;
        LotTakibi = true;
    }

    public string Numara { get; set; } = "";          // "30/1", "150/48"
    public NumaraSistemi NumaraSistemi { get; set; } = NumaraSistemi.Ne;
    public string Harman { get; set; } = "";          // "%100 Pamuk"
    public EgirmeTipi EgirmeTipi { get; set; } = EgirmeTipi.RingPenye;
    public KullanimAlani KullanimAlani { get; set; } = KullanimAlani.Orme;
    public string Renk { get; set; } = "Ham";
    public decimal BobinKg { get; set; } = 1.89m;
    public int KolidekiBobin { get; set; } = 12;

    public decimal KoliKg => BobinKg * KolidekiBobin;

    public int BobinSayisi(decimal kg) => BobinKg <= 0 ? 0 : (int)Math.Ceiling(kg / BobinKg);

    public decimal KoliSayisi(decimal kg) => KoliKg <= 0 ? 0 : Math.Round(kg / KoliKg, 1);

    public string NumaraMetni => $"{NumaraSistemi switch { NumaraSistemi.Denye => "Denye", NumaraSistemi.Dtex => "dtex", _ => NumaraSistemi.ToString() }} {Numara}";

    public string EgirmeAdi => EgirmeTipi switch
    {
        EgirmeTipi.RingKarde => "Ring karde", EgirmeTipi.RingPenye => "Ring penye", EgirmeTipi.Kompakt => "Kompakt penye",
        EgirmeTipi.OpenEnd => "Open-end", EgirmeTipi.Vortex => "Vortex", _ => "Filament"
    };

    public string Ozet => $"{NumaraMetni} · {Harman} · {EgirmeAdi} · {Renk} · bobin {BobinKg:0.##} kg";
}
