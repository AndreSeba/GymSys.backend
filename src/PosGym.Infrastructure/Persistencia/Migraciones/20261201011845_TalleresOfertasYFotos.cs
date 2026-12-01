using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosGym.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class TalleresOfertasYFotos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "cupo",
                schema: "posgym",
                table: "planes",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "detalle_horario",
                schema: "posgym",
                table: "planes",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "es_taller",
                schema: "posgym",
                table: "planes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "fecha_fin",
                schema: "posgym",
                table: "planes",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "fecha_inicio",
                schema: "posgym",
                table: "planes",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "imagen",
                schema: "posgym",
                table: "planes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "imagen",
                schema: "posgym",
                table: "disciplinas",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ofertas",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    gimnasio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sucursal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    valor = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    desde = table.Column<DateOnly>(type: "date", nullable: true),
                    hasta = table.Column<DateOnly>(type: "date", nullable: true),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    plan_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ofertas", x => x.id);
                    table.ForeignKey(
                        name: "fk_ofertas_gimnasios_gimnasio_id",
                        column: x => x.gimnasio_id,
                        principalSchema: "posgym",
                        principalTable: "gimnasios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ofertas_sucursales_sucursal_id",
                        column: x => x.sucursal_id,
                        principalSchema: "posgym",
                        principalTable: "sucursales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ofertas_gimnasio_id",
                schema: "posgym",
                table: "ofertas",
                column: "gimnasio_id");

            migrationBuilder.CreateIndex(
                name: "ix_ofertas_sucursal_id",
                schema: "posgym",
                table: "ofertas",
                column: "sucursal_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ofertas",
                schema: "posgym");

            migrationBuilder.DropColumn(
                name: "cupo",
                schema: "posgym",
                table: "planes");

            migrationBuilder.DropColumn(
                name: "detalle_horario",
                schema: "posgym",
                table: "planes");

            migrationBuilder.DropColumn(
                name: "es_taller",
                schema: "posgym",
                table: "planes");

            migrationBuilder.DropColumn(
                name: "fecha_fin",
                schema: "posgym",
                table: "planes");

            migrationBuilder.DropColumn(
                name: "fecha_inicio",
                schema: "posgym",
                table: "planes");

            migrationBuilder.DropColumn(
                name: "imagen",
                schema: "posgym",
                table: "planes");

            migrationBuilder.DropColumn(
                name: "imagen",
                schema: "posgym",
                table: "disciplinas");
        }
    }
}
