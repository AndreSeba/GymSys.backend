using System.Globalization;
using System.Text;
using PosGym.Application.Abstracciones;
using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace PosGym.Application.Importacion;

// Una hoja leída tal cual (todo como texto). La web elige qué columna es qué.
public sealed record HojaDto(string Nombre, IReadOnlyList<IReadOnlyList<string>> Filas);

public sealed record PlanillaDto(string Archivo, IReadOnlyList<HojaDto> Hojas);

public interface ILectorPlanillas
{
    PlanillaDto Leer(Stream contenido, string nombreArchivo);
}

// Una fila ya ordenada por la web: datos del alumno y, si tiene, su plan, horario y vigencia.
// Hasta = último día de vigencia. Desde vacío = se calcula con la duración del plan.
public sealed record FilaImportarDto(
    int Fila, string? Nombre, string? Ci, string? Telefono, string? Email, string? Notas,
    Guid? PlanId, Guid? HorarioId, DateOnly? Desde, DateOnly? Hasta, string? Error);

public sealed record ImportarAlumnosDto(IReadOnlyList<FilaImportarDto> Filas, bool Confirmar);

public sealed record ResultadoFilaDto(int Fila, string Nombre, string Estado, string Detalle);

public sealed record ResultadoImportacionDto(bool Guardado, int Nuevos, int Existentes, int ConVigencia, int Errores, IReadOnlyList<ResultadoFilaDto> Filas);

public interface IImportacionService
{
    PlanillaDto LeerArchivo(Stream contenido, string nombreArchivo);
    Task<ResultadoImportacionDto> ImportarAlumnosAsync(ImportarAlumnosDto dto, CancellationToken ct);
}

// Importa alumnos (y su vigencia) desde el Excel con el que llevaban las mensualidades.
// Con Confirmar = false solo simula: aplica las mismas reglas y devuelve qué pasaría con cada fila, sin guardar nada.
// Las filas con error no se importan; el resto sí.
public sealed class ImportacionService(IAppDbContext db, ILectorPlanillas lector, IFechaLocal fecha, ISesionActual sesion) : IImportacionService
{
    public const int MaximoFilas = 2000;

    public PlanillaDto LeerArchivo(Stream contenido, string nombreArchivo) => lector.Leer(contenido, nombreArchivo);

