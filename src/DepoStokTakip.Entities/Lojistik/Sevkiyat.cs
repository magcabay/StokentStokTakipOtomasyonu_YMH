using DepoStokTakip.Entities.Cariler;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Ortak;
using DepoStokTakip.Entities.Urunler;

namespace DepoStokTakip.Entities.Lojistik;

public enum SevkiyatYonu { Gelen = 1, Giden = 2 }

public enum SevkiyatDurumu
{
    Planlandi = 1,
    Hazirlaniyor = 2,      // giden: toplama/paketleme
    Yuklendi = 3,
    Yolda = 4,
    LimandaGumrukte = 5,   // gelen: gemi/uçak
    DepoKapisinda = 6,
    Rampada = 7,
    Bosaltildi = 8,        // gelen
    Tamamlandi = 9,        // gelen: mal kabul bitti · giden: teslim edildi
    Iptal = 99
}

/// <summary>
/// Depoya gelen veya depodan çıkan bir taşıma. Gelen sevkiyat aynı zamanda "ASN" (önceden bildirim) görevi görür:
/// içindeki kalemler, mal kabulde beklenen miktarlardır.
/// Durum geçişleri kurallıdır (State deseninin basit hali): her durumdan yalnızca izin verilen durumlara geçilir.
/// </summary>
public class Sevkiyat : BaseEntity, IDepoBagli, IDenetlenir
{
    public int? DepoId { get; set; }
    public string SevkiyatNo { get; set; } = "";
    public SevkiyatYonu Yon { get; set; }
    public SevkiyatDurumu Durum { get; private set; } = SevkiyatDurumu.Planlandi;

    public int TasimaAraciId { get; set; }
    public TasimaAraci? TasimaAraci { get; set; }

    /// <summary>Gelen için tedarikçi, giden için müşteri.</summary>
    public int? CariId { get; set; }
    public Cari? Cari { get; set; }

    public string CikisNoktasi { get; set; } = "";
    public string VarisNoktasi { get; set; } = "";
    public decimal MesafeKm { get; set; }

    public DateTime PlanlananCikis { get; set; }
    public DateTime PlanlananVaris { get; set; }
    public DateTime TahminiVaris { get; set; }
    public DateTime? GercekVaris { get; set; }

    public string? AsnNo { get; set; }
    public string? Notlar { get; set; }

    public List<SevkiyatKalemi> Kalemler { get; set; } = new();
    public List<SevkiyatDurumKaydi> DurumGecmisi { get; set; } = new();

    public TimeSpan Gecikme => TahminiVaris > PlanlananVaris ? TahminiVaris - PlanlananVaris : TimeSpan.Zero;
    public bool GecikmeliMi => Gecikme > TimeSpan.FromHours(1);

    private static readonly Dictionary<SevkiyatDurumu, SevkiyatDurumu[]> GelenGecisler = new()
    {
        [SevkiyatDurumu.Planlandi] = [SevkiyatDurumu.Yuklendi, SevkiyatDurumu.Iptal],
        [SevkiyatDurumu.Yuklendi] = [SevkiyatDurumu.Yolda, SevkiyatDurumu.Iptal],
        [SevkiyatDurumu.Yolda] = [SevkiyatDurumu.LimandaGumrukte, SevkiyatDurumu.DepoKapisinda, SevkiyatDurumu.Iptal],
        [SevkiyatDurumu.LimandaGumrukte] = [SevkiyatDurumu.Yolda, SevkiyatDurumu.DepoKapisinda, SevkiyatDurumu.Iptal],
        [SevkiyatDurumu.DepoKapisinda] = [SevkiyatDurumu.Rampada],
        [SevkiyatDurumu.Rampada] = [SevkiyatDurumu.Bosaltildi],
        [SevkiyatDurumu.Bosaltildi] = [SevkiyatDurumu.Tamamlandi],
    };

