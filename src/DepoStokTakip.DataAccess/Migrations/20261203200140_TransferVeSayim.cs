using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace DepoStokTakip.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class TransferVeSayim : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IkinciSayimBekliyor",
                table: "SayimSatirlari",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SayimAdedi",
                table: "SayimSatirlari",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "DepoTransferleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    No = table.Column<string>(type: "text", nullable: false),
                    KaynakDepoId = table.Column<int>(type: "integer", nullable: false),
                    HedefDepoId = table.Column<int>(type: "integer", nullable: false),
                    UrunId = table.Column<int>(type: "integer", nullable: false),
                    Miktar = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    Durum = table.Column<int>(type: "integer", nullable: false),
                    IsteyenId = table.Column<int>(type: "integer", nullable: true),
                    SevkTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    KabulTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DepoTransferleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DepoTransferleri_Urunler_UrunId",
                        column: x => x.UrunId,
                        principalTable: "Urunler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DepoTransferleri_No",
                table: "DepoTransferleri",
                column: "No",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DepoTransferleri_UrunId",
                table: "DepoTransferleri",
                column: "UrunId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DepoTransferleri");

            migrationBuilder.DropColumn(
                name: "IkinciSayimBekliyor",
                table: "SayimSatirlari");

            migrationBuilder.DropColumn(
                name: "SayimAdedi",
                table: "SayimSatirlari");
        }
    }
}
