using DepoStokTakip.Entities.Cariler;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Ortak;
using DepoStokTakip.Entities.Sayim;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.Entities.Urunler;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.DataAccess;

public partial class DepoDbContext(DbContextOptions<DepoDbContext> options) : DbContext(options)
{
    /// <summary>Seçili depo. Boşsa süzme yapılmaz (genel merkez özetleri, kurulum aracı, testler).</summary>
    public int? AktifDepoId { get; set; }

    public override async Task<int> SaveChangesAsync(bool basaridaOnayla, CancellationToken ct = default)
    {
        DepoDamgala();
        var iz = DenetimTopla();
        try
        {
            var sayi = await base.SaveChangesAsync(basaridaOnayla, ct);
            if (DenetimYaz(iz)) await base.SaveChangesAsync(basaridaOnayla, ct);
            return sayi;
        }
        catch (DbUpdateConcurrencyException ex) when (ex is not EszamanliDegisiklikException) { throw new EszamanliDegisiklikException(ex); }
    }

    public override int SaveChanges(bool basaridaOnayla)
    {
        DepoDamgala();
        var iz = DenetimTopla();
        try
        {
            var sayi = base.SaveChanges(basaridaOnayla);
            if (DenetimYaz(iz)) base.SaveChanges(basaridaOnayla);
            return sayi;
        }
        catch (DbUpdateConcurrencyException ex) when (ex is not EszamanliDegisiklikException) { throw new EszamanliDegisiklikException(ex); }
    }

    /// <summary>Yeni hareket, sipariş, sevkiyat ve sayımlar seçili depoya yazılır.</summary>
    private void DepoDamgala()
    {
        if (AktifDepoId is null) return;
        foreach (var k in ChangeTracker.Entries<IDepoBagli>().Where(k => k.State == EntityState.Added && k.Entity.DepoId is null))
            k.Entity.DepoId = AktifDepoId;
    }

    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();
    public DbSet<IslemLogu> IslemLoglari => Set<IslemLogu>();
    public DbSet<DegisiklikKaydi> DegisiklikKayitlari => Set<DegisiklikKaydi>();

    public DbSet<Kategori> Kategoriler => Set<Kategori>();
    public DbSet<Urun> Urunler => Set<Urun>();

    public DbSet<DepoBinasi> DepoBinalari => Set<DepoBinasi>();
    public DbSet<Bolge> Bolgeler => Set<Bolge>();
    public DbSet<Raf> Raflar => Set<Raf>();
    public DbSet<Goz> Gozler => Set<Goz>();
    public DbSet<Rampa> Rampalar => Set<Rampa>();
    public DbSet<Kamera> Kameralar => Set<Kamera>();

    public DbSet<Cari> Cariler => Set<Cari>();
    public DbSet<Tedarikci> Tedarikciler => Set<Tedarikci>();
    public DbSet<Musteri> Musteriler => Set<Musteri>();

    public DbSet<StokKaydi> StokKayitlari => Set<StokKaydi>();
    public DbSet<StokRezervasyonu> StokRezervasyonlari => Set<StokRezervasyonu>();
    public DbSet<StokHareket> StokHareketleri => Set<StokHareket>();
    public DbSet<DepoTransferi> DepoTransferleri => Set<DepoTransferi>();

    public DbSet<TasimaAraci> TasimaAraclari => Set<TasimaAraci>();
    public DbSet<Sevkiyat> Sevkiyatlar => Set<Sevkiyat>();
    public DbSet<SevkiyatKalemi> SevkiyatKalemleri => Set<SevkiyatKalemi>();
    public DbSet<SevkiyatDurumKaydi> SevkiyatDurumKayitlari => Set<SevkiyatDurumKaydi>();
    public DbSet<RampaRandevusu> RampaRandevulari => Set<RampaRandevusu>();

    public DbSet<Siparis> Siparisler => Set<Siparis>();
    public DbSet<SiparisKalemi> SiparisKalemleri => Set<SiparisKalemi>();

