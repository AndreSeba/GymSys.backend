using PosGym.Application.Abstracciones;
using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace PosGym.Application.Reportes;

// Un aviso de la campanita. Id estable: el navegador recuerda cuáles ya se vieron.
// Tipo "vencio": se le acabó el plan hace poco y no renovó ni dejó deuda. Tipo "cobrar": hoy (o antes) dijo que pagaba su deuda.
public sealed record NotificacionDto(string Id, string Tipo, string Titulo, string Detalle, DateOnly Fecha, Guid AlumnoId, string Alumno, string? Telefono, decimal? Monto = null, Guid? CobroId = null);

public interface INotificacionesService
{
    Task<IReadOnlyList<NotificacionDto>> ObtenerAsync(CancellationToken ct);
}

public sealed class NotificacionesService(IAppDbContext db, IFechaLocal fecha) : INotificacionesService
{
    // Vencidos de los últimos días: es cuando conviene preguntar si sigue viniendo y dejar la deuda.
    public const int DiasVencidoReciente = 7;

    public async Task<IReadOnlyList<NotificacionDto>> ObtenerAsync(CancellationToken ct)
    {
        var hoy = fecha.Hoy;

        // Deudas a cobrar hoy o atrasadas (de todo el gimnasio: puede pagar en cualquier sucursal).
        var deudas = await db.Cobros.IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales).AsNoTracking().Include(c => c.Lineas)
            .Where(c => c.EsDeuda && !c.Anulado && c.Saldo > 0 && c.PagaraEl != null && c.PagaraEl <= hoy)
            .OrderBy(c => c.PagaraEl).Take(200).ToListAsync(ct);
        var conDeuda = await db.Cobros.IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales).AsNoTracking()
            .Where(c => c.EsDeuda && !c.Anulado && c.Saldo > 0).Select(c => c.AlumnoId!.Value).Distinct().ToListAsync(ct);

        // Membresías que terminaron en los últimos días, de alumnos activos sin otra vigencia en esa disciplina.
        var desde = hoy.AddDays(-DiasVencidoReciente);
        var vencidas = await db.Membresias.AsNoTracking()
            .Where(m => m.DejadaEl == null && m.VigenteHasta < hoy && m.VigenteHasta >= desde)
            .Join(db.Alumnos.AsNoTracking().Where(a => a.Activo), m => m.AlumnoId, a => a.Id,
                (m, a) => new { m.Id, m.PlanNombre, m.VigenteHasta, AlumnoId = a.Id, a.Nombre, a.Telefono })
            .OrderByDescending(x => x.VigenteHasta).Take(200).ToListAsync(ct);

        var ids = deudas.Select(d => d.AlumnoId!.Value).Distinct().ToList();
        var telefonos = await db.Alumnos.AsNoTracking().Where(a => ids.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Telefono, ct);

        var avisos = new List<NotificacionDto>();
        foreach (var d in deudas)
        {
            var dia = d.PagaraEl!.Value;
            var atraso = hoy.DayNumber - dia.DayNumber;
            avisos.Add(new NotificacionDto(
                $"d:{d.Id}:{dia:yyyyMMdd}", "cobrar",
                atraso == 0 ? $"Hoy paga {d.AlumnoNombre}" : $"{d.AlumnoNombre} debía pagar hace {atraso} {(atraso == 1 ? "día" : "días")}",
                $"Deuda N° {d.Numero} · {string.Join(", ", d.Lineas.Select(l => l.Descripcion))}",
                dia, d.AlumnoId!.Value, d.AlumnoNombre ?? "", telefonos.GetValueOrDefault(d.AlumnoId!.Value), d.Saldo, d.Id));
        }
        foreach (var v in vencidas.Where(v => !conDeuda.Contains(v.AlumnoId)))
        {
            avisos.Add(new NotificacionDto(
                $"v:{v.Id}:{v.VigenteHasta:yyyyMMdd}", "vencio",
                $"A {v.Nombre} se le acabó el plan",
                $"{v.PlanNombre} · venció el {v.VigenteHasta:dd/MM/yyyy}. Si sigue viniendo, renueva o deja la deuda.",
                v.VigenteHasta.AddDays(1), v.AlumnoId, v.Nombre, v.Telefono));
        }
        return avisos;
    }
}
