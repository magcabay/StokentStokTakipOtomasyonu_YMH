using DepoStokTakip.Entities.Ortak;

namespace DepoStokTakip.Entities.Lokasyon;

public enum GoruntuKaynagi { Benzetim = 1, BilgisayarKamerasi = 2, AgKamerasi = 3 }

/// <summary>Depodaki bir kamera. Rampa ve forklift kameraları bundan türer (TPH).</summary>
public abstract class Kamera : BaseEntity, IDepoBagli
{
    public int? DepoId { get; set; }
    public string Ad { get; set; } = "";
    public GoruntuKaynagi Kaynak { get; set; } = GoruntuKaynagi.Benzetim;
    /// <summary>Ağ kamerasının anlık görüntü (JPEG) adresi.</summary>
    public string? Adres { get; set; }
    public abstract string TurAdi { get; }
}

/// <summary>Rampa kapısını gören kamera: yanaşan tırın plakası buradan okunur.</summary>
public class RampaKamerasi : Kamera
{
    public int RampaId { get; set; }
    public Rampa? Rampa { get; set; }
    public override string TurAdi => "Rampa kamerası";
}

/// <summary>Forklift üstündeki kamera.</summary>
public class ForkliftKamerasi : Kamera
{
    public string ForkliftNo { get; set; } = "";
    public override string TurAdi => "Forklift kamerası";
}
