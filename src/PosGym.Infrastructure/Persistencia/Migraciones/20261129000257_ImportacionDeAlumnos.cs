using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosGym.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class ImportacionDeAlumnos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "periodos_importados",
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
                    desde = table.Column<DateOnly>(type: "date", nullable: false),
                    hasta = table.Column<DateOnly>(type: "date", nullable: false),
                    importado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_periodos_importados", x => x.id);
                    table.ForeignKey(
                        name: "fk_periodos_importados_alumnos_alumno_id",
                        column: x => x.alumno_id,
                        principalSchema: "posgym",
                        principalTable: "alumnos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_periodos_importados_gimnasios_gimnasio_id",
                        column: x => x.gimnasio_id,
                        principalSchema: "posgym",
                        principalTable: "gimnasios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_periodos_importados_alumno_id",
                schema: "posgym",
                table: "periodos_importados",
                column: "alumno_id");

            migrationBuilder.CreateIndex(
                name: "ix_periodos_importados_gimnasio_id",
                schema: "posgym",
                table: "periodos_importados",
                column: "gimnasio_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "periodos_importados",
                schema: "posgym");
        }
    }
}
