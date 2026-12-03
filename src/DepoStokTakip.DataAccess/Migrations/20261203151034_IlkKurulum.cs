using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace DepoStokTakip.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class IlkKurulum : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Cariler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Kod = table.Column<string>(type: "text", nullable: false),
                    Unvan = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    VergiNo = table.Column<string>(type: "text", nullable: true),
                    Telefon = table.Column<string>(type: "text", nullable: true),
                    Eposta = table.Column<string>(type: "text", nullable: true),
                    Adres = table.Column<string>(type: "text", nullable: true),
                    Sehir = table.Column<string>(type: "text", nullable: true),
                    Ulke = table.Column<string>(type: "text", nullable: false),
                    CariTuru = table.Column<int>(type: "integer", nullable: false),
                    TeslimatAdresi = table.Column<string>(type: "text", nullable: true),
                    OrtalamaTedarikSuresiGun = table.Column<int>(type: "integer", nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cariler", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DepoBinalari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Kod = table.Column<string>(type: "text", nullable: false),
                    Ad = table.Column<string>(type: "text", nullable: false),
                    Adres = table.Column<string>(type: "text", nullable: true),
                    GenislikM = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    UzunlukM = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DepoBinalari", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IslemLoglari",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Tarih = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    KullaniciId = table.Column<int>(type: "integer", nullable: true),
                    Islem = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Detay = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IslemLoglari", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Kategoriler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Ad = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UstKategoriId = table.Column<int>(type: "integer", nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kategoriler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Kategoriler_Kategoriler_UstKategoriId",
                        column: x => x.UstKategoriId,
                        principalTable: "Kategoriler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Kullanicilar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    KullaniciAdi = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    AdSoyad = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Rol = table.Column<int>(type: "integer", nullable: false),
                    SifreOzeti = table.Column<string>(type: "text", nullable: false),
                    SifreTuzu = table.Column<string>(type: "text", nullable: false),
                    Tema = table.Column<int>(type: "integer", nullable: false),
                    SonGirisTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kullanicilar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SayimOturumlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SayimNo = table.Column<string>(type: "text", nullable: false),
                    Tip = table.Column<int>(type: "integer", nullable: false),
                    Durum = table.Column<int>(type: "integer", nullable: false),
                    Baslangic = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Bitis = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    BolgeId = table.Column<int>(type: "integer", nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SayimOturumlari", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TasimaAraclari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TasiyiciFirma = table.Column<string>(type: "text", nullable: false),
                    TasimaTuru = table.Column<int>(type: "integer", nullable: false),
                    GemiAdi = table.Column<string>(type: "text", nullable: true),
                    SeferNo = table.Column<string>(type: "text", nullable: true),
                    KonteynerNo = table.Column<string>(type: "text", nullable: true),
                    KonteynerTipi = table.Column<int>(type: "integer", nullable: true),
                    KalkisLimani = table.Column<string>(type: "text", nullable: true),
                    VarisLimani = table.Column<string>(type: "text", nullable: true),
                    GumrukDurumu = table.Column<int>(type: "integer", nullable: true),
                    Plaka = table.Column<string>(type: "text", nullable: true),
                    DorseTipi = table.Column<int>(type: "integer", nullable: true),
                    SoforAdi = table.Column<string>(type: "text", nullable: true),
                    SoforTelefon = table.Column<string>(type: "text", nullable: true),
                    PaletKapasitesi = table.Column<int>(type: "integer", nullable: true),
                    UcusNo = table.Column<string>(type: "text", nullable: true),
                    AwbNo = table.Column<string>(type: "text", nullable: true),
                    KalkisHavalimani = table.Column<string>(type: "text", nullable: true),
                    VarisHavalimani = table.Column<string>(type: "text", nullable: true),
                    KargoKapasitesiKg = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TasimaAraclari", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Siparisler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SiparisNo = table.Column<string>(type: "text", nullable: false),
                    Tarih = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IstenenTarih = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Durum = table.Column<int>(type: "integer", nullable: false),
                    Aciklama = table.Column<string>(type: "text", nullable: true),
                    CariId = table.Column<int>(type: "integer", nullable: false),
                    SiparisTuru = table.Column<int>(type: "integer", nullable: false),
                    Oncelik = table.Column<int>(type: "integer", nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Siparisler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Siparisler_Cariler_CariId",
                        column: x => x.CariId,
                        principalTable: "Cariler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Bolgeler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DepoBinasiId = table.Column<int>(type: "integer", nullable: false),
                    Kod = table.Column<string>(type: "text", nullable: false),
                    Ad = table.Column<string>(type: "text", nullable: false),
                    Tip = table.Column<int>(type: "integer", nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bolgeler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Bolgeler_DepoBinalari_DepoBinasiId",
                        column: x => x.DepoBinasiId,
                        principalTable: "DepoBinalari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Rampalar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DepoBinasiId = table.Column<int>(type: "integer", nullable: false),
                    Kod = table.Column<string>(type: "text", nullable: false),
                    Yon = table.Column<int>(type: "integer", nullable: false),
                    SogukRampa = table.Column<bool>(type: "boolean", nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Rampalar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Rampalar_DepoBinalari_DepoBinasiId",
                        column: x => x.DepoBinasiId,
                        principalTable: "DepoBinalari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Urunler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Sku = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Barkod = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Ad = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Aciklama = table.Column<string>(type: "text", nullable: true),
                    KategoriId = table.Column<int>(type: "integer", nullable: false),
                    Birim = table.Column<int>(type: "integer", nullable: false),
                    BirimFiyat = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    AgirlikKg = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    EnCm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    BoyCm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    YukseklikCm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    MinStok = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    MaxStok = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    LotTakibi = table.Column<bool>(type: "boolean", nullable: false),
                    SktTakibi = table.Column<bool>(type: "boolean", nullable: false),
                    SogukZincir = table.Column<bool>(type: "boolean", nullable: false),
                    FotografYolu = table.Column<string>(type: "text", nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Urunler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Urunler_Kategoriler_KategoriId",
                        column: x => x.KategoriId,
                        principalTable: "Kategoriler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Sevkiyatlar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SevkiyatNo = table.Column<string>(type: "text", nullable: false),
                    Yon = table.Column<int>(type: "integer", nullable: false),
                    Durum = table.Column<int>(type: "integer", nullable: false),
                    TasimaAraciId = table.Column<int>(type: "integer", nullable: false),
                    CariId = table.Column<int>(type: "integer", nullable: true),
                    CikisNoktasi = table.Column<string>(type: "text", nullable: false),
                    VarisNoktasi = table.Column<string>(type: "text", nullable: false),
                    MesafeKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    PlanlananCikis = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PlanlananVaris = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TahminiVaris = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GercekVaris = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AsnNo = table.Column<string>(type: "text", nullable: true),
                    Notlar = table.Column<string>(type: "text", nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sevkiyatlar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Sevkiyatlar_Cariler_CariId",
                        column: x => x.CariId,
                        principalTable: "Cariler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Sevkiyatlar_TasimaAraclari_TasimaAraciId",
                        column: x => x.TasimaAraciId,
                        principalTable: "TasimaAraclari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Raflar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BolgeId = table.Column<int>(type: "integer", nullable: false),
                    Koridor = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    RafNo = table.Column<int>(type: "integer", nullable: false),
                    KatSayisi = table.Column<int>(type: "integer", nullable: false),
                    KattakiGozSayisi = table.Column<int>(type: "integer", nullable: false),
                    KonumX = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    KonumY = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    GozGenislikM = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    KatYukseklikM = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    DerinlikM = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Raflar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Raflar_Bolgeler_BolgeId",
                        column: x => x.BolgeId,
                        principalTable: "Bolgeler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SiparisKalemleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SiparisId = table.Column<int>(type: "integer", nullable: false),
                    UrunId = table.Column<int>(type: "integer", nullable: false),
                    Miktar = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    KarsilananMiktar = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    BirimFiyat = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SiparisKalemleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SiparisKalemleri_Siparisler_SiparisId",
                        column: x => x.SiparisId,
                        principalTable: "Siparisler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SiparisKalemleri_Urunler_UrunId",
                        column: x => x.UrunId,
                        principalTable: "Urunler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StokHareketleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    HareketNo = table.Column<string>(type: "text", nullable: false),
                    Tarih = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UrunId = table.Column<int>(type: "integer", nullable: false),
                    Miktar = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    LotNo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Skt = table.Column<DateOnly>(type: "date", nullable: true),
                    KullaniciId = table.Column<int>(type: "integer", nullable: true),
                    BelgeNo = table.Column<string>(type: "text", nullable: true),
                    Aciklama = table.Column<string>(type: "text", nullable: true),
                    HareketTuru = table.Column<int>(type: "integer", nullable: false),
                    KaynakGozId = table.Column<int>(type: "integer", nullable: true),
                    MusteriId = table.Column<int>(type: "integer", nullable: true),
                    SiparisId = table.Column<int>(type: "integer", nullable: true),
                    GozId = table.Column<int>(type: "integer", nullable: true),
                    Neden = table.Column<int>(type: "integer", nullable: true),
                    HedefGozId = table.Column<int>(type: "integer", nullable: true),
                    TedarikciId = table.Column<int>(type: "integer", nullable: true),
                    SevkiyatId = table.Column<int>(type: "integer", nullable: true),
                    IadeNedeni = table.Column<string>(type: "text", nullable: true),
                    SistemMiktari = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                    SayilanMiktar = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                    SayimOturumuId = table.Column<int>(type: "integer", nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StokHareketleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StokHareketleri_Urunler_UrunId",
                        column: x => x.UrunId,
                        principalTable: "Urunler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RampaRandevulari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RampaId = table.Column<int>(type: "integer", nullable: false),
                    SevkiyatId = table.Column<int>(type: "integer", nullable: false),
                    Baslangic = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Bitis = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RampaRandevulari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RampaRandevulari_Rampalar_RampaId",
                        column: x => x.RampaId,
                        principalTable: "Rampalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RampaRandevulari_Sevkiyatlar_SevkiyatId",
                        column: x => x.SevkiyatId,
                        principalTable: "Sevkiyatlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SevkiyatDurumKayitlari",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SevkiyatId = table.Column<int>(type: "integer", nullable: false),
                    EskiDurum = table.Column<int>(type: "integer", nullable: false),
                    YeniDurum = table.Column<int>(type: "integer", nullable: false),
                    Zaman = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    KullaniciId = table.Column<int>(type: "integer", nullable: true),
                    Not = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SevkiyatDurumKayitlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SevkiyatDurumKayitlari_Sevkiyatlar_SevkiyatId",
                        column: x => x.SevkiyatId,
                        principalTable: "Sevkiyatlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SevkiyatKalemleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SevkiyatId = table.Column<int>(type: "integer", nullable: false),
                    UrunId = table.Column<int>(type: "integer", nullable: false),
                    BeklenenMiktar = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    GelenMiktar = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    HasarliMiktar = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    LotNo = table.Column<string>(type: "text", nullable: false),
                    Skt = table.Column<DateOnly>(type: "date", nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SevkiyatKalemleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SevkiyatKalemleri_Sevkiyatlar_SevkiyatId",
                        column: x => x.SevkiyatId,
                        principalTable: "Sevkiyatlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SevkiyatKalemleri_Urunler_UrunId",
                        column: x => x.UrunId,
                        principalTable: "Urunler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Gozler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RafId = table.Column<int>(type: "integer", nullable: false),
                    Kat = table.Column<int>(type: "integer", nullable: false),
                    Sira = table.Column<int>(type: "integer", nullable: false),
                    Kod = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Barkod = table.Column<string>(type: "text", nullable: false),
                    Tip = table.Column<int>(type: "integer", nullable: false),
                    KapasiteDm3 = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    MaxAgirlikKg = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    Kilitli = table.Column<bool>(type: "boolean", nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Gozler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Gozler_Raflar_RafId",
                        column: x => x.RafId,
                        principalTable: "Raflar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SayimSatirlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SayimOturumuId = table.Column<int>(type: "integer", nullable: false),
                    GozId = table.Column<int>(type: "integer", nullable: false),
                    UrunId = table.Column<int>(type: "integer", nullable: false),
                    LotNo = table.Column<string>(type: "text", nullable: false),
                    SistemMiktari = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    SayilanMiktar = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                    SayanKullaniciId = table.Column<int>(type: "integer", nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SayimSatirlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SayimSatirlari_Gozler_GozId",
                        column: x => x.GozId,
                        principalTable: "Gozler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SayimSatirlari_SayimOturumlari_SayimOturumuId",
                        column: x => x.SayimOturumuId,
                        principalTable: "SayimOturumlari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SayimSatirlari_Urunler_UrunId",
                        column: x => x.UrunId,
                        principalTable: "Urunler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StokKayitlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UrunId = table.Column<int>(type: "integer", nullable: false),
                    GozId = table.Column<int>(type: "integer", nullable: false),
                    LotNo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Skt = table.Column<DateOnly>(type: "date", nullable: true),
                    Miktar = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    RezerveMiktar = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StokKayitlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StokKayitlari_Gozler_GozId",
                        column: x => x.GozId,
                        principalTable: "Gozler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StokKayitlari_Urunler_UrunId",
                        column: x => x.UrunId,
                        principalTable: "Urunler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Bolgeler_DepoBinasiId_Kod",
                table: "Bolgeler",
                columns: new[] { "DepoBinasiId", "Kod" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Cariler_Kod",
                table: "Cariler",
                column: "Kod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DepoBinalari_Kod",
                table: "DepoBinalari",
                column: "Kod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Gozler_Barkod",
                table: "Gozler",
                column: "Barkod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Gozler_Kod",
                table: "Gozler",
                column: "Kod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Gozler_RafId",
                table: "Gozler",
                column: "RafId");

            migrationBuilder.CreateIndex(
                name: "IX_IslemLoglari_Tarih",
                table: "IslemLoglari",
                column: "Tarih");

            migrationBuilder.CreateIndex(
                name: "IX_Kategoriler_UstKategoriId",
                table: "Kategoriler",
                column: "UstKategoriId");

            migrationBuilder.CreateIndex(
                name: "IX_Kullanicilar_KullaniciAdi",
                table: "Kullanicilar",
                column: "KullaniciAdi",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Raflar_BolgeId_Koridor_RafNo",
                table: "Raflar",
                columns: new[] { "BolgeId", "Koridor", "RafNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Rampalar_DepoBinasiId_Kod",
                table: "Rampalar",
                columns: new[] { "DepoBinasiId", "Kod" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RampaRandevulari_RampaId_Baslangic",
                table: "RampaRandevulari",
                columns: new[] { "RampaId", "Baslangic" });

            migrationBuilder.CreateIndex(
                name: "IX_RampaRandevulari_SevkiyatId",
                table: "RampaRandevulari",
                column: "SevkiyatId");

            migrationBuilder.CreateIndex(
                name: "IX_SayimOturumlari_SayimNo",
                table: "SayimOturumlari",
                column: "SayimNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SayimSatirlari_GozId",
                table: "SayimSatirlari",
                column: "GozId");

            migrationBuilder.CreateIndex(
                name: "IX_SayimSatirlari_SayimOturumuId",
                table: "SayimSatirlari",
                column: "SayimOturumuId");

            migrationBuilder.CreateIndex(
                name: "IX_SayimSatirlari_UrunId",
                table: "SayimSatirlari",
                column: "UrunId");

            migrationBuilder.CreateIndex(
                name: "IX_SevkiyatDurumKayitlari_SevkiyatId",
                table: "SevkiyatDurumKayitlari",
                column: "SevkiyatId");

            migrationBuilder.CreateIndex(
                name: "IX_SevkiyatKalemleri_SevkiyatId",
                table: "SevkiyatKalemleri",
                column: "SevkiyatId");

            migrationBuilder.CreateIndex(
                name: "IX_SevkiyatKalemleri_UrunId",
                table: "SevkiyatKalemleri",
                column: "UrunId");

            migrationBuilder.CreateIndex(
                name: "IX_Sevkiyatlar_CariId",
                table: "Sevkiyatlar",
                column: "CariId");

            migrationBuilder.CreateIndex(
                name: "IX_Sevkiyatlar_Durum_TahminiVaris",
                table: "Sevkiyatlar",
                columns: new[] { "Durum", "TahminiVaris" });

            migrationBuilder.CreateIndex(
                name: "IX_Sevkiyatlar_SevkiyatNo",
                table: "Sevkiyatlar",
                column: "SevkiyatNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sevkiyatlar_TasimaAraciId",
                table: "Sevkiyatlar",
                column: "TasimaAraciId");

            migrationBuilder.CreateIndex(
                name: "IX_SiparisKalemleri_SiparisId",
                table: "SiparisKalemleri",
                column: "SiparisId");

            migrationBuilder.CreateIndex(
                name: "IX_SiparisKalemleri_UrunId",
                table: "SiparisKalemleri",
                column: "UrunId");

            migrationBuilder.CreateIndex(
                name: "IX_Siparisler_CariId",
                table: "Siparisler",
                column: "CariId");

            migrationBuilder.CreateIndex(
                name: "IX_Siparisler_SiparisNo",
                table: "Siparisler",
                column: "SiparisNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StokHareketleri_HareketNo",
                table: "StokHareketleri",
                column: "HareketNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StokHareketleri_UrunId_Tarih",
                table: "StokHareketleri",
                columns: new[] { "UrunId", "Tarih" });

            migrationBuilder.CreateIndex(
                name: "IX_StokKayitlari_GozId",
                table: "StokKayitlari",
                column: "GozId");

            migrationBuilder.CreateIndex(
                name: "IX_StokKayitlari_UrunId_GozId_LotNo",
                table: "StokKayitlari",
                columns: new[] { "UrunId", "GozId", "LotNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Urunler_Barkod",
                table: "Urunler",
                column: "Barkod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Urunler_KategoriId",
                table: "Urunler",
                column: "KategoriId");

            migrationBuilder.CreateIndex(
                name: "IX_Urunler_Sku",
                table: "Urunler",
                column: "Sku",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IslemLoglari");

            migrationBuilder.DropTable(
                name: "Kullanicilar");

            migrationBuilder.DropTable(
                name: "RampaRandevulari");

            migrationBuilder.DropTable(
                name: "SayimSatirlari");

            migrationBuilder.DropTable(
                name: "SevkiyatDurumKayitlari");

            migrationBuilder.DropTable(
                name: "SevkiyatKalemleri");

            migrationBuilder.DropTable(
                name: "SiparisKalemleri");

            migrationBuilder.DropTable(
                name: "StokHareketleri");

            migrationBuilder.DropTable(
                name: "StokKayitlari");

            migrationBuilder.DropTable(
                name: "Rampalar");

            migrationBuilder.DropTable(
                name: "SayimOturumlari");

            migrationBuilder.DropTable(
                name: "Sevkiyatlar");

            migrationBuilder.DropTable(
                name: "Siparisler");

            migrationBuilder.DropTable(
                name: "Gozler");

            migrationBuilder.DropTable(
                name: "Urunler");

            migrationBuilder.DropTable(
                name: "TasimaAraclari");

            migrationBuilder.DropTable(
                name: "Cariler");

            migrationBuilder.DropTable(
                name: "Raflar");

            migrationBuilder.DropTable(
                name: "Kategoriler");

            migrationBuilder.DropTable(
                name: "Bolgeler");

            migrationBuilder.DropTable(
                name: "DepoBinalari");
        }
    }
}
