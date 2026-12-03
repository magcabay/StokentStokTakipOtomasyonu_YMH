using DepoStokTakip.Entities.Ortak;

namespace DepoStokTakip.Entities.Lojistik;

public enum TasimaTuru { Tir = 1, Gemi = 2, Ucak = 3 }

/// <summary>
/// Taşıma araçlarının soyut tabanı. Kalıtım + çok biçimlilik:
/// Tır, gemi ve uçak yolculuk süresini kendi kurallarıyla hesaplar.
/// </summary>
public abstract class TasimaAraci : BaseEntity
{
    public string TasiyiciFirma { get; set; } = "";

    public abstract TasimaTuru Tur { get; }
    /// <summary>Listelerde görünen kısa tanım, örn. "34 ABC 123" veya "MSC AURORA / Sefer 417".</summary>
    public abstract string Tanim { get; }
    public abstract decimal OrtalamaHizKmSaat { get; }
    public abstract decimal MaxYukKg { get; }

    /// <summary>Yolda geçen süre dışındaki sabit beklemeler (liman, gümrük, havalimanı işlemleri...).</summary>
    protected virtual TimeSpan EkBekleme(decimal mesafeKm) => TimeSpan.Zero;

    /// <summary>Verilen mesafe için kapıdan kapıya tahmini süre.</summary>
    public virtual TimeSpan TahminiSure(decimal mesafeKm)
    {
        if (mesafeKm < 0) throw new ArgumentOutOfRangeException(nameof(mesafeKm));
        var yolSaat = (double)(mesafeKm / OrtalamaHizKmSaat);
        return TimeSpan.FromHours(yolSaat) + EkBekleme(mesafeKm);
    }

    public DateTime TahminiVarisHesapla(DateTime cikis, decimal mesafeKm) => cikis + TahminiSure(mesafeKm);
}

public enum DorseTipi { Tenteli = 1, Kapali = 2, Frigo = 3 }

public class Tir : TasimaAraci
{
    public string Plaka { get; set; } = "";
    public DorseTipi DorseTipi { get; set; } = DorseTipi.Tenteli;
    public string? SoforAdi { get; set; }
    public string? SoforTelefon { get; set; }
    public int PaletKapasitesi { get; set; } = 33;

    public override TasimaTuru Tur => TasimaTuru.Tir;
    public override string Tanim => Plaka;
    public override decimal OrtalamaHizKmSaat => 70m;
    public override decimal MaxYukKg => 24_000m;

    /// <summary>Şoför en fazla 9 saat sürer, sonra 11 saat dinlenir (AB sürüş kuralları, basitleştirilmiş).</summary>
    protected override TimeSpan EkBekleme(decimal mesafeKm)
    {
        var surusSaat = (double)(mesafeKm / OrtalamaHizKmSaat);
        var dinlenmeSayisi = (int)Math.Ceiling(surusSaat / 9.0) - 1;
        return TimeSpan.FromHours(Math.Max(0, dinlenmeSayisi) * 11);
    }
}

public enum KonteynerTipi { Yirmilik = 1, Kirklik = 2, KirklikYuksek = 3, Reefer = 4 }

public enum GumrukDurumu { GerekmiyorVeyaBeklenmiyor = 0, Bekliyor = 1, Muayenede = 2, Tamamlandi = 3 }

public class Gemi : TasimaAraci
{
    public string GemiAdi { get; set; } = "";
    public string SeferNo { get; set; } = "";
    public string KonteynerNo { get; set; } = "";
    public KonteynerTipi KonteynerTipi { get; set; } = KonteynerTipi.Kirklik;
    public string KalkisLimani { get; set; } = "";
    public string VarisLimani { get; set; } = "";
    public GumrukDurumu GumrukDurumu { get; set; }

    public override TasimaTuru Tur => TasimaTuru.Gemi;
    public override string Tanim => $"{GemiAdi} / {SeferNo}";
    public override decimal OrtalamaHizKmSaat => 30m;   // ~16 knot
    public override decimal MaxYukKg => KonteynerTipi == KonteynerTipi.Yirmilik ? 21_000m : 26_000m;

    public int PaletKapasitesi => KonteynerTipi == KonteynerTipi.Yirmilik ? 11 : 24;

    /// <summary>İki limanda yükleme/boşaltma (2 gün) + gümrük (1 gün) + limandan depoya kara yolu (yarım gün).</summary>
    protected override TimeSpan EkBekleme(decimal mesafeKm) => TimeSpan.FromHours(48 + 24 + 12);
}

public class Ucak : TasimaAraci
{
    public string UcusNo { get; set; } = "";
    public string AwbNo { get; set; } = "";
    public string KalkisHavalimani { get; set; } = "";
    public string VarisHavalimani { get; set; } = "";
    public decimal KargoKapasitesiKg { get; set; } = 5_000m;

    public override TasimaTuru Tur => TasimaTuru.Ucak;
    public override string Tanim => $"{UcusNo} (AWB {AwbNo})";
    public override decimal OrtalamaHizKmSaat => 800m;
    public override decimal MaxYukKg => KargoKapasitesiKg;

    /// <summary>Havalimanı kabul/teslim (6 sa) + gümrük (12 sa) + havalimanından depoya (4 sa).</summary>
    protected override TimeSpan EkBekleme(decimal mesafeKm) => TimeSpan.FromHours(6 + 12 + 4);
}
