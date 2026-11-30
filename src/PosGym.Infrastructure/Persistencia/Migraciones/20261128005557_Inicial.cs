using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosGym.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "posgym");

            migrationBuilder.CreateTable(
                name: "gimnasios",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    nit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    direccion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    telefono = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    pie_ticket = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ultimo_numero_cobro = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_gimnasios", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "alumnos",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    gimnasio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ci = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    telefono = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    email = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    notas = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    razon_social = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    nit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    plan_actual_id = table.Column<Guid>(type: "uuid", nullable: true),
                    plan_actual_nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    vigente_desde = table.Column<DateOnly>(type: "date", nullable: true),
                    vigente_hasta = table.Column<DateOnly>(type: "date", nullable: true),
                    membresias_pagadas = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alumnos", x => x.id);
                    table.ForeignKey(
                        name: "fk_alumnos_gimnasios_gimnasio_id",
                        column: x => x.gimnasio_id,
                        principalSchema: "posgym",
                        principalTable: "gimnasios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "planes",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    gimnasio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    precio = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    duracion_cantidad = table.Column<int>(type: "integer", nullable: false),
                    duracion_unidad = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    codigo_producto_sin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_planes", x => x.id);
                    table.ForeignKey(
                        name: "fk_planes_gimnasios_gimnasio_id",
                        column: x => x.gimnasio_id,
                        principalSchema: "posgym",
                        principalTable: "gimnasios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "productos",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    gimnasio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    precio = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    codigo_producto_sin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_productos", x => x.id);
                    table.ForeignKey(
                        name: "fk_productos_gimnasios_gimnasio_id",
                        column: x => x.gimnasio_id,
                        principalSchema: "posgym",
                        principalTable: "gimnasios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "turnos_caja",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    gimnasio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    abierto_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    abierto_por_id = table.Column<Guid>(type: "uuid", nullable: false),
                    abierto_por_nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    monto_inicial = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    cerrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cerrado_por_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cerrado_por_nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    observacion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    total_efectivo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    total_qr = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    total_tarjeta = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    cantidad_cobros = table.Column<int>(type: "integer", nullable: false),
                    efectivo_contado = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_turnos_caja", x => x.id);
                    table.ForeignKey(
                        name: "fk_turnos_caja_gimnasios_gimnasio_id",
                        column: x => x.gimnasio_id,
                        principalSchema: "posgym",
                        principalTable: "gimnasios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "usuarios",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    gimnasio_id = table.Column<Guid>(type: "uuid", nullable: true),
                    nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    email = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    hash_contrasena = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    rol = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_usuarios", x => x.id);
                    table.ForeignKey(
                        name: "fk_usuarios_gimnasios_gimnasio_id",
                        column: x => x.gimnasio_id,
                        principalSchema: "posgym",
                        principalTable: "gimnasios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cobros",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    gimnasio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero = table.Column<int>(type: "integer", nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    turno_caja_id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    alumno_id = table.Column<Guid>(type: "uuid", nullable: true),
                    alumno_nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    subtotal = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    descuento_tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    descuento_valor = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    descuento_monto = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    descuento_motivo = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    total = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    requiere_factura = table.Column<bool>(type: "boolean", nullable: false),
                    factura_razon_social = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    factura_nit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    numero_factura = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    facturado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    anulado = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cobros", x => x.id);
                    table.ForeignKey(
                        name: "fk_cobros_alumnos_alumno_id",
                        column: x => x.alumno_id,
                        principalSchema: "posgym",
                        principalTable: "alumnos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cobros_gimnasios_gimnasio_id",
                        column: x => x.gimnasio_id,
                        principalSchema: "posgym",
                        principalTable: "gimnasios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cobros_turnos_caja_turno_caja_id",
                        column: x => x.turno_caja_id,
                        principalSchema: "posgym",
                        principalTable: "turnos_caja",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cobros_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "posgym",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cobro_lineas",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cobro_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    plan_id = table.Column<Guid>(type: "uuid", nullable: true),
                    producto_id = table.Column<Guid>(type: "uuid", nullable: true),
                    descripcion = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    cantidad = table.Column<int>(type: "integer", nullable: false),
                    precio_unitario = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    subtotal = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    vigencia_desde = table.Column<DateOnly>(type: "date", nullable: true),
                    vigencia_hasta = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cobro_lineas", x => x.id);
                    table.CheckConstraint("ck_cobro_lineas_plan_o_producto", "(plan_id IS NULL) <> (producto_id IS NULL)");
                    table.ForeignKey(
                        name: "fk_cobro_lineas_cobros_cobro_id",
                        column: x => x.cobro_id,
                        principalSchema: "posgym",
                        principalTable: "cobros",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_cobro_lineas_planes_plan_id",
                        column: x => x.plan_id,
                        principalSchema: "posgym",
                        principalTable: "planes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cobro_lineas_productos_producto_id",
                        column: x => x.producto_id,
                        principalSchema: "posgym",
                        principalTable: "productos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cobro_pagos",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cobro_id = table.Column<Guid>(type: "uuid", nullable: false),
                    medio = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    monto = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cobro_pagos", x => x.id);
                    table.CheckConstraint("ck_cobro_pagos_monto_positivo", "monto > 0");
                    table.ForeignKey(
                        name: "fk_cobro_pagos_cobros_cobro_id",
                        column: x => x.cobro_id,
                        principalSchema: "posgym",
                        principalTable: "cobros",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_alumnos_gimnasio_id_ci",
                schema: "posgym",
                table: "alumnos",
                columns: new[] { "gimnasio_id", "ci" },
                unique: true,
                filter: "ci IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_alumnos_gimnasio_id_nombre",
                schema: "posgym",
                table: "alumnos",
                columns: new[] { "gimnasio_id", "nombre" });

            migrationBuilder.CreateIndex(
                name: "ix_alumnos_gimnasio_id_vigente_hasta",
                schema: "posgym",
                table: "alumnos",
                columns: new[] { "gimnasio_id", "vigente_hasta" });

            migrationBuilder.CreateIndex(
                name: "ix_cobro_lineas_cobro_id",
                schema: "posgym",
                table: "cobro_lineas",
                column: "cobro_id");

            migrationBuilder.CreateIndex(
                name: "ix_cobro_lineas_plan_id",
                schema: "posgym",
                table: "cobro_lineas",
                column: "plan_id");

            migrationBuilder.CreateIndex(
                name: "ix_cobro_lineas_producto_id",
                schema: "posgym",
                table: "cobro_lineas",
                column: "producto_id");

            migrationBuilder.CreateIndex(
                name: "ix_cobro_pagos_cobro_id",
                schema: "posgym",
                table: "cobro_pagos",
                column: "cobro_id");

            migrationBuilder.CreateIndex(
                name: "ix_cobros_alumno_id",
                schema: "posgym",
                table: "cobros",
                column: "alumno_id");

            migrationBuilder.CreateIndex(
                name: "ix_cobros_gimnasio_id_fecha",
                schema: "posgym",
                table: "cobros",
                columns: new[] { "gimnasio_id", "fecha" });

            migrationBuilder.CreateIndex(
                name: "ix_cobros_gimnasio_id_numero",
                schema: "posgym",
                table: "cobros",
                columns: new[] { "gimnasio_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cobros_turno_caja_id",
                schema: "posgym",
                table: "cobros",
                column: "turno_caja_id");

            migrationBuilder.CreateIndex(
                name: "ix_cobros_usuario_id",
                schema: "posgym",
                table: "cobros",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_planes_gimnasio_id",
                schema: "posgym",
                table: "planes",
                column: "gimnasio_id");

            migrationBuilder.CreateIndex(
                name: "ix_productos_gimnasio_id",
                schema: "posgym",
                table: "productos",
                column: "gimnasio_id");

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
                name: "ix_usuarios_email",
                schema: "posgym",
                table: "usuarios",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_usuarios_gimnasio_id",
                schema: "posgym",
                table: "usuarios",
                column: "gimnasio_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cobro_lineas",
                schema: "posgym");

            migrationBuilder.DropTable(
                name: "cobro_pagos",
                schema: "posgym");

            migrationBuilder.DropTable(
                name: "planes",
                schema: "posgym");

            migrationBuilder.DropTable(
                name: "productos",
                schema: "posgym");

            migrationBuilder.DropTable(
                name: "cobros",
                schema: "posgym");

            migrationBuilder.DropTable(
                name: "alumnos",
                schema: "posgym");

            migrationBuilder.DropTable(
                name: "turnos_caja",
                schema: "posgym");

            migrationBuilder.DropTable(
                name: "usuarios",
                schema: "posgym");

            migrationBuilder.DropTable(
                name: "gimnasios",
                schema: "posgym");
        }
    }
}
