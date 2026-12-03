using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DepoStokTakip.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class IplikUrunu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "BobinKg",
                table: "Urunler",
                type: "numeric(8,3)",
                precision: 8,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EgirmeTipi",
                table: "Urunler",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Harman",
                table: "Urunler",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "KolidekiBobin",
                table: "Urunler",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "KullanimAlani",
                table: "Urunler",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Numara",
                table: "Urunler",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "NumaraSistemi",
                table: "Urunler",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Renk",
                table: "Urunler",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UrunTuru",
                table: "Urunler",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BobinKg",
                table: "Urunler");

            migrationBuilder.DropColumn(
                name: "EgirmeTipi",
                table: "Urunler");

            migrationBuilder.DropColumn(
                name: "Harman",
                table: "Urunler");

            migrationBuilder.DropColumn(
                name: "KolidekiBobin",
                table: "Urunler");

            migrationBuilder.DropColumn(
                name: "KullanimAlani",
                table: "Urunler");

            migrationBuilder.DropColumn(
                name: "Numara",
                table: "Urunler");

            migrationBuilder.DropColumn(
                name: "NumaraSistemi",
                table: "Urunler");

            migrationBuilder.DropColumn(
                name: "Renk",
                table: "Urunler");

            migrationBuilder.DropColumn(
                name: "UrunTuru",
                table: "Urunler");
        }
    }
}
