using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosGym.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Sucursales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. La tabla de sucursales.
            migrationBuilder.CreateTable(
                name: "sucursales",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    gimnasio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    direccion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    telefono = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ultimo_numero_cobro = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sucursales", x => x.id);
                    table.ForeignKey(
                        name: "fk_sucursales_gimnasios_gimnasio_id",
                        column: x => x.gimnasio_id,
                        principalSchema: "posgym",
                        principalTable: "gimnasios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sucursales_gimnasio_id_nombre",
                schema: "posgym",
                table: "sucursales",
                columns: new[] { "gimnasio_id", "nombre" },
                unique: true);

            // 2. Cada gimnasio que ya existe recibe su sucursal "Principal" con su dirección, su teléfono y el correlativo
            //    de tickets por donde iba (así la numeración sigue sin saltos ni repetidos).
            migrationBuilder.Sql(@"
                INSERT INTO posgym.sucursales (id, gimnasio_id, nombre, direccion, telefono, activa, creado_en, ultimo_numero_cobro)
                SELECT gen_random_uuid(), g.id, 'Principal', g.direccion, g.telefono, true, g.creado_en, g.ultimo_numero_cobro
                FROM posgym.gimnasios g;");

            // 3. Todo lo que era del gimnasio (catálogo, caja, cobros, egresos) pasa a su sucursal Principal.
            foreach (var tabla in new[] { "turnos_caja", "productos", "planes", "egresos_caja", "disciplinas", "cobros" })
            {
                migrationBuilder.AddColumn<Guid>(
                    name: "sucursal_id",
                    schema: "posgym",
                    table: tabla,
                    type: "uuid",
                    nullable: true);

                migrationBuilder.Sql($@"
                    UPDATE posgym.{tabla} t SET sucursal_id = s.id
                    FROM posgym.sucursales s WHERE s.gimnasio_id = t.gimnasio_id;");

                migrationBuilder.AlterColumn<Guid>(
                    name: "sucursal_id",
                    schema: "posgym",
                    table: tabla,
                    type: "uuid",
                    nullable: false,
                    oldClrType: typeof(Guid),
                    oldType: "uuid",
                    oldNullable: true);
            }

            // 4. Qué sucursales usa cada usuario. Administración usa todas (no necesita filas); el resto queda en la Principal.
            migrationBuilder.CreateTable(
                name: "usuarios_sucursales",
                schema: "posgym",
                columns: table => new
                {
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sucursal_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_usuarios_sucursales", x => new { x.usuario_id, x.sucursal_id });
                    table.ForeignKey(
                        name: "fk_usuarios_sucursales_sucursales_sucursal_id",
                        column: x => x.sucursal_id,
                        principalSchema: "posgym",
                        principalTable: "sucursales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_usuarios_sucursales_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "posgym",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_usuarios_sucursales_sucursal_id",
                schema: "posgym",
                table: "usuarios_sucursales",
                column: "sucursal_id");

            migrationBuilder.Sql(@"
                INSERT INTO posgym.usuarios_sucursales (usuario_id, sucursal_id)
                SELECT u.id, s.id
                FROM posgym.usuarios u
                JOIN posgym.roles r ON r.id = u.rol_id AND NOT r.es_sistema
                JOIN posgym.sucursales s ON s.gimnasio_id = u.gimnasio_id;");

            // 5. Los índices pasan de "por gimnasio" a "por sucursal": una caja abierta por sucursal, talonario y nombres por sucursal.
            migrationBuilder.DropIndex(
                name: "ix_turnos_caja_gimnasio_id_abierto_en",
                schema: "posgym",
                table: "turnos_caja");

            migrationBuilder.DropIndex(
                name: "ux_turnos_caja_una_abierta",
                schema: "posgym",
                table: "turnos_caja");

            migrationBuilder.DropIndex(
                name: "ix_disciplinas_gimnasio_id_nombre",
                schema: "posgym",
                table: "disciplinas");

            migrationBuilder.DropIndex(
                name: "ix_cobros_gimnasio_id_numero",
                schema: "posgym",
                table: "cobros");

            migrationBuilder.CreateIndex(
                name: "ix_turnos_caja_gimnasio_id",
                schema: "posgym",
                table: "turnos_caja",
                column: "gimnasio_id");

            migrationBuilder.CreateIndex(
                name: "ix_turnos_caja_sucursal_id_abierto_en",
                schema: "posgym",
                table: "turnos_caja",
                columns: new[] { "sucursal_id", "abierto_en" });

            migrationBuilder.CreateIndex(
                name: "ux_turnos_caja_una_abierta",
                schema: "posgym",
                table: "turnos_caja",
                column: "sucursal_id",
                unique: true,
                filter: "cerrado_en IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_productos_sucursal_id",
                schema: "posgym",
                table: "productos",
                column: "sucursal_id");

            migrationBuilder.CreateIndex(
                name: "ix_planes_sucursal_id",
                schema: "posgym",
                table: "planes",
                column: "sucursal_id");

            migrationBuilder.CreateIndex(
                name: "ix_egresos_caja_sucursal_id",
                schema: "posgym",
                table: "egresos_caja",
                column: "sucursal_id");

            migrationBuilder.CreateIndex(
                name: "ix_disciplinas_gimnasio_id",
                schema: "posgym",
                table: "disciplinas",
                column: "gimnasio_id");

            migrationBuilder.CreateIndex(
                name: "ix_disciplinas_sucursal_id_nombre",
                schema: "posgym",
                table: "disciplinas",
                columns: new[] { "sucursal_id", "nombre" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cobros_sucursal_id_fecha",
                schema: "posgym",
                table: "cobros",
                columns: new[] { "sucursal_id", "fecha" });

            migrationBuilder.CreateIndex(
                name: "ix_cobros_sucursal_id_numero",
                schema: "posgym",
                table: "cobros",
                columns: new[] { "sucursal_id", "numero" },
                unique: true);

            foreach (var tabla in new[] { "cobros", "disciplinas", "egresos_caja", "planes", "productos", "turnos_caja" })
            {
                migrationBuilder.AddForeignKey(
                    name: $"fk_{tabla}_sucursales_sucursal_id",
                    schema: "posgym",
                    table: tabla,
                    column: "sucursal_id",
                    principalSchema: "posgym",
                    principalTable: "sucursales",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            }

            // 6. El correlativo ya se copió a cada sucursal: ahora vive allí.
            migrationBuilder.DropColumn(
                name: "ultimo_numero_cobro",
                schema: "posgym",
                table: "gimnasios");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_cobros_sucursales_sucursal_id",
                schema: "posgym",
                table: "cobros");

            migrationBuilder.DropForeignKey(
                name: "fk_disciplinas_sucursales_sucursal_id",
                schema: "posgym",
                table: "disciplinas");

            migrationBuilder.DropForeignKey(
                name: "fk_egresos_caja_sucursales_sucursal_id",
                schema: "posgym",
                table: "egresos_caja");

            migrationBuilder.DropForeignKey(
                name: "fk_planes_sucursales_sucursal_id",
                schema: "posgym",
                table: "planes");

            migrationBuilder.DropForeignKey(
                name: "fk_productos_sucursales_sucursal_id",
                schema: "posgym",
                table: "productos");

            migrationBuilder.DropForeignKey(
                name: "fk_turnos_caja_sucursales_sucursal_id",
                schema: "posgym",
                table: "turnos_caja");

            migrationBuilder.DropTable(
                name: "usuarios_sucursales",
                schema: "posgym");

            migrationBuilder.DropTable(
                name: "sucursales",
                schema: "posgym");

            migrationBuilder.DropIndex(
                name: "ix_turnos_caja_gimnasio_id",
                schema: "posgym",
                table: "turnos_caja");

            migrationBuilder.DropIndex(
                name: "ix_turnos_caja_sucursal_id_abierto_en",
                schema: "posgym",
                table: "turnos_caja");

            migrationBuilder.DropIndex(
                name: "ux_turnos_caja_una_abierta",
                schema: "posgym",
                table: "turnos_caja");

            migrationBuilder.DropIndex(
                name: "ix_productos_sucursal_id",
                schema: "posgym",
                table: "productos");

            migrationBuilder.DropIndex(
                name: "ix_planes_sucursal_id",
                schema: "posgym",
                table: "planes");

            migrationBuilder.DropIndex(
                name: "ix_egresos_caja_sucursal_id",
                schema: "posgym",
                table: "egresos_caja");

            migrationBuilder.DropIndex(
                name: "ix_disciplinas_gimnasio_id",
                schema: "posgym",
                table: "disciplinas");

            migrationBuilder.DropIndex(
                name: "ix_disciplinas_sucursal_id_nombre",
                schema: "posgym",
                table: "disciplinas");

            migrationBuilder.DropIndex(
                name: "ix_cobros_sucursal_id_fecha",
                schema: "posgym",
                table: "cobros");

            migrationBuilder.DropIndex(
                name: "ix_cobros_sucursal_id_numero",
                schema: "posgym",
                table: "cobros");

            migrationBuilder.DropColumn(
                name: "sucursal_id",
                schema: "posgym",
                table: "turnos_caja");

            migrationBuilder.DropColumn(
                name: "sucursal_id",
                schema: "posgym",
                table: "productos");

            migrationBuilder.DropColumn(
                name: "sucursal_id",
                schema: "posgym",
                table: "planes");

            migrationBuilder.DropColumn(
                name: "sucursal_id",
                schema: "posgym",
                table: "egresos_caja");

            migrationBuilder.DropColumn(
                name: "sucursal_id",
                schema: "posgym",
                table: "disciplinas");

            migrationBuilder.DropColumn(
                name: "sucursal_id",
                schema: "posgym",
                table: "cobros");

            migrationBuilder.AddColumn<int>(
                name: "ultimo_numero_cobro",
                schema: "posgym",
                table: "gimnasios",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "ix_turnos_caja_gimnasio_id_abierto_en",
                schema: "posgym",
                table: "turnos_caja",
                columns: new[] { "gimnasio_id", "abierto_en" });

            migrationBuilder.CreateIndex(
                name: "ux_turnos_caja_una_abierta",
                schema: "posgym",
                table: "turnos_caja",
                column: "gimnasio_id",
                unique: true,
                filter: "cerrado_en IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_disciplinas_gimnasio_id_nombre",
                schema: "posgym",
                table: "disciplinas",
                columns: new[] { "gimnasio_id", "nombre" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cobros_gimnasio_id_numero",
                schema: "posgym",
                table: "cobros",
                columns: new[] { "gimnasio_id", "numero" },
                unique: true);
        }
    }
}
