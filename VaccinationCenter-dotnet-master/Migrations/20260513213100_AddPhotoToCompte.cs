using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VaccinationCenter.Migrations
{
    /// <inheritdoc />
    public partial class AddPhotoToCompte : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Comptes",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "Nom",
                table: "Comptes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PhotoPath",
                table: "Comptes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Prenom",
                table: "Comptes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Comptes",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "CreatedAt", "Nom", "Password", "PhotoPath", "Prenom" },
                values: new object[] { new DateTime(2026, 5, 13, 22, 30, 58, 806, DateTimeKind.Local).AddTicks(1968), null, "$2a$11$QBIVj.oyr3GH.pnQmwohcOirVtrWvwf8f0JPAuOe3nAulEl6zM55O", null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Comptes");

            migrationBuilder.DropColumn(
                name: "Nom",
                table: "Comptes");

            migrationBuilder.DropColumn(
                name: "PhotoPath",
                table: "Comptes");

            migrationBuilder.DropColumn(
                name: "Prenom",
                table: "Comptes");

            migrationBuilder.UpdateData(
                table: "Comptes",
                keyColumn: "Id",
                keyValue: 1,
                column: "Password",
                value: "$2a$11$pXUAnqgR07cDjU9TuYbAWekKzptmBYTSfPNWRocg1S2EomwuqS3R.");
        }
    }
}
