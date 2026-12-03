using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace DepoStokTakip.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class Kamera : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Kameralar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DepoId = table.Column<int>(type: "integer", nullable: true),
                    Ad = table.Column<string>(type: "text", nullable: false),
                    Kaynak = table.Column<int>(type: "integer", nullable: false),
                    Adres = table.Column<string>(type: "text", nullable: true),
                    KameraTuru = table.Column<int>(type: "integer", nullable: false),
                    ForkliftNo = table.Column<string>(type: "text", nullable: true),
                    RampaId = table.Column<int>(type: "integer", nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AktifMi = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kameralar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Kameralar_Rampalar_RampaId",
                        column: x => x.RampaId,
                        principalTable: "Rampalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Kameralar_DepoId",
                table: "Kameralar",
                column: "DepoId");

            migrationBuilder.CreateIndex(
                name: "IX_Kameralar_RampaId",
                table: "Kameralar",
                column: "RampaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Kameralar");
        }
    }
}
