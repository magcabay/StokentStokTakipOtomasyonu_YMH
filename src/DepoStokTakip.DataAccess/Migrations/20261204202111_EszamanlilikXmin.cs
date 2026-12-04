using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DepoStokTakip.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class EszamanlilikXmin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "StokKayitlari",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Siparisler",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "xmin",
                table: "StokKayitlari");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Siparisler");
        }
    }
}