    public DbSet<SayimOturumu> SayimOturumlari => Set<SayimOturumu>();
    public DbSet<SayimSatiri> SayimSatirlari => Set<SayimSatiri>();
    public DbSet<DonemKapanisi> DonemKapanislari => Set<DonemKapanisi>();
    public DbSet<DonemKapanisSatiri> DonemKapanisSatirlari => Set<DonemKapanisSatiri>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        // Para ve miktarlar: 18 basamak, 3 ondalık (kg, litre gibi birimler için)
        c.Properties<decimal>().HavePrecision(18, 3);
        // Enum'lar veritabanında sayı olarak tutulur
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        // ---------- Kullanıcılar ----------
        b.Entity<Kullanici>(e =>
        {
            e.HasIndex(x => x.KullaniciAdi).IsUnique();
            e.Property(x => x.KullaniciAdi).HasMaxLength(50);
            e.Property(x => x.AdSoyad).HasMaxLength(100);
        });
        b.Entity<IslemLogu>(e =>
        {
            e.HasIndex(x => x.Tarih);
            e.Property(x => x.Islem).HasMaxLength(100);
        });
        b.Entity<DegisiklikKaydi>(e =>
        {
            e.ToTable("DegisiklikKayitlari");
            e.HasIndex(x => new { x.Varlik, x.KayitId });
            e.HasIndex(x => x.Tarih);
            e.Property(x => x.Varlik).HasMaxLength(60);
            e.Property(x => x.Alan).HasMaxLength(60);
            e.Property(x => x.KayitAdi).HasMaxLength(200);
            e.Property(x => x.EskiDeger).HasMaxLength(500);
            e.Property(x => x.YeniDeger).HasMaxLength(500);
        });