    public async Task<ResultadoImportacionDto> ImportarAlumnosAsync(ImportarAlumnosDto dto, CancellationToken ct)
    {
        // Las vigencias se arman con los planes de la sucursal en la que se importa.
        sesion.ExigirSucursal();
        var filas = dto.Filas ?? [];
        if (filas.Count == 0) throw new ExcepcionDeNegocio("No hay filas para importar.");
        if (filas.Count > MaximoFilas) throw new ExcepcionDeNegocio($"Se pueden importar hasta {MaximoFilas} filas por vez.");

        return await db.EnTransaccionAsync(async t =>
        {
            var alumnos = await db.Alumnos.Include(a => a.Membresias).ToListAsync(t);
            var porCi = alumnos.Where(a => a.Ci is not null).GroupBy(a => a.Ci!).ToDictionary(g => g.Key, g => g.First());
            var porNombre = alumnos.GroupBy(a => Clave(a.Nombre)).ToDictionary(g => g.Key, g => g.First());
            var planes = await db.Planes.Include(p => p.Horarios).ToDictionaryAsync(p => p.Id, t);

            var resultado = new List<ResultadoFilaDto>(filas.Count);
            var creadosEnFila = new Dictionary<Alumno, int>();
            int nuevos = 0, existentes = 0, conVigencia = 0, errores = 0;

            foreach (var fila in filas)
            {
                var nombre = NombreProlijo(fila.Nombre);
                try
                {
                    if (!string.IsNullOrWhiteSpace(fila.Error)) throw new ExcepcionDeNegocio(fila.Error);
                    if (nombre.Length == 0) throw new ExcepcionDeNegocio("Falta el nombre.");

                    // La misma persona puede venir en varias filas (una por disciplina): se busca por CI y, si no hay, por nombre.
                    var ci = string.IsNullOrWhiteSpace(fila.Ci) ? null : fila.Ci.Trim();
                    var alumno = (ci is not null ? porCi.GetValueOrDefault(ci) : null) ?? porNombre.GetValueOrDefault(Clave(nombre));
                    var esNuevo = alumno is null;
                    if (alumno is null)
                    {
                        alumno = Alumno.Crear(nombre, ci, Celular(fila.Telefono), fila.Email, null, null, fila.Notas, fecha.Ahora);
                        if (alumno.Ci is not null) porCi[alumno.Ci] = alumno;
                        porNombre[Clave(alumno.Nombre)] = alumno;
                        creadosEnFila[alumno] = fila.Fila;
                        if (dto.Confirmar) db.Alumnos.Add(alumno);
                    }

                    var detalle = esNuevo ? "Alumno nuevo"
                        : creadosEnFila.TryGetValue(alumno, out var filaAnterior) ? $"Misma persona de la fila {filaAnterior}"
                        : "Ya estaba registrado (no se cambian sus datos)";
                    if (fila.PlanId is { } planId)
                    {
                        var plan = planes.GetValueOrDefault(planId) ?? throw ExcepcionDeNegocio.NoEncontrado("el plan");
                        if (!plan.TieneDuracion) throw new ExcepcionDeNegocio($"El plan {plan.Nombre} no tiene duración: no sirve para importar vigencias.");
                        var horario = fila.HorarioId is { } horarioId
                            ? plan.BuscarHorario(horarioId) ?? throw new ExcepcionDeNegocio($"Ese horario no es del plan {plan.Nombre}.")
                            : plan.Horarios.Count == 1 ? plan.Horarios[0] : null;
                        var hasta = fila.Hasta ?? throw new ExcepcionDeNegocio("Tiene plan pero falta la fecha de vencimiento o de próximo pago.");
                        var desde = fila.Desde ?? plan.CalcularInicio(hasta);
                        var periodo = alumno.ImportarMembresia(plan, horario, desde, hasta, fecha.Ahora);
                        if (dto.Confirmar) db.PeriodosImportados.Add(periodo);
                        conVigencia++;
                        detalle += $" · {plan.Nombre}{(horario is null ? "" : $" ({horario.Texto})")} hasta {hasta:dd/MM/yyyy}";
                    }

                    if (esNuevo) nuevos++;
                    else existentes++;
                    resultado.Add(new ResultadoFilaDto(fila.Fila, nombre, esNuevo ? "nuevo" : "existente", detalle));
                }
                catch (ExcepcionDeNegocio e)
                {
                    errores++;
                    resultado.Add(new ResultadoFilaDto(fila.Fila, nombre, "error", e.Message));
                }
            }

            if (dto.Confirmar) await db.SaveChangesAsync(t);
            return new ResultadoImportacionDto(dto.Confirmar, nuevos, existentes, conVigencia, errores, resultado);
        }, ct);
    }

    // "  jimena  soliz " -> "Jimena Soliz". Solo si viene todo en minúsculas o todo en mayúsculas; si no, se respeta.
    private static string NombreProlijo(string? nombre)
    {
        var limpio = string.Join(' ', (nombre ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (limpio != limpio.ToLowerInvariant() && limpio != limpio.ToUpperInvariant()) return limpio;
        return CultureInfo.GetCultureInfo("es-BO").TextInfo.ToTitleCase(limpio.ToLowerInvariant());
    }

    // Para comparar nombres: sin tildes, sin mayúsculas y con un solo espacio entre palabras.
    private static string Clave(string nombre)
    {
        var sinTildes = new string(nombre.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        return string.Join(' ', sinTildes.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    // "591 70012345", "+591-700-12345" -> "70012345" (el formato que usa el resto del sistema para WhatsApp).
    private static string? Celular(string? telefono)
    {
        if (string.IsNullOrWhiteSpace(telefono)) return null;
        var digitos = new string(telefono.Where(char.IsDigit).ToArray());
        if (digitos.Length == 11 && digitos.StartsWith("591")) digitos = digitos[3..];
        return digitos.Length > 0 ? digitos : telefono.Trim();
    }
}
