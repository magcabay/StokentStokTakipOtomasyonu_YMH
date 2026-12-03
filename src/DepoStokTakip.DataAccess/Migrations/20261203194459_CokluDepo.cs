using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DepoStokTakip.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class CokluDepo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DepoId",
                table: "StokHareketleri",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DepoId",
                table: "Siparisler",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DepoId",
                table: "Sevkiyatlar",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DepoId",
                table: "SayimOturumlari",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Birim",
                table: "Kullanicilar",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DepoId",
                table: "Kullanicilar",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Boylam",
                table: "DepoBinalari",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<string>(
                name: "CografiBolge",
                table: "DepoBinalari",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "DepoTuru",
                table: "DepoBinalari",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<double>(
                name: "Enlem",
                table: "DepoBinalari",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<string>(
                name: "GozOnEki",
                table: "DepoBinalari",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Il",
                table: "DepoBinalari",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_StokRezervasyonlari_GozId",
                table: "StokRezervasyonlari",
                column: "GozId");

            migrationBuilder.CreateIndex(
                name: "IX_StokHareketleri_DepoId_Tarih",
                table: "StokHareketleri",
                columns: new[] { "DepoId", "Tarih" });

            migrationBuilder.AddForeignKey(
                name: "FK_StokRezervasyonlari_Gozler_GozId",
                table: "StokRezervasyonlari",
                column: "GozId",
                principalTable: "Gozler",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StokRezervasyonlari_Gozler_GozId",
                table: "StokRezervasyonlari");

            migrationBuilder.DropIndex(
                name: "IX_StokRezervasyonlari_GozId",
                table: "StokRezervasyonlari");

            migrationBuilder.DropIndex(
                name: "IX_StokHareketleri_DepoId_Tarih",
                table: "StokHareketleri");

            migrationBuilder.DropColumn(
                name: "DepoId",
                table: "StokHareketleri");

            migrationBuilder.DropColumn(
                name: "DepoId",
                table: "Siparisler");

            migrationBuilder.DropColumn(
                name: "DepoId",
                table: "Sevkiyatlar");

            migrationBuilder.DropColumn(
                name: "DepoId",
                table: "SayimOturumlari");

            migrationBuilder.DropColumn(
                name: "Birim",
                table: "Kullanicilar");

            migrationBuilder.DropColumn(
                name: "DepoId",
                table: "Kullanicilar");

            migrationBuilder.DropColumn(
                name: "Boylam",
                table: "DepoBinalari");

            migrationBuilder.DropColumn(
                name: "CografiBolge",
                table: "DepoBinalari");

            migrationBuilder.DropColumn(
                name: "DepoTuru",
                table: "DepoBinalari");

            migrationBuilder.DropColumn(
                name: "Enlem",
                table: "DepoBinalari");

            migrationBuilder.DropColumn(
                name: "GozOnEki",
                table: "DepoBinalari");

            migrationBuilder.DropColumn(
                name: "Il",
                table: "DepoBinalari");
        }
    }
}