        // ---------- Ürünler ----------
        b.Entity<Kategori>(e =>
        {
            e.Property(x => x.Ad).HasMaxLength(100);
            e.HasOne(x => x.UstKategori).WithMany(x => x.AltKategoriler)
             .HasForeignKey(x => x.UstKategoriId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Urun>().HasDiscriminator<int>("UrunTuru").HasValue<Urun>(0).HasValue<IplikUrunu>(1);
        b.Entity<IplikUrunu>().Property(x => x.BobinKg).HasPrecision(8, 3);
        b.Entity<Urun>(e =>
        {
            e.HasIndex(x => x.Sku).IsUnique();
            e.HasIndex(x => x.Barkod).IsUnique();
            e.Property(x => x.Sku).HasMaxLength(50);
            e.Property(x => x.Barkod).HasMaxLength(50);
            e.Property(x => x.Ad).HasMaxLength(200);
            e.Property(x => x.BirimFiyat).HasPrecision(18, 2);
            e.HasOne(x => x.Kategori).WithMany().HasForeignKey(x => x.KategoriId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- Lokasyon ----------
        b.Entity<DepoBinasi>(e =>
        {
            e.HasDiscriminator<int>("DepoTuru")
             .HasValue<AnaDagitimMerkezi>(1)
             .HasValue<BolgeDeposu>(2)
             .HasValue<FabrikaDeposu>(3)
             .HasValue<LimanAntreposu>(4);
            e.HasIndex(x => x.Kod).IsUnique();
        });
        b.Entity<Bolge>(e =>
        {
            e.HasIndex(x => new { x.DepoBinasiId, x.Kod }).IsUnique();
            e.HasOne(x => x.DepoBinasi).WithMany(x => x.Bolgeler).HasForeignKey(x => x.DepoBinasiId);
        });
        b.Entity<Raf>(e =>
        {
            e.HasIndex(x => new { x.BolgeId, x.Koridor, x.RafNo }).IsUnique();
            e.Property(x => x.Koridor).HasMaxLength(5);
            e.HasOne(x => x.Bolge).WithMany(x => x.Raflar).HasForeignKey(x => x.BolgeId);
        });
        b.Entity<Goz>(e =>
        {
            e.HasIndex(x => x.Kod).IsUnique();
            e.HasIndex(x => x.Barkod).IsUnique();
            e.Property(x => x.Kod).HasMaxLength(20);
            e.HasOne(x => x.Raf).WithMany(x => x.Gozler).HasForeignKey(x => x.RafId);
        });
        b.Entity<Rampa>(e =>
        {
            e.HasIndex(x => new { x.DepoBinasiId, x.Kod }).IsUnique();
            e.HasOne(x => x.DepoBinasi).WithMany(x => x.Rampalar).HasForeignKey(x => x.DepoBinasiId);
        });

        b.Entity<Kamera>(e =>
        {
            e.HasDiscriminator<int>("KameraTuru").HasValue<RampaKamerasi>(1).HasValue<ForkliftKamerasi>(2);
            e.HasIndex(x => x.DepoId);
        });

        // ---------- Cariler (TPH: tek tablo, "CariTuru" sütunu ile ayrılır) ----------
        b.Entity<Cari>(e =>
        {
            e.ToTable("Cariler");
            e.HasDiscriminator<int>("CariTuru")
             .HasValue<Tedarikci>(1)
             .HasValue<Musteri>(2);
            e.HasIndex(x => x.Kod).IsUnique();
            e.Property(x => x.Unvan).HasMaxLength(200);
        });

        // ---------- Stok ----------
        b.Entity<StokKaydi>(e =>
        {
            e.HasIndex(x => new { x.UrunId, x.GozId, x.LotNo }).IsUnique();
            e.Property(x => x.LotNo).HasMaxLength(50);
            e.Property(x => x.Miktar);
            e.Property(x => x.RezerveMiktar);
            e.HasOne(x => x.Urun).WithMany().HasForeignKey(x => x.UrunId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Goz).WithMany().HasForeignKey(x => x.GozId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<StokRezervasyonu>(e =>
        {
            e.HasIndex(x => x.SiparisId);
            e.HasOne(x => x.Goz).WithMany().HasForeignKey(x => x.GozId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Urun).WithMany().HasForeignKey(x => x.UrunId).OnDelete(DeleteBehavior.Restrict);
        });

        // Stok hareketleri: TPH. Aynı anlamdaki alanlar (HedefGozId, KaynakGozId, GozId, MusteriId) tek sütunu paylaşır.
        b.Entity<StokHareket>(e =>
        {
            e.ToTable("StokHareketleri");
            e.HasDiscriminator<int>("HareketTuru")
             .HasValue<GirisHareketi>((int)HareketTuru.Giris)
             .HasValue<CikisHareketi>((int)HareketTuru.Cikis)
             .HasValue<TransferHareketi>((int)HareketTuru.Transfer)
             .HasValue<SayimDuzeltmeHareketi>((int)HareketTuru.SayimDuzeltme)
             .HasValue<FireHareketi>((int)HareketTuru.Fire)
             .HasValue<IadeHareketi>((int)HareketTuru.Iade)
             .HasValue<TedarikciIadeHareketi>((int)HareketTuru.TedarikciIade)
             .HasValue<DepoSevkHareketi>((int)HareketTuru.DepoSevk)
             .HasValue<DepoKabulHareketi>((int)HareketTuru.DepoKabul);
            e.HasIndex(x => x.HareketNo).IsUnique();
            e.HasIndex(x => new { x.UrunId, x.Tarih });
            e.Property(x => x.LotNo).HasMaxLength(50);
            e.HasOne(x => x.Urun).WithMany().HasForeignKey(x => x.UrunId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<DepoSevkHareketi>().Property(x => x.KaynakGozId).HasColumnName("KaynakGozId");
        b.Entity<DepoKabulHareketi>().Property(x => x.HedefGozId).HasColumnName("HedefGozId");
        b.Entity<DepoTransferi>(e =>
        {
            e.HasIndex(x => x.No).IsUnique();
            e.Property(x => x.Durum);
            e.Property(x => x.SevkTarihi);
            e.Property(x => x.KabulTarihi);
            e.HasOne(x => x.Urun).WithMany().HasForeignKey(x => x.UrunId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<GirisHareketi>().Property(x => x.HedefGozId).HasColumnName("HedefGozId");
        b.Entity<TransferHareketi>().Property(x => x.HedefGozId).HasColumnName("HedefGozId");
        b.Entity<IadeHareketi>().Property(x => x.HedefGozId).HasColumnName("HedefGozId");
        b.Entity<CikisHareketi>().Property(x => x.KaynakGozId).HasColumnName("KaynakGozId");
        b.Entity<TedarikciIadeHareketi>().Property(x => x.KaynakGozId).HasColumnName("KaynakGozId");
        b.Entity<TedarikciIadeHareketi>().Property(x => x.TedarikciId).HasColumnName("TedarikciId");
        b.Entity<GirisHareketi>().Property(x => x.TedarikciId).HasColumnName("TedarikciId");
        b.Entity<TransferHareketi>().Property(x => x.KaynakGozId).HasColumnName("KaynakGozId");
        b.Entity<SayimDuzeltmeHareketi>().Property(x => x.GozId).HasColumnName("GozId");
        b.Entity<FireHareketi>().Property(x => x.GozId).HasColumnName("GozId");
        b.Entity<CikisHareketi>().Property(x => x.MusteriId).HasColumnName("MusteriId");
        b.Entity<IadeHareketi>().Property(x => x.MusteriId).HasColumnName("MusteriId");

        // ---------- Lojistik ----------
        b.Entity<TasimaAraci>(e =>
        {
            e.ToTable("TasimaAraclari");
            e.HasDiscriminator<int>("TasimaTuru")
             .HasValue<Tir>((int)TasimaTuru.Tir)
             .HasValue<Gemi>((int)TasimaTuru.Gemi)
             .HasValue<Ucak>((int)TasimaTuru.Ucak);
        });
        b.Entity<Sevkiyat>(e =>
        {
            e.HasIndex(x => x.SevkiyatNo).IsUnique();
            e.HasIndex(x => new { x.Durum, x.TahminiVaris });
            e.Property(x => x.Durum);
            e.HasOne(x => x.TasimaAraci).WithMany().HasForeignKey(x => x.TasimaAraciId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Cari).WithMany().HasForeignKey(x => x.CariId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Kalemler).WithOne(x => x.Sevkiyat).HasForeignKey(x => x.SevkiyatId);
            e.HasMany(x => x.DurumGecmisi).WithOne().HasForeignKey(x => x.SevkiyatId);
        });
        b.Entity<SevkiyatKalemi>(e =>
            e.HasOne(x => x.Urun).WithMany().HasForeignKey(x => x.UrunId).OnDelete(DeleteBehavior.Restrict));
        b.Entity<RampaRandevusu>(e =>
        {
            e.HasIndex(x => new { x.RampaId, x.Baslangic });
            e.HasOne(x => x.Rampa).WithMany().HasForeignKey(x => x.RampaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Sevkiyat).WithMany().HasForeignKey(x => x.SevkiyatId);
        });

        // ---------- Siparişler (TPH) ----------
        b.Entity<Siparis>(e =>
        {
            e.ToTable("Siparisler");
            e.HasDiscriminator<int>("SiparisTuru")
             .HasValue<SatinAlmaSiparisi>(1)
             .HasValue<SatisSiparisi>(2);
            e.HasIndex(x => x.SiparisNo).IsUnique();
            e.HasOne(x => x.Cari).WithMany().HasForeignKey(x => x.CariId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Kalemler).WithOne(x => x.Siparis).HasForeignKey(x => x.SiparisId);
        });
        b.Entity<SiparisKalemi>(e =>
        {
            e.Property(x => x.BirimFiyat).HasPrecision(18, 2);
            e.HasOne(x => x.Urun).WithMany().HasForeignKey(x => x.UrunId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- Sayım ----------
        b.Entity<SayimOturumu>(e =>
        {
            e.HasIndex(x => x.SayimNo).IsUnique();
            e.HasMany(x => x.Satirlar).WithOne(x => x.SayimOturumu).HasForeignKey(x => x.SayimOturumuId);
        });
        b.Entity<SayimSatiri>(e =>
        {
            e.HasOne(x => x.Goz).WithMany().HasForeignKey(x => x.GozId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Urun).WithMany().HasForeignKey(x => x.UrunId).OnDelete(DeleteBehavior.Restrict);
        });

        // Tüm varlıklarda pasif/aktif bayrağı (private set) eşlensin
        foreach (var tip in b.Model.GetEntityTypes().Where(t => typeof(BaseEntity).IsAssignableFrom(t.ClrType) && t.BaseType == null))
            b.Entity(tip.ClrType).Property(nameof(BaseEntity.AktifMi));

        DepoSuzgecleri(b);
        SurumBelirtecleri(b);
    }

    /// <summary>Aktif depo seçiliyken her ekran yalnız o deponun verisini görür; servislerin bunu bilmesi gerekmez.</summary>
    private void DepoSuzgecleri(ModelBuilder b)
    {
        b.Entity<Bolge>().HasQueryFilter(x => AktifDepoId == null || x.DepoBinasiId == AktifDepoId);
        b.Entity<Rampa>().HasQueryFilter(x => AktifDepoId == null || x.DepoBinasiId == AktifDepoId);
        b.Entity<Raf>().HasQueryFilter(x => AktifDepoId == null || x.Bolge!.DepoBinasiId == AktifDepoId);
        b.Entity<Goz>().HasQueryFilter(x => AktifDepoId == null || x.Raf!.Bolge!.DepoBinasiId == AktifDepoId);
        b.Entity<StokKaydi>().HasQueryFilter(x => AktifDepoId == null || x.Goz!.Raf!.Bolge!.DepoBinasiId == AktifDepoId);
        b.Entity<StokRezervasyonu>().HasQueryFilter(x => AktifDepoId == null || x.Goz!.Raf!.Bolge!.DepoBinasiId == AktifDepoId);
        b.Entity<RampaRandevusu>().HasQueryFilter(x => AktifDepoId == null || x.Rampa!.DepoBinasiId == AktifDepoId);
        b.Entity<StokHareket>().HasQueryFilter(x => AktifDepoId == null || x.DepoId == AktifDepoId);
        b.Entity<Siparis>().HasQueryFilter(x => AktifDepoId == null || x.DepoId == AktifDepoId);
        b.Entity<Sevkiyat>().HasQueryFilter(x => AktifDepoId == null || x.DepoId == AktifDepoId);
        b.Entity<SayimOturumu>().HasQueryFilter(x => AktifDepoId == null || x.DepoId == AktifDepoId);
        b.Entity<SayimSatiri>().HasQueryFilter(x => AktifDepoId == null || x.SayimOturumu!.DepoId == AktifDepoId);
        b.Entity<DonemKapanisi>().HasQueryFilter(x => AktifDepoId == null || x.DepoId == null || x.DepoId == AktifDepoId);
        b.Entity<DonemKapanisi>().HasIndex(x => new { x.DepoId, x.Yil, x.Ay });
        b.Entity<DonemKapanisSatiri>().Property(x => x.UrunAdi).HasMaxLength(200);
        b.Entity<Kamera>().HasQueryFilter(x => AktifDepoId == null || x.DepoId == AktifDepoId);
        b.Entity<StokHareket>().HasIndex(x => new { x.DepoId, x.Tarih });
    }

    /// <summary>ISurumlu varlıklarda PostgreSQL xmin sistem sütunu eşzamanlılık belirteci olur; bellek içi testlerde yok sayılır.</summary>
    private void SurumBelirtecleri(ModelBuilder b)
    {
        foreach (var tur in b.Model.GetEntityTypes().Where(t => t.BaseType is null && typeof(ISurumlu).IsAssignableFrom(t.ClrType)).ToList())
        {
            if (Database.IsNpgsql())
                b.Entity(tur.ClrType).Property(nameof(ISurumlu.Surum)).HasColumnName("xmin").HasColumnType("xid")
                    .ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
            else b.Entity(tur.ClrType).Ignore(nameof(ISurumlu.Surum));
        }
    }
}
