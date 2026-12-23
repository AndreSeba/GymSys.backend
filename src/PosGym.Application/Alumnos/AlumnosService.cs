using PosGym.Application.Abstracciones;
using PosGym.Application.Cobros;
using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace PosGym.Application.Alumnos;

public sealed record AlumnoDto(
    Guid Id,
    string Nombre,
    string? Ci,
    string? Telefono,
    string? Email,
    string? RazonSocial,
    string? Nit,
    string? Notas,
    bool Activo,
    string? PlanActualNombre,
    DateOnly? VigenteDesde,
    DateOnly? VigenteHasta,
    EstadoMembresia Estado,
    int? DiasRestantes,
    bool EsNuevo,
    IReadOnlyList<MembresiaDto> Membresias);

// La vigencia del alumno en una disciplina. Disciplina "General" = planes sin disciplina.
public sealed record MembresiaDto(
    Guid? DisciplinaId, string Disciplina, Guid? PlanId, string Plan, Guid? HorarioId, string? Horario,
    DateOnly VigenteDesde, DateOnly VigenteHasta, EstadoMembresia Estado, int DiasRestantes);

public sealed record DejarDisciplinaDto(Guid? DisciplinaId);
public sealed record GuardarAlumnoDto(string Nombre, string? Ci, string? Telefono, string? Email, string? RazonSocial, string? Nit, string? Notas);

public sealed record ResumenAlumnoDto(decimal TotalPagado, decimal TotalMembresias, decimal TotalProductos, int Pagos, DateTimeOffset AlumnoDesde, DateTimeOffset? UltimoPago, decimal Debe = 0);

// Ficha completa del alumno: sus datos, un resumen y todos sus cobros (incluidos los anulados, marcados).
public sealed record AlumnoFichaDto(AlumnoDto Alumno, ResumenAlumnoDto Resumen, IReadOnlyList<CobroDetalleDto> Cobros);

public interface IAlumnosService
{
    Task<IReadOnlyList<AlumnoDto>> BuscarAsync(string? texto, EstadoMembresia? estado, bool incluirInactivos, CancellationToken ct);
    Task<AlumnoFichaDto> ObtenerAsync(Guid id, CancellationToken ct);
    Task EliminarAsync(Guid id, CancellationToken ct);
    Task<AlumnoDto> CrearAsync(GuardarAlumnoDto dto, CancellationToken ct);
    Task<AlumnoDto> ActualizarAsync(Guid id, GuardarAlumnoDto dto, CancellationToken ct);
    Task<AlumnoDto> CambiarEstadoAsync(Guid id, bool activo, CancellationToken ct);
    Task<AlumnoDto> DejarDisciplinaAsync(Guid id, Guid? disciplinaId, CancellationToken ct);
}

public sealed class AlumnosService(IAppDbContext db, IFechaLocal fecha, ISesionActual sesion) : IAlumnosService
{
    private const int MaximoResultados = 300;

    public async Task<IReadOnlyList<AlumnoDto>> BuscarAsync(string? texto, EstadoMembresia? estado, bool incluirInactivos, CancellationToken ct)
    {
        var hoy = fecha.Hoy;
        var consulta = db.Alumnos.AsNoTracking().Include(a => a.Membresias).Where(a => incluirInactivos || a.Activo);

        if (!string.IsNullOrWhiteSpace(texto))
        {
            var buscado = texto.Trim().ToLower();
            consulta = consulta.Where(a => a.Nombre.ToLower().Contains(buscado)
                                           || (a.Ci != null && a.Ci.ToLower().Contains(buscado))
                                           || (a.Telefono != null && a.Telefono.Contains(buscado)));
        }

        var limiteAviso = hoy.AddDays(Alumno.DiasAvisoVencimiento);
        consulta = estado switch
        {
            EstadoMembresia.SinPlan => consulta.Where(a => a.VigenteHasta == null),
            EstadoMembresia.Vencido => consulta.Where(a => a.VigenteHasta < hoy),
            // Por vencer: alguna de sus disciplinas vence en los próximos días.
            EstadoMembresia.PorVencer => consulta.Where(a => a.VigenteHasta >= hoy && a.Membresias.Any(m => m.VigenteHasta >= hoy && m.VigenteHasta <= limiteAviso)),
            EstadoMembresia.AlDia => consulta.Where(a => a.VigenteHasta >= hoy && !a.Membresias.Any(m => m.VigenteHasta >= hoy && m.VigenteHasta <= limiteAviso)),
            _ => consulta,
        };

        var alumnos = await consulta.OrderBy(a => a.Nombre).Take(MaximoResultados).ToListAsync(ct);
        var disciplinas = await Catalogo.PlanesService.NombresDisciplinasAsync(db, ct);
        return alumnos.Select(a => Mapear(a, hoy, disciplinas)).ToList();
    }

