using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosGym.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class RolesYPermisosYAjustesNegocio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {

            migrationBuilder.AddColumn<Guid>(
                name: "rol_id",
                schema: "posgym",
                table: "usuarios",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ancho_ticket_mm",
                schema: "posgym",
                table: "gimnasios",
                type: "integer",
                nullable: false,
                defaultValue: 80);

            migrationBuilder.AddColumn<string>(
                name: "color_marca",
                schema: "posgym",
                table: "gimnasios",
                type: "character varying(7)",
                maxLength: 7,
                nullable: false,
                defaultValue: "#F5C400");

            migrationBuilder.AddColumn<string>(
                name: "encabezado_ticket",
                schema: "posgym",
                table: "gimnasios",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "logo",
                schema: "posgym",
                table: "gimnasios",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "mostrar_vigencia_en_ticket",
                schema: "posgym",
                table: "gimnasios",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "tema",
                schema: "posgym",
                table: "gimnasios",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Automatico");

            migrationBuilder.CreateTable(
                name: "roles",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    gimnasio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    es_sistema = table.Column<bool>(type: "boolean", nullable: false),
                    permisos = table.Column<List<string>>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_roles", x => x.id);
                    table.ForeignKey(
                        name: "fk_roles_gimnasios_gimnasio_id",
                        column: x => x.gimnasio_id,
                        principalSchema: "posgym",
                        principalTable: "gimnasios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Datos existentes: cada gimnasio recibe sus dos roles y cada usuario pasa a su equivalente
            // (Admin -> Administración, Cajero -> Caja). Recién después se borra la columna vieja "rol".
            migrationBuilder.Sql("""
                INSERT INTO posgym.roles (id, gimnasio_id, nombre, descripcion, es_sistema, permisos)
                SELECT gen_random_uuid(), g.id, 'Administración', 'Acceso total. No se puede modificar.', true, ARRAY[]::text[]
                FROM posgym.gimnasios g;

                INSERT INTO posgym.roles (id, gimnasio_id, nombre, descripcion, es_sistema, permisos)
                SELECT gen_random_uuid(), g.id, 'Caja', 'Cobra, maneja su turno de caja y registra alumnos.', false,
                       ARRAY['inicio.ver','cobros.crear','cobros.descuento','caja.operar','alumnos.ver','alumnos.editar']
                FROM posgym.gimnasios g;

                UPDATE posgym.usuarios u
                SET rol_id = r.id
                FROM posgym.roles r
                WHERE u.gimnasio_id = r.gimnasio_id
                  AND r.nombre = CASE u.rol WHEN 'Admin' THEN 'Administración' ELSE 'Caja' END;
                """);

            migrationBuilder.DropColumn(
                name: "rol",
                schema: "posgym",
                table: "usuarios");

            migrationBuilder.CreateIndex(
                name: "ix_usuarios_rol_id",
                schema: "posgym",
                table: "usuarios",
                column: "rol_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_usuarios_rol_segun_gimnasio",
                schema: "posgym",
                table: "usuarios",
                sql: "(gimnasio_id IS NULL) = (rol_id IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_roles_gimnasio_id_nombre",
                schema: "posgym",
                table: "roles",
                columns: new[] { "gimnasio_id", "nombre" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_roles_un_sistema",
                schema: "posgym",
                table: "roles",
                column: "gimnasio_id",
                unique: true,
                filter: "es_sistema");

            migrationBuilder.AddForeignKey(
                name: "fk_usuarios_roles_rol_id",
                schema: "posgym",
                table: "usuarios",
                column: "rol_id",
                principalSchema: "posgym",
                principalTable: "roles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_usuarios_roles_rol_id",
                schema: "posgym",
                table: "usuarios");

            migrationBuilder.DropTable(
                name: "roles",
                schema: "posgym");

            migrationBuilder.DropIndex(
                name: "ix_usuarios_rol_id",
                schema: "posgym",
                table: "usuarios");

            migrationBuilder.DropCheckConstraint(
                name: "ck_usuarios_rol_segun_gimnasio",
                schema: "posgym",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "rol_id",
                schema: "posgym",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "ancho_ticket_mm",
                schema: "posgym",
                table: "gimnasios");

            migrationBuilder.DropColumn(
                name: "color_marca",
                schema: "posgym",
                table: "gimnasios");

            migrationBuilder.DropColumn(
                name: "encabezado_ticket",
                schema: "posgym",
                table: "gimnasios");

            migrationBuilder.DropColumn(
                name: "logo",
                schema: "posgym",
                table: "gimnasios");

            migrationBuilder.DropColumn(
                name: "mostrar_vigencia_en_ticket",
                schema: "posgym",
                table: "gimnasios");

            migrationBuilder.DropColumn(
                name: "tema",
                schema: "posgym",
                table: "gimnasios");

            migrationBuilder.AddColumn<string>(
                name: "rol",
                schema: "posgym",
                table: "usuarios",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");
        }
    }
}
