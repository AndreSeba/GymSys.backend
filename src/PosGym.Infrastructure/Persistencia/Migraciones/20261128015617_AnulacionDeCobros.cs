using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosGym.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class AnulacionDeCobros : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "anulado_en",
                schema: "posgym",
                table: "cobros",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "anulado_por_nombre",
                schema: "posgym",
                table: "cobros",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "motivo_anulacion",
                schema: "posgym",
                table: "cobros",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "anulado_en",
                schema: "posgym",
                table: "cobros");

            migrationBuilder.DropColumn(
                name: "anulado_por_nombre",
                schema: "posgym",
                table: "cobros");

            migrationBuilder.DropColumn(
                name: "motivo_anulacion",
                schema: "posgym",
                table: "cobros");
        }
    }
}
