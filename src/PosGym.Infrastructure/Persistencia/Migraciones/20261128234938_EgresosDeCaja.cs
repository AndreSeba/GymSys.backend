using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosGym.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class EgresosDeCaja : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "total_gastos",
                schema: "posgym",
                table: "turnos_caja",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "total_retiros",
                schema: "posgym",
                table: "turnos_caja",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "egresos_caja",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    gimnasio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    turno_caja_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    concepto = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    monto = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    anulado = table.Column<bool>(type: "boolean", nullable: false),
                    anulado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    anulado_por_nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_egresos_caja", x => x.id);
                    table.CheckConstraint("ck_egresos_caja_monto_positivo", "monto > 0");
                    table.ForeignKey(
                        name: "fk_egresos_caja_gimnasios_gimnasio_id",
                        column: x => x.gimnasio_id,
                        principalSchema: "posgym",
                        principalTable: "gimnasios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_egresos_caja_turnos_caja_turno_caja_id",
                        column: x => x.turno_caja_id,
                        principalSchema: "posgym",
                        principalTable: "turnos_caja",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_egresos_caja_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "posgym",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_egresos_caja_gimnasio_id",
                schema: "posgym",
                table: "egresos_caja",
                column: "gimnasio_id");

            migrationBuilder.CreateIndex(
                name: "ix_egresos_caja_turno_caja_id",
                schema: "posgym",
                table: "egresos_caja",
                column: "turno_caja_id");

            migrationBuilder.CreateIndex(
                name: "ix_egresos_caja_usuario_id",
                schema: "posgym",
                table: "egresos_caja",
                column: "usuario_id");

            // El rol "Caja" que ya existía recibe el permiso nuevo de egresos (es lo que trae el rol para un gimnasio nuevo).
            migrationBuilder.Sql("""
                UPDATE posgym.roles SET permisos = array_append(permisos, 'caja.egresos')
                WHERE NOT es_sistema AND nombre = 'Caja' AND NOT ('caja.egresos' = ANY(permisos));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "egresos_caja",
                schema: "posgym");

            migrationBuilder.DropColumn(
                name: "total_gastos",
                schema: "posgym",
                table: "turnos_caja");

            migrationBuilder.DropColumn(
                name: "total_retiros",
                schema: "posgym",
                table: "turnos_caja");
        }
    }
}
