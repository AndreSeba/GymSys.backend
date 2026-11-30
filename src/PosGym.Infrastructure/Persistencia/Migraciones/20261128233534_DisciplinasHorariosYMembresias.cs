using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosGym.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class DisciplinasHorariosYMembresias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "disciplina_id",
                schema: "posgym",
                table: "planes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "disciplina_id",
                schema: "posgym",
                table: "cobro_lineas",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "horario_id",
                schema: "posgym",
                table: "cobro_lineas",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "horario_texto",
                schema: "posgym",
                table: "cobro_lineas",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "orden",
                schema: "posgym",
                table: "cobro_lineas",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "disciplinas",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    gimnasio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    duracion_clase_minutos = table.Column<int>(type: "integer", nullable: false, defaultValue: 60),
                    evitar_choques = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    activa = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_disciplinas", x => x.id);
                    table.ForeignKey(
                        name: "fk_disciplinas_gimnasios_gimnasio_id",
                        column: x => x.gimnasio_id,
                        principalSchema: "posgym",
                        principalTable: "gimnasios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "horarios",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sesiones = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_horarios", x => x.id);
                    table.ForeignKey(
                        name: "fk_horarios_planes_plan_id",
                        column: x => x.plan_id,
                        principalSchema: "posgym",
                        principalTable: "planes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "membresias",
                schema: "posgym",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    gimnasio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    alumno_id = table.Column<Guid>(type: "uuid", nullable: false),
                    disciplina_id = table.Column<Guid>(type: "uuid", nullable: true),
                    plan_id = table.Column<Guid>(type: "uuid", nullable: true),
                    plan_nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    horario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    horario_texto = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    vigente_desde = table.Column<DateOnly>(type: "date", nullable: false),
                    vigente_hasta = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_membresias", x => x.id);
                    table.ForeignKey(
                        name: "fk_membresias_alumnos_alumno_id",
                        column: x => x.alumno_id,
                        principalSchema: "posgym",
                        principalTable: "alumnos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_membresias_disciplinas_disciplina_id",
                        column: x => x.disciplina_id,
                        principalSchema: "posgym",
                        principalTable: "disciplinas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_membresias_gimnasios_gimnasio_id",
                        column: x => x.gimnasio_id,
                        principalSchema: "posgym",
                        principalTable: "gimnasios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_planes_disciplina_id",
                schema: "posgym",
                table: "planes",
                column: "disciplina_id");

            migrationBuilder.CreateIndex(
                name: "ix_disciplinas_gimnasio_id_nombre",
                schema: "posgym",
                table: "disciplinas",
                columns: new[] { "gimnasio_id", "nombre" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_horarios_plan_id",
                schema: "posgym",
                table: "horarios",
                column: "plan_id");

            migrationBuilder.CreateIndex(
                name: "ix_membresias_alumno_id_disciplina_id",
                schema: "posgym",
                table: "membresias",
                columns: new[] { "alumno_id", "disciplina_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_membresias_disciplina_id",
                schema: "posgym",
                table: "membresias",
                column: "disciplina_id");

            migrationBuilder.CreateIndex(
                name: "ix_membresias_gimnasio_id_vigente_hasta",
                schema: "posgym",
                table: "membresias",
                columns: new[] { "gimnasio_id", "vigente_hasta" });

            migrationBuilder.AddForeignKey(
                name: "fk_planes_disciplinas_disciplina_id",
                schema: "posgym",
                table: "planes",
                column: "disciplina_id",
                principalSchema: "posgym",
                principalTable: "disciplinas",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Datos que ya existían: la vigencia de cada alumno pasa a ser su membresía "general" (sin disciplina).
            migrationBuilder.Sql("""
                INSERT INTO posgym.membresias (id, gimnasio_id, alumno_id, disciplina_id, plan_id, plan_nombre, vigente_desde, vigente_hasta)
                SELECT gen_random_uuid(), gimnasio_id, id, NULL, plan_actual_id, COALESCE(plan_actual_nombre, ''), vigente_desde, vigente_hasta
                FROM posgym.alumnos
                WHERE vigente_desde IS NOT NULL AND vigente_hasta IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_planes_disciplinas_disciplina_id",
                schema: "posgym",
                table: "planes");

            migrationBuilder.DropTable(
                name: "horarios",
                schema: "posgym");

            migrationBuilder.DropTable(
                name: "membresias",
                schema: "posgym");

            migrationBuilder.DropTable(
                name: "disciplinas",
                schema: "posgym");

            migrationBuilder.DropIndex(
                name: "ix_planes_disciplina_id",
                schema: "posgym",
                table: "planes");

            migrationBuilder.DropColumn(
                name: "disciplina_id",
                schema: "posgym",
                table: "planes");

            migrationBuilder.DropColumn(
                name: "disciplina_id",
                schema: "posgym",
                table: "cobro_lineas");

            migrationBuilder.DropColumn(
                name: "horario_id",
                schema: "posgym",
                table: "cobro_lineas");

            migrationBuilder.DropColumn(
                name: "horario_texto",
                schema: "posgym",
                table: "cobro_lineas");

            migrationBuilder.DropColumn(
                name: "orden",
                schema: "posgym",
                table: "cobro_lineas");
        }
    }
}
