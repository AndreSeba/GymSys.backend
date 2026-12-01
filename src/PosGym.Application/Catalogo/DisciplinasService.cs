using PosGym.Application.Abstracciones;
using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace PosGym.Application.Catalogo;

public sealed record DisciplinaDto(Guid Id, string Nombre, string? Descripcion, int DuracionClaseMinutos, bool EvitarChoques, bool Activa, int Planes, int AlumnosVigentes, string? Imagen);

public sealed record GuardarDisciplinaDto(string Nombre, string? Descripcion, int DuracionClaseMinutos, bool EvitarChoques);

// Día ISO (lunes = 1 ... domingo = 7) y hora "H:mm".
public sealed record ClaseDto(int Dia, string Hora);

public sealed record HorarioDto(Guid Id, string Texto, IReadOnlyList<ClaseDto> Sesiones);

public sealed record GuardarHorarioDto(Guid? Id, IReadOnlyList<ClaseDto> Sesiones);

public interface IDisciplinasService
{
    Task<IReadOnlyList<DisciplinaDto>> ListarAsync(bool incluirInactivas, CancellationToken ct);
    Task<DisciplinaDto> CrearAsync(GuardarDisciplinaDto dto, CancellationToken ct);
    Task<DisciplinaDto> ActualizarAsync(Guid id, GuardarDisciplinaDto dto, CancellationToken ct);
    Task<DisciplinaDto> CambiarEstadoAsync(Guid id, bool activa, CancellationToken ct);
    Task<DisciplinaDto> CambiarImagenAsync(Guid id, string? dataUrl, CancellationToken ct);
    Task EliminarAsync(Guid id, CancellationToken ct);
}

public sealed class DisciplinasService(IAppDbContext db, IFechaLocal fecha) : IDisciplinasService
{
    public async Task<IReadOnlyList<DisciplinaDto>> ListarAsync(bool incluirInactivas, CancellationToken ct)
    {
        var disciplinas = await db.Disciplinas.AsNoTracking()
            .Where(d => incluirInactivas || d.Activa)
            .OrderByDescending(d => d.Activa).ThenBy(d => d.Nombre)
            .ToListAsync(ct);
        var conteos = await ConteosAsync(ct);
        return disciplinas.Select(d => Mapear(d, conteos)).ToList();
    }

    public async Task<DisciplinaDto> CrearAsync(GuardarDisciplinaDto dto, CancellationToken ct)
    {
        var disciplina = Disciplina.Crear(dto.Nombre, dto.Descripcion, dto.DuracionClaseMinutos, dto.EvitarChoques);
        await ExigirNombreLibreAsync(disciplina.Nombre, null, ct);
        db.Disciplinas.Add(disciplina);
        await db.SaveChangesAsync(ct);
        return Mapear(disciplina, await ConteosAsync(ct));
    }

    // Si se activa "evitar choques" o cambia la duración de la clase, los horarios que ya tiene deben seguir sin cruzarse.
    public async Task<DisciplinaDto> ActualizarAsync(Guid id, GuardarDisciplinaDto dto, CancellationToken ct)
    {
        var disciplina = await BuscarAsync(id, ct);
        disciplina.Actualizar(dto.Nombre, dto.Descripcion, dto.DuracionClaseMinutos, dto.EvitarChoques);
        await ExigirNombreLibreAsync(disciplina.Nombre, id, ct);
        await Horarios.ExigirSinChoquesAsync(db, disciplina, null, ct);
        await db.SaveChangesAsync(ct);
        return Mapear(disciplina, await ConteosAsync(ct));
    }

    public async Task<DisciplinaDto> CambiarEstadoAsync(Guid id, bool activa, CancellationToken ct)
    {
        var disciplina = await BuscarAsync(id, ct);
        disciplina.CambiarEstado(activa);
        await db.SaveChangesAsync(ct);
        return Mapear(disciplina, await ConteosAsync(ct));
    }

    public async Task<DisciplinaDto> CambiarImagenAsync(Guid id, string? dataUrl, CancellationToken ct)
    {
        var disciplina = await BuscarAsync(id, ct);
        disciplina.CambiarImagen(dataUrl);
        await db.SaveChangesAsync(ct);
        return Mapear(disciplina, await ConteosAsync(ct));
    }

