using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosGym.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class DeudasEnCobros : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_cobro_lineas_plan_o_producto",
                schema: "posgym",
                table: "cobro_lineas");

            migrationBuilder.AddColumn<bool>(
                name: "es_deuda",
                schema: "posgym",
                table: "cobros",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "pagado_con_cobro_id",
                schema: "posgym",
                table: "cobros",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "pagado_en",
                schema: "posgym",
                table: "cobros",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "saldo",
                schema: "posgym",
                table: "cobros",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "deuda_cobro_id",
                schema: "posgym",
                table: "cobro_lineas",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_cobros_gimnasio_id_es_deuda_saldo",
                schema: "posgym",
                table: "cobros",
                columns: new[] { "gimnasio_id", "es_deuda", "saldo" },
                filter: "es_deuda AND NOT anulado AND saldo > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_cobros_saldo",
                schema: "posgym",
                table: "cobros",
                sql: "saldo >= 0 AND saldo <= total");

            migrationBuilder.CreateIndex(
                name: "ix_cobro_lineas_deuda_cobro_id",
                schema: "posgym",
                table: "cobro_lineas",
                column: "deuda_cobro_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_cobro_lineas_plan_o_producto",
                schema: "posgym",
                table: "cobro_lineas",
                sql: "(plan_id IS NOT NULL)::int + (producto_id IS NOT NULL)::int + (deuda_cobro_id IS NOT NULL)::int = 1");

            migrationBuilder.AddForeignKey(
                name: "fk_cobro_lineas_cobros_deuda_cobro_id",
                schema: "posgym",
                table: "cobro_lineas",
                column: "deuda_cobro_id",
                principalSchema: "posgym",
                principalTable: "cobros",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // El rol Caja que ya existe arranca pudiendo dejar deuda, como el de los gimnasios nuevos (se puede quitar en Roles).
            migrationBuilder.Sql("""
                UPDATE posgym.roles SET permisos = array_append(permisos, 'cobros.deuda')
                WHERE nombre = 'Caja' AND NOT es_sistema AND NOT ('cobros.deuda' = ANY(permisos));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE posgym.roles SET permisos = array_remove(permisos, 'cobros.deuda');");

            migrationBuilder.DropForeignKey(
                name: "fk_cobro_lineas_cobros_deuda_cobro_id",
                schema: "posgym",
                table: "cobro_lineas");

            migrationBuilder.DropIndex(
                name: "ix_cobros_gimnasio_id_es_deuda_saldo",
                schema: "posgym",
                table: "cobros");

            migrationBuilder.DropCheckConstraint(
                name: "ck_cobros_saldo",
                schema: "posgym",
                table: "cobros");

            migrationBuilder.DropIndex(
                name: "ix_cobro_lineas_deuda_cobro_id",
                schema: "posgym",
                table: "cobro_lineas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_cobro_lineas_plan_o_producto",
                schema: "posgym",
                table: "cobro_lineas");

            migrationBuilder.DropColumn(
                name: "es_deuda",
                schema: "posgym",
                table: "cobros");

            migrationBuilder.DropColumn(
                name: "pagado_con_cobro_id",
                schema: "posgym",
                table: "cobros");

            migrationBuilder.DropColumn(
                name: "pagado_en",
                schema: "posgym",
                table: "cobros");

            migrationBuilder.DropColumn(
                name: "saldo",
                schema: "posgym",
                table: "cobros");

            migrationBuilder.DropColumn(
                name: "deuda_cobro_id",
                schema: "posgym",
                table: "cobro_lineas");

            migrationBuilder.AddCheckConstraint(
                name: "ck_cobro_lineas_plan_o_producto",
                schema: "posgym",
                table: "cobro_lineas",
                sql: "(plan_id IS NULL) <> (producto_id IS NULL)");
        }
    }
}
