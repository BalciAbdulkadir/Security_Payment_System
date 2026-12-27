using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gos_deneme.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Kullaniciler",
                columns: table => new
                {
                    KullaniciID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KullaniciAdi = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Password = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Rol = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MusteriID = table.Column<int>(type: "int", nullable: true),
                    SaticiID = table.Column<int>(type: "int", nullable: true),
                    Ad = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Soyad = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Bakiye = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kullaniciler", x => x.KullaniciID);
                });

            migrationBuilder.CreateTable(
                name: "Siparisler",
                columns: table => new
                {
                    SiparisID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MusteriID = table.Column<int>(type: "int", nullable: true),
                    SaticiID = table.Column<int>(type: "int", nullable: true),
                    SiparisTarih = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SiparisDurum = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OdemeDurumu = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OdemeTutar = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    UrunAdi = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Email = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MusteriOnay = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Siparisler", x => x.SiparisID);
                    table.ForeignKey(
                        name: "FK_Siparisler_Kullaniciler_MusteriID",
                        column: x => x.MusteriID,
                        principalTable: "Kullaniciler",
                        principalColumn: "KullaniciID");
                    table.ForeignKey(
                        name: "FK_Siparisler_Kullaniciler_SaticiID",
                        column: x => x.SaticiID,
                        principalTable: "Kullaniciler",
                        principalColumn: "KullaniciID");
                });

            migrationBuilder.CreateTable(
                name: "Anlasmazliklar",
                columns: table => new
                {
                    AnlasmazlikID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SiparisID = table.Column<int>(type: "int", nullable: false),
                    AnlasmazlikTarih = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AnlasmazlikNedeni = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AnlasmazlikDurumu = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Anlasmazliklar", x => x.AnlasmazlikID);
                    table.ForeignKey(
                        name: "FK_Anlasmazliklar_Siparisler_SiparisID",
                        column: x => x.SiparisID,
                        principalTable: "Siparisler",
                        principalColumn: "SiparisID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Odemeler",
                columns: table => new
                {
                    SiparisID = table.Column<int>(type: "int", nullable: false),
                    OdemeGun = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OdemeTutar = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    KartNo = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SonKullanmaTarihi = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CVV = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Odemeler", x => x.SiparisID);
                    table.ForeignKey(
                        name: "FK_Odemeler_Siparisler_SiparisID",
                        column: x => x.SiparisID,
                        principalTable: "Siparisler",
                        principalColumn: "SiparisID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Anlasmazliklar_SiparisID",
                table: "Anlasmazliklar",
                column: "SiparisID");

            migrationBuilder.CreateIndex(
                name: "IX_Kullaniciler_Email",
                table: "Kullaniciler",
                column: "Email",
                unique: true,
                filter: "[Email] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Siparisler_MusteriID",
                table: "Siparisler",
                column: "MusteriID");

            migrationBuilder.CreateIndex(
                name: "IX_Siparisler_SaticiID",
                table: "Siparisler",
                column: "SaticiID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Anlasmazliklar");

            migrationBuilder.DropTable(
                name: "Odemeler");

            migrationBuilder.DropTable(
                name: "Siparisler");

            migrationBuilder.DropTable(
                name: "Kullaniciler");
        }
    }
}
