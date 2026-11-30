using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosGym.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class ProductosStockCategoriaFoto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "categoria",
                schema: "posgym",
                table: "productos",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "controla_stock",
                schema: "posgym",
                table: "productos",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "imagen",
                schema: "posgym",
                table: "productos",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "stock",
                schema: "posgym",
                table: "productos",
                type: "integer",
                nullable: false,
                defaultValue: 0);
            // xmin es columna de sistema de Postgres: ya existe, solo se usa como token de concurrencia.

            migrationBuilder.AddCheckConstraint(
                name: "ck_productos_stock_no_negativo",
                schema: "posgym",
                table: "productos",
                sql: "stock >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_productos_stock_no_negativo",
                schema: "posgym",
                table: "productos");

            migrationBuilder.DropColumn(
                name: "categoria",
                schema: "posgym",
                table: "productos");

            migrationBuilder.DropColumn(
                name: "controla_stock",
                schema: "posgym",
                table: "productos");

            migrationBuilder.DropColumn(
                name: "imagen",
                schema: "posgym",
                table: "productos");

            migrationBuilder.DropColumn(
                name: "stock",
                schema: "posgym",
                table: "productos");
        }
    }
}
