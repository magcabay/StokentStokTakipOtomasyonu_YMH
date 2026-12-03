using DepoStokTakip.Business.Lokasyon;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Urunler;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Tests;

/// <summary>Her test için ayrı, bellek içi küçük bir depo.</summary>
public sealed class TestVeri : IDisposable
{
    public DepoDbContext Db { get; }
    public Urun Vida { get; }
    public Urun Sut { get; }
    public Urun Koli { get; }
    public List<Goz> NormalGozler { get; }
    public List<Goz> SogukGozler { get; }
    public Rampa GelenRampa { get; }
    public Rampa GidenRampa { get; }
    public Rampa SogukRampa { get; }

    public TestVeri()
    {
        Db = new DepoDbContext(new DbContextOptionsBuilder<DepoDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        var bina = new BolgeDeposu { Kod = "T", Ad = "Test" };
        var normal = new Bolge { DepoBinasi = bina, Kod = "N", Ad = "Normal", Tip = BolgeTipi.Normal };
        var soguk = new Bolge { DepoBinasi = bina, Kod = "S", Ad = "Soğuk", Tip = BolgeTipi.Soguk };
        normal.Raflar.AddRange(DepoYerlesimOlusturucu.RaflariOlustur(normal, new(["A"], 2, 2, 2)));
        soguk.Raflar.AddRange(DepoYerlesimOlusturucu.RaflariOlustur(soguk, new(["S"], 1, 1, 2)));
        bina.Bolgeler.AddRange([normal, soguk]);
        GelenRampa = new Rampa { Kod = "R1", Yon = RampaYonu.Gelen };
        GidenRampa = new Rampa { Kod = "R2", Yon = RampaYonu.Giden };
        SogukRampa = new Rampa { Kod = "R3", Yon = RampaYonu.HerIkisi, SogukRampa = true };
        bina.Rampalar.AddRange([GelenRampa, GidenRampa, SogukRampa]);
        Db.DepoBinalari.Add(bina);

        var kat = new Kategori { Ad = "Genel" };
        Vida = new Urun { Sku = "VID", Barkod = "1", Ad = "Vida", Kategori = kat, EnCm = 10, BoyCm = 10, YukseklikCm = 10, MinStok = 50 };
        Sut = new Urun { Sku = "SUT", Barkod = "2", Ad = "Süt", Kategori = kat, EnCm = 7, BoyCm = 7, YukseklikCm = 20,
                         LotTakibi = true, SktTakibi = true, SogukZincir = true };
        Koli = new Urun { Sku = "KOL", Barkod = "3", Ad = "Büyük koli", Kategori = kat, EnCm = 100, BoyCm = 50, YukseklikCm = 50 };
        Db.Urunler.AddRange(Vida, Sut, Koli);
        Db.SaveChanges();

        NormalGozler = normal.Raflar.SelectMany(r => r.Gozler).OrderBy(g => g.Kod).ToList();
        SogukGozler = soguk.Raflar.SelectMany(r => r.Gozler).OrderBy(g => g.Kod).ToList();
    }

    public decimal StokMiktari(int urunId, int gozId) =>
        Db.StokKayitlari.Where(s => s.UrunId == urunId && s.GozId == gozId).Sum(s => s.Miktar);

    public void Dispose() => Db.Dispose();
}
