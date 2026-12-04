using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace DepoStokTakip.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class DegisiklikIzi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DegisiklikKayitlari",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Tarih = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    KullaniciId = table.Column<int>(type: "integer", nullable: true),
                    Varlik = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    KayitId = table.Column<int>(type: "integer", nullable: false),
                    KayitAdi = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Tur = table.Column<int>(type: "integer", nullable: false),
                    Alan = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    EskiDeger = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    YeniDeger = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DegisiklikKayitlari", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DegisiklikKayitlari_Tarih",
                table: "DegisiklikKayitlari",
                column: "Tarih");

            migrationBuilder.CreateIndex(
                name: "IX_DegisiklikKayitlari_Varlik_KayitId",
                table: "DegisiklikKayitlari",
                columns: new[] { "Varlik", "KayitId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DegisiklikKayitlari");
        }
    }
}
