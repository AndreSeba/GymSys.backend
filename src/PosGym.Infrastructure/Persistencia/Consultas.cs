using PosGym.Application.Abstracciones;
using PosGym.Application.Gimnasios;
using Microsoft.EntityFrameworkCore;

namespace PosGym.Infrastructure.Persistencia;

// UPDATE ... RETURNING: la base incrementa y devuelve el número en un solo paso, así dos cobros
// simultáneos nunca reciben el mismo. Corre dentro de la transacción del cobro: si el cobro falla, el número no se gasta.
internal sealed class NumeradorCobros(AppDbContext db) : INumeradorCobros
{
    // ToListAsync y no SingleAsync: un UPDATE no se puede envolver en otra consulta (EF intentaría componer sobre él).
    public async Task<int> SiguienteAsync(Guid sucursalId, CancellationToken ct)
        => (await db.Database
            .SqlQuery<int>($"UPDATE posgym.sucursales SET ultimo_numero_cobro = ultimo_numero_cobro + 1 WHERE id = {sucursalId} RETURNING ultimo_numero_cobro AS \"Value\"")
            .ToListAsync(ct)).Single();
}

// Lo único que cruza gimnasios a propósito (panel del superadministrador): salta el filtro de forma explícita.
internal sealed class ConsultasPlataforma(AppDbContext db) : IConsultasPlataforma
{
    public async Task<IReadOnlyList<GimnasioResumenDto>> ResumenGimnasiosAsync(CancellationToken ct)
        => await db.Gimnasios.AsNoTracking()
            .OrderBy(g => g.Nombre)
            .Select(g => new GimnasioResumenDto(
                g.Id,
                g.Nombre,
                g.Activo,
                g.CreadoEn,
                db.Alumnos.IgnoreQueryFilters().Count(a => a.GimnasioId == g.Id && a.Activo),
                db.Usuarios.Count(u => u.GimnasioId == g.Id && u.Activo),
                db.Cobros.IgnoreQueryFilters().Where(c => c.GimnasioId == g.Id).Max(c => (DateTimeOffset?)c.Fecha)))
            .ToListAsync(ct);
}