    private static readonly Dictionary<SevkiyatDurumu, SevkiyatDurumu[]> GidenGecisler = new()
    {
        [SevkiyatDurumu.Planlandi] = [SevkiyatDurumu.Hazirlaniyor, SevkiyatDurumu.Iptal],
        [SevkiyatDurumu.Hazirlaniyor] = [SevkiyatDurumu.Rampada, SevkiyatDurumu.Iptal],
        [SevkiyatDurumu.Rampada] = [SevkiyatDurumu.Yuklendi],
        [SevkiyatDurumu.Yuklendi] = [SevkiyatDurumu.Yolda],
        [SevkiyatDurumu.Yolda] = [SevkiyatDurumu.Tamamlandi],
    };

    public IReadOnlyList<SevkiyatDurumu> IzinVerilenSonrakiDurumlar()
    {
        var tablo = Yon == SevkiyatYonu.Gelen ? GelenGecisler : GidenGecisler;
        return tablo.TryGetValue(Durum, out var sonraki) ? sonraki : [];
    }

    public bool GecebilirMi(SevkiyatDurumu yeni) => IzinVerilenSonrakiDurumlar().Contains(yeni);

    public void DurumDegistir(SevkiyatDurumu yeni, DateTime zaman, int? kullaniciId = null, string? not = null)
    {
        if (!GecebilirMi(yeni))
            throw new InvalidOperationException($"Sevkiyat '{Durum}' durumundan '{yeni}' durumuna geçemez.");

        DurumGecmisi.Add(new SevkiyatDurumKaydi
        {
            EskiDurum = Durum, YeniDurum = yeni, Zaman = zaman, KullaniciId = kullaniciId, Not = not
        });
        Durum = yeni;
        GuncellemeTarihi = DateTime.UtcNow;

        if (Yon == SevkiyatYonu.Gelen && yeni == SevkiyatDurumu.DepoKapisinda) GercekVaris = zaman;
        if (Yon == SevkiyatYonu.Giden && yeni == SevkiyatDurumu.Tamamlandi) GercekVaris = zaman;
    }

    /// <summary>Gecikme bildirildiğinde tahmini varış güncellenir.</summary>
    public void GecikmeBildir(TimeSpan ekSure, string? neden = null)
    {
        if (ekSure <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(ekSure));
        TahminiVaris += ekSure;
        Notlar = string.IsNullOrWhiteSpace(neden) ? Notlar : $"{Notlar}\nGecikme: {neden}".Trim();
        GuncellemeTarihi = DateTime.UtcNow;
    }
}

public class SevkiyatKalemi : BaseEntity
{
    public int SevkiyatId { get; set; }
    public Sevkiyat? Sevkiyat { get; set; }
    public int UrunId { get; set; }
    public Urun? Urun { get; set; }

    public decimal BeklenenMiktar { get; set; }
    public decimal GelenMiktar { get; set; }
    public decimal HasarliMiktar { get; set; }
    public string LotNo { get; set; } = "";
    public DateOnly? Skt { get; set; }

    public decimal Fark => GelenMiktar - BeklenenMiktar;
}

public class SevkiyatDurumKaydi
{
    public long Id { get; set; }
    public int SevkiyatId { get; set; }
    public SevkiyatDurumu EskiDurum { get; set; }
    public SevkiyatDurumu YeniDurum { get; set; }
    public DateTime Zaman { get; set; }
    public int? KullaniciId { get; set; }
    public string? Not { get; set; }
}

/// <summary>Bir aracın bir rampaya belli saat aralığında yanaşma randevusu.</summary>
public class RampaRandevusu : BaseEntity
{
    public int RampaId { get; set; }
    public Rampa? Rampa { get; set; }
    public int SevkiyatId { get; set; }
    public Sevkiyat? Sevkiyat { get; set; }

    public DateTime Baslangic { get; set; }
    public DateTime Bitis { get; set; }

    public bool CakisiyorMu(DateTime baslangic, DateTime bitis) => Baslangic < bitis && baslangic < Bitis;
}
