using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosGym.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class NombreDeUsuario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "nombre_usuario",
                schema: "posgym",
                table: "usuarios",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            // Los usuarios que ya existen entran con la parte del correo antes de la arroba (con número si se repite).
            migrationBuilder.Sql(@"UPDATE posgym.usuarios u SET nombre_usuario = x.nuevo FROM (
                SELECT id, CASE WHEN rn = 1 THEN base ELSE base || rn::text END AS nuevo FROM (
                    SELECT id, left(regexp_replace(lower(split_part(email, '@', 1)), '[^a-z0-9._-]', '', 'g'), 26) AS base,
                           row_number() OVER (PARTITION BY left(regexp_replace(lower(split_part(email, '@', 1)), '[^a-z0-9._-]', '', 'g'), 26) ORDER BY id) AS rn
                    FROM posgym.usuarios) t) x WHERE u.id = x.id;");

            migrationBuilder.CreateIndex(
                name: "ix_usuarios_nombre_usuario",
                schema: "posgym",
                table: "usuarios",
                column: "nombre_usuario",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_usuarios_nombre_usuario",
                schema: "posgym",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "nombre_usuario",
                schema: "posgym",
                table: "usuarios");
        }
    }
}
