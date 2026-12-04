using DepoStokTakip.Entities.Ortak;

namespace DepoStokTakip.Entities.Lokasyon;

public enum BolgeTipi { Normal = 1, Soguk = 2, Tehlikeli = 3, MalKabul = 4, Sevkiyat = 5, Iade = 6 }

public enum GozTipi
{
    /// <summary>Elle toplamaya uygun alt katlar.</summary>
    Toplama = 1,
    /// <summary>Üst katlar: yedek stok, ikmal kaynağı.</summary>
    Yedek = 2
}

/// <summary>Şirketin bir tesisi. Türleri bundan türer (TPH).</summary>
public abstract class DepoBinasi : BaseEntity, IDenetlenir
{
    public string Kod { get; set; } = "";
    public string Ad { get; set; } = "";
    public string? Adres { get; set; }
    public string Il { get; set; } = "";
    public string CografiBolge { get; set; } = "";
    public double Enlem { get; set; }
    public double Boylam { get; set; }
    /// <summary>Göz kodları tüm şirkette tekil olsun diye kodun başına eklenir (ana depoda boş).</summary>
    public string GozOnEki { get; set; } = "";
    public decimal GenislikM { get; set; }
    public decimal UzunlukM { get; set; }
    public List<Bolge> Bolgeler { get; set; } = new();
    public List<Rampa> Rampalar { get; set; } = new();

    public abstract string TurAdi { get; }
}

public class AnaDagitimMerkezi : DepoBinasi { public override string TurAdi => "Ana dağıtım merkezi"; }
public class BolgeDeposu : DepoBinasi { public override string TurAdi => "Bölge deposu"; }
public class FabrikaDeposu : DepoBinasi { public override string TurAdi => "Fabrika yanı depo"; }
public class LimanAntreposu : DepoBinasi { public override string TurAdi => "Liman antreposu"; }
/// <summary>Depo içindeki alan (normal, soğuk, mal kabul...).</summary>
public class Bolge : BaseEntity
{
    public int DepoBinasiId { get; set; }
    public DepoBinasi? DepoBinasi { get; set; }
    public string Kod { get; set; } = "";
    public string Ad { get; set; } = "";
    public BolgeTipi Tip { get; set; } = BolgeTipi.Normal;
    public List<Raf> Raflar { get; set; } = new();
}

/// <summary>
/// Bir raf ünitesi. Koridor + raf numarasıyla tanımlanır; 3D görünüm için konumu (X, Y) tutulur.
/// </summary>
public class Raf : BaseEntity
{
    public int BolgeId { get; set; }
    public Bolge? Bolge { get; set; }

    public string Koridor { get; set; } = "";   // "A", "B"...
    public int RafNo { get; set; }
    public int KatSayisi { get; set; }
    public int KattakiGozSayisi { get; set; }

    // 3D yerleşim (metre cinsinden, deponun sol-ön köşesine göre)
    public decimal KonumX { get; set; }
    public decimal KonumY { get; set; }
    public decimal GozGenislikM { get; set; } = 1.2m;
    public decimal KatYukseklikM { get; set; } = 1.5m;
    public decimal DerinlikM { get; set; } = 1.0m;

    public List<Goz> Gozler { get; set; } = new();
}

/// <summary>Stoğun durduğu en küçük adresli yer. Örn. "A-03-2-1" = A koridoru, 3. raf, 2. kat, 1. göz.</summary>
public class Goz : BaseEntity
{
    public int RafId { get; set; }
    public Raf? Raf { get; set; }

    public int Kat { get; set; }
    public int Sira { get; set; }
    public string Kod { get; set; } = "";
    public string Barkod { get; set; } = "";
    public GozTipi Tip { get; set; } = GozTipi.Toplama;

    public decimal KapasiteDm3 { get; set; } = 1000m;
    public decimal MaxAgirlikKg { get; set; } = 500m;

    /// <summary>Kilitli göz (sayımda, hasarlı raf...) stok almaz/vermez.</summary>
    public bool Kilitli { get; set; }

    public static string KodOlustur(string koridor, int rafNo, int kat, int sira)
        => $"{koridor}-{rafNo:00}-{kat}-{sira}";
}

public enum RampaYonu { Gelen = 1, Giden = 2, HerIkisi = 3 }

/// <summary>Araçların yanaştığı yükleme/boşaltma kapısı.</summary>
public class Rampa : BaseEntity
{
    public int DepoBinasiId { get; set; }
    public DepoBinasi? DepoBinasi { get; set; }
    public string Kod { get; set; } = "";
    public RampaYonu Yon { get; set; } = RampaYonu.HerIkisi;
    public bool SogukRampa { get; set; }
}