    public async Task<AlumnoFichaDto> ObtenerAsync(Guid id, CancellationToken ct)
    {
        var alumno = await db.Alumnos.AsNoTracking().Include(a => a.Membresias).FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw ExcepcionDeNegocio.NoEncontrado("el alumno");

        // La alumna es de todo el gimnasio: su historial junta los cobros de todas las sucursales.
        var cobros = await db.Cobros.IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales).AsNoTracking().Include(c => c.Lineas).Include(c => c.Pagos)
            .Where(c => c.AlumnoId == id)
            .OrderByDescending(c => c.Fecha)
            .Take(200)
            .ToListAsync(ct);
        var turnoAbierto = sesion.SucursalId is null ? null : await db.TurnosCaja.AsNoTracking().FirstOrDefaultAsync(t => t.CerradoEn == null, ct);
        var sucursales = await db.Sucursales.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Nombre, ct);

        var validos = cobros.Where(c => !c.Anulado).ToList();
        var lineas = validos.SelectMany(c => c.Lineas).ToList();
        var resumen = new ResumenAlumnoDto(
            // Pagado: lo que realmente entró (una deuda cuenta cuando se paga, en el cobro que la paga).
            validos.SelectMany(c => c.Pagos).Sum(p => p.Monto),
            lineas.Where(l => l.Tipo == TipoLinea.Plan).Sum(l => l.Subtotal),
            lineas.Where(l => l.Tipo == TipoLinea.Producto).Sum(l => l.Subtotal),
            validos.Count(c => !c.EsDeuda),
            alumno.CreadoEn,
            validos.Count > 0 ? validos.Max(c => c.Fecha) : null,
            validos.Where(c => c.DeudaPendiente).Sum(c => c.Saldo));

        return new AlumnoFichaDto(Mapear(alumno, fecha.Hoy, await Catalogo.PlanesService.NombresDisciplinasAsync(db, ct)), resumen, cobros.Select(c => CobrosService.MapearDetalle(c, turnoAbierto, sucursales.GetValueOrDefault(c.SucursalId))).ToList());
    }

    // Solo se borra a quien nunca pagó (por ejemplo, un registro por error). Con pagos, se da de baja.
    public async Task EliminarAsync(Guid id, CancellationToken ct)
    {
        var alumno = await BuscarAsync(id, ct);
        if (await db.Cobros.IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales).AnyAsync(c => c.AlumnoId == id, ct))
            throw ExcepcionDeNegocio.Conflicto($"{alumno.Nombre} tiene pagos registrados. Dalo de baja en vez de eliminarlo.");
        db.Alumnos.Remove(alumno);
        await db.SaveChangesAsync(ct);
    }

    public async Task<AlumnoDto> CrearAsync(GuardarAlumnoDto dto, CancellationToken ct)
    {
        var alumno = Alumno.Crear(dto.Nombre, dto.Ci, dto.Telefono, dto.Email, dto.RazonSocial, dto.Nit, dto.Notas, fecha.Ahora);
        await ExigirCiLibreAsync(alumno.Ci, null, ct);
        db.Alumnos.Add(alumno);
        await db.SaveChangesAsync(ct);
        return Mapear(alumno, fecha.Hoy, await Catalogo.PlanesService.NombresDisciplinasAsync(db, ct));
    }

    public async Task<AlumnoDto> ActualizarAsync(Guid id, GuardarAlumnoDto dto, CancellationToken ct)
    {
        var alumno = await BuscarAsync(id, ct);
        alumno.Actualizar(dto.Nombre, dto.Ci, dto.Telefono, dto.Email, dto.RazonSocial, dto.Nit, dto.Notas);
        await ExigirCiLibreAsync(alumno.Ci, id, ct);
        await db.SaveChangesAsync(ct);
        return Mapear(alumno, fecha.Hoy, await Catalogo.PlanesService.NombresDisciplinasAsync(db, ct));
    }

    public async Task<AlumnoDto> CambiarEstadoAsync(Guid id, bool activo, CancellationToken ct)
    {
        var alumno = await BuscarAsync(id, ct);
        alumno.CambiarEstado(activo);
        await db.SaveChangesAsync(ct);
        return Mapear(alumno, fecha.Hoy, await Catalogo.PlanesService.NombresDisciplinasAsync(db, ct));
    }

    public async Task<AlumnoDto> DejarDisciplinaAsync(Guid id, Guid? disciplinaId, CancellationToken ct)
    {
        var alumno = await BuscarAsync(id, ct);
        alumno.DejarDisciplina(disciplinaId, fecha.Hoy);
        await db.SaveChangesAsync(ct);
        return Mapear(alumno, fecha.Hoy, await Catalogo.PlanesService.NombresDisciplinasAsync(db, ct));
    }

    private async Task<Alumno> BuscarAsync(Guid id, CancellationToken ct)
        => await db.Alumnos.Include(a => a.Membresias).FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw ExcepcionDeNegocio.NoEncontrado("el alumno");

    private async Task ExigirCiLibreAsync(string? ci, Guid? excepto, CancellationToken ct)
    {
        if (ci is null) return;
        var otro = await db.Alumnos.AsNoTracking().Where(a => a.Ci == ci && a.Id != excepto).Select(a => a.Nombre).FirstOrDefaultAsync(ct);
        if (otro is not null) throw ExcepcionDeNegocio.Conflicto($"El CI {ci} ya está registrado a nombre de {otro}.");
    }

    public const string SinDisciplina = "General";

    // Lo que se muestra en tablas y avisos es la membresía principal: la próxima en vencer (o la última, si todas vencieron).
    // Hay que cargar el alumno con sus membresías.
    internal static AlumnoDto Mapear(Alumno a, DateOnly hoy, IReadOnlyDictionary<Guid, string> disciplinas)
    {
        var principal = a.MembresiaPrincipal(hoy);
        var hasta = principal?.VigenteHasta ?? a.VigenteHasta;
        return new(a.Id, a.Nombre, a.Ci, a.Telefono, a.Email, a.RazonSocial, a.Nit, a.Notas, a.Activo,
            principal?.PlanNombre ?? a.PlanActualNombre, principal?.VigenteDesde ?? a.VigenteDesde, hasta, a.EstadoAl(hoy),
            hasta is { } h ? h.DayNumber - hoy.DayNumber : null,
            a.EsNuevo,
            a.MembresiasActivas().OrderBy(m => m.VigenteHasta < hoy).ThenBy(m => m.VigenteHasta)
                .Select(m => new MembresiaDto(
                    m.DisciplinaId, m.DisciplinaId is { } d ? disciplinas.GetValueOrDefault(d, "Disciplina") : SinDisciplina,
                    m.PlanId, m.PlanNombre, m.HorarioId, m.HorarioTexto, m.VigenteDesde, m.VigenteHasta, m.EstadoAl(hoy),
                    m.VigenteHasta.DayNumber - hoy.DayNumber))
                .ToList());
    }
}