    // Con planes o alumnos que la usaron, no se borra: se desactiva.
    public async Task EliminarAsync(Guid id, CancellationToken ct)
    {
        var disciplina = await BuscarAsync(id, ct);
        if (await db.Planes.AnyAsync(p => p.DisciplinaId == id, ct))
            throw ExcepcionDeNegocio.Conflicto($"{disciplina.Nombre} tiene planes. Muévelos a otra disciplina o desactívala.");
        if (await db.Membresias.AnyAsync(m => m.DisciplinaId == id, ct))
            throw ExcepcionDeNegocio.Conflicto($"{disciplina.Nombre} ya tiene alumnos con pagos. Desactívala en vez de eliminarla.");
        db.Disciplinas.Remove(disciplina);
        await db.SaveChangesAsync(ct);
    }

    private async Task<Disciplina> BuscarAsync(Guid id, CancellationToken ct)
        => await db.Disciplinas.FirstOrDefaultAsync(d => d.Id == id, ct) ?? throw ExcepcionDeNegocio.NoEncontrado("la disciplina");

    private async Task ExigirNombreLibreAsync(string nombre, Guid? excepto, CancellationToken ct)
    {
        var minuscula = nombre.ToLower();
        if (await db.Disciplinas.AnyAsync(d => d.Nombre.ToLower() == minuscula && d.Id != excepto, ct))
            throw ExcepcionDeNegocio.Conflicto($"Ya existe una disciplina llamada '{nombre}'.");
    }

    private async Task<(Dictionary<Guid, int> Planes, Dictionary<Guid, int> Alumnos)> ConteosAsync(CancellationToken ct)
    {
        var planes = await db.Planes.Where(p => p.DisciplinaId != null && p.Activo)
            .GroupBy(p => p.DisciplinaId!.Value).Select(g => new { g.Key, Cantidad = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Cantidad, ct);
        var hoy = fecha.Hoy;
        var alumnos = await db.Membresias.Where(m => m.DisciplinaId != null && m.VigenteHasta >= hoy)
            .GroupBy(m => m.DisciplinaId!.Value).Select(g => new { g.Key, Cantidad = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Cantidad, ct);
        return (planes, alumnos);
    }

    private static DisciplinaDto Mapear(Disciplina d, (Dictionary<Guid, int> Planes, Dictionary<Guid, int> Alumnos) conteos)
        => new(d.Id, d.Nombre, d.Descripcion, d.DuracionClaseMinutos, d.EvitarChoques, d.Activa,
            conteos.Planes.GetValueOrDefault(d.Id), conteos.Alumnos.GetValueOrDefault(d.Id), d.Imagen);
}

// Horarios: conversión desde/hacia los DTO y la regla de que no se crucen dentro de la disciplina.
internal static class Horarios
{
    public static IReadOnlyCollection<(Guid? Id, IReadOnlyCollection<Sesion> Sesiones)> Convertir(IReadOnlyList<GuardarHorarioDto>? horarios)
        => (horarios ?? []).Select(h => (h.Id, (IReadOnlyCollection<Sesion>)(h.Sesiones ?? []).Select(Sesion).ToList())).ToList();

    private static Sesion Sesion(ClaseDto s)
    {
        if (s.Dia is < 1 or > 7) throw new ExcepcionDeNegocio("El día debe ser de lunes (1) a domingo (7).");
        if (!TimeOnly.TryParseExact(s.Hora?.Trim(), ["H:mm", "HH:mm"], out var hora))
            throw new ExcepcionDeNegocio($"La hora '{s.Hora}' no es válida. Usa el formato 7:30 o 18:00.");
        return new Sesion((DayOfWeek)(s.Dia % 7), hora);
    }

    public static HorarioDto Mapear(Horario h)
        => new(h.Id, h.Texto, h.Sesiones.Select(s => new ClaseDto(s.Orden, s.Hora.ToString("H:mm"))).ToList());

    // Junta los horarios de todos los planes activos de la disciplina (con el plan en edición tal como quedaría)
    // y rechaza el cambio si dos clases distintas se cruzan.
    public static async Task ExigirSinChoquesAsync(IAppDbContext db, Disciplina disciplina, Plan? enEdicion, CancellationToken ct)
    {
        if (!disciplina.EvitarChoques) return;
        var otros = await db.Planes.Include(p => p.Horarios)
            .Where(p => p.DisciplinaId == disciplina.Id && p.Activo && (enEdicion == null || p.Id != enEdicion.Id))
            .ToListAsync(ct);
        var planes = enEdicion is { Activo: true } ? otros.Append(enEdicion) : otros;
        var choque = disciplina.BuscarChoque(planes.SelectMany(p => p.Horarios.Select(h => (p.Nombre, h))));
        if (choque is not null) throw ExcepcionDeNegocio.Conflicto(choque);
    }
}
