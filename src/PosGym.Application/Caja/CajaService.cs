using PosGym.Application.Abstracciones;
using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace PosGym.Application.Caja;

public sealed record AbrirCajaDto(decimal MontoInicial);

public sealed record CerrarCajaDto(decimal EfectivoContado, string? Observacion);

public sealed record TurnoCajaDto(
    Guid Id,
    bool Abierto,
    DateTimeOffset AbiertoEn,
    string AbiertoPor,
    decimal MontoInicial,
    DateTimeOffset? CerradoEn,
    string? CerradoPor,
    decimal TotalEfectivo,
    decimal TotalQr,
    decimal TotalTarjeta,
    decimal Total,
    int CantidadCobros,
    decimal TotalGastos,
    decimal TotalRetiros,
    decimal EfectivoEsperado,
    decimal? EfectivoContado,
    decimal? Diferencia,
    string? Observacion,
    string? Sucursal = null);

// Lo que se imprime al cerrar el turno (con el detalle de los egresos).
public sealed record ReporteTurnoDto(string Gimnasio, TurnoCajaDto Turno, IReadOnlyList<EgresoDto> Egresos);

public sealed record EgresoDto(
    Guid Id, DateTimeOffset Fecha, TipoEgreso Tipo, string Concepto, decimal Monto, string Usuario, bool Anulado, string? AnuladoPor, bool SePuedeAnular);

public sealed record RegistrarEgresoDto(TipoEgreso Tipo, string Concepto, decimal Monto);

public interface ICajaService
{
    Task<TurnoCajaDto?> TurnoAbiertoAsync(CancellationToken ct);
    Task<TurnoCajaDto> AbrirAsync(AbrirCajaDto dto, CancellationToken ct);
    Task<TurnoCajaDto> CerrarAsync(CerrarCajaDto dto, CancellationToken ct);
    Task<IReadOnlyList<TurnoCajaDto>> HistorialAsync(int cantidad, CancellationToken ct);
    Task<ReporteTurnoDto> ReporteAsync(Guid turnoId, CancellationToken ct);
    // Los egresos de un turno (sin turno: los del turno abierto, o ninguno si la caja está cerrada).
    Task<IReadOnlyList<EgresoDto>> EgresosAsync(Guid? turnoId, CancellationToken ct);
    Task<EgresoDto> RegistrarEgresoAsync(RegistrarEgresoDto dto, CancellationToken ct);
    Task<EgresoDto> AnularEgresoAsync(Guid id, CancellationToken ct);
}

public sealed class CajaService(IAppDbContext db, ISesionActual sesion, IFechaLocal fecha) : ICajaService
{
    public async Task<TurnoCajaDto?> TurnoAbiertoAsync(CancellationToken ct)
    {
        // En el modo "todas" no hay una caja propia.
        if (sesion.SucursalId is null) return null;
        var turno = await db.TurnosCaja.AsNoTracking().FirstOrDefaultAsync(t => t.CerradoEn == null, ct);
        return turno is null ? null : await MapearAsync(turno, ct);
    }

    public async Task<TurnoCajaDto> AbrirAsync(AbrirCajaDto dto, CancellationToken ct)
    {
        sesion.ExigirSucursal();
        if (await db.TurnosCaja.AnyAsync(t => t.CerradoEn == null, ct))
            throw ExcepcionDeNegocio.Conflicto("Ya hay una caja abierta. Ciérrala antes de abrir otra.");

        var turno = TurnoCaja.Abrir(sesion.ExigirUsuario(), sesion.Nombre, dto.MontoInicial, fecha.Ahora);
        db.TurnosCaja.Add(turno);
        // Si dos personas abren a la vez, el índice único parcial de la base deja pasar solo una (la otra recibe 409).
        await db.SaveChangesAsync(ct);
        return await MapearAsync(turno, ct);
    }

    public async Task<TurnoCajaDto> CerrarAsync(CerrarCajaDto dto, CancellationToken ct)
    {
        sesion.ExigirSucursal();
        var turno = await db.EnTransaccionAsync(async t =>
        {
            var turnoId = await db.TurnosCaja.Where(x => x.CerradoEn == null).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(t)
                ?? throw ExcepcionDeNegocio.Conflicto("No hay ninguna caja abierta.");
            // Mientras se cierra, ningún cobro puede entrar a este turno. Se lee después de bloquear:
            // si otra persona lo cerró justo antes, el dominio lo rechaza ("ya está cerrado").
            await db.BloquearTurnoAsync(turnoId, t);
            var abierto = await db.TurnosCaja.FirstAsync(x => x.Id == turnoId, t);

            var resumen = await ResumenAsync(abierto.Id, t);
            var egresos = await ResumenEgresosAsync(abierto.Id, t);
            abierto.Cerrar(resumen, egresos, dto.EfectivoContado, dto.Observacion, sesion.ExigirUsuario(), sesion.Nombre, fecha.Ahora);
            await db.SaveChangesAsync(t);
            return abierto;
        }, ct);
        return await MapearAsync(turno, ct);
    }

    public async Task<IReadOnlyList<TurnoCajaDto>> HistorialAsync(int cantidad, CancellationToken ct)
    {
        var turnos = await db.TurnosCaja.AsNoTracking()
            .OrderByDescending(t => t.AbiertoEn)
            .Take(Math.Clamp(cantidad, 1, 100))
            .ToListAsync(ct);
        var resultado = new List<TurnoCajaDto>(turnos.Count);
        var sucursales = await NombresSucursalesAsync(ct);
        foreach (var turno in turnos) resultado.Add(await MapearAsync(turno, ct, sucursales));
        return resultado;
    }

    public async Task<ReporteTurnoDto> ReporteAsync(Guid turnoId, CancellationToken ct)
    {
        var turno = await db.TurnosCaja.AsNoTracking().FirstOrDefaultAsync(t => t.Id == turnoId, ct)
            ?? throw ExcepcionDeNegocio.NoEncontrado("el turno de caja");
        var gimnasioId = sesion.ExigirGimnasio();
        var gimnasio = await db.Gimnasios.AsNoTracking().Where(g => g.Id == gimnasioId).Select(g => g.Nombre).FirstAsync(ct);
        return new ReporteTurnoDto(gimnasio, await MapearAsync(turno, ct), await EgresosAsync(turno.Id, ct));
    }

    public async Task<IReadOnlyList<EgresoDto>> EgresosAsync(Guid? turnoId, CancellationToken ct)
    {
        var abierto = sesion.SucursalId is null ? null : await db.TurnosCaja.AsNoTracking().FirstOrDefaultAsync(t => t.CerradoEn == null, ct);
        var id = turnoId ?? abierto?.Id;
        if (id is null) return [];
        var egresos = await db.EgresosCaja.AsNoTracking().Where(e => e.TurnoCajaId == id).OrderBy(e => e.Fecha).ToListAsync(ct);
        return egresos.Select(e => Mapear(e, abierto)).ToList();
    }

    // Mismo candado que cobrar y cerrar: el efectivo disponible no cambia mientras se registra el egreso,
    // y dos egresos a la vez no pueden sacar más de lo que hay.
    public async Task<EgresoDto> RegistrarEgresoAsync(RegistrarEgresoDto dto, CancellationToken ct)
    {
        sesion.ExigirSucursal();
        var (egreso, turno) = await db.EnTransaccionAsync(async t =>
        {
            var turnoId = await db.TurnosCaja.Where(x => x.CerradoEn == null).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(t)
                ?? throw ExcepcionDeNegocio.Conflicto("La caja está cerrada. Ábrela para registrar un egreso.");
            await db.BloquearTurnoAsync(turnoId, t);
            var abierto = await db.TurnosCaja.FirstAsync(x => x.Id == turnoId, t);

            var disponible = abierto.EfectivoDisponible(await ResumenAsync(abierto.Id, t), await ResumenEgresosAsync(abierto.Id, t));
            var nuevo = EgresoCaja.Registrar(abierto, dto.Tipo, dto.Concepto, dto.Monto, disponible, sesion.ExigirUsuario(), sesion.Nombre, fecha.Ahora);
            db.EgresosCaja.Add(nuevo);
            await db.SaveChangesAsync(t);
            return (nuevo, abierto);
        }, ct);
        return Mapear(egreso, turno);
    }

    public async Task<EgresoDto> AnularEgresoAsync(Guid id, CancellationToken ct)
    {
        sesion.ExigirSucursal();
        var (egreso, turno) = await db.EnTransaccionAsync(async t =>
        {
            var turnoId = await db.TurnosCaja.Where(x => x.CerradoEn == null).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(t);
            if (turnoId is { } idTurno) await db.BloquearTurnoAsync(idTurno, t);
            var abierto = turnoId is { } idT ? await db.TurnosCaja.FirstAsync(x => x.Id == idT, t) : null;

            var existente = await db.EgresosCaja.FirstOrDefaultAsync(e => e.Id == id, t) ?? throw ExcepcionDeNegocio.NoEncontrado("el egreso");
            existente.Anular(abierto, sesion.Nombre, fecha.Ahora);
            await db.SaveChangesAsync(t);
            return (existente, abierto);
        }, ct);
        return Mapear(egreso, turno);
    }

    private async Task<ResumenDeEgresos> ResumenEgresosAsync(Guid turnoId, CancellationToken ct)
        => ResumenDeEgresos.De(await db.EgresosCaja.AsNoTracking().Where(e => e.TurnoCajaId == turnoId).ToListAsync(ct));

    private static EgresoDto Mapear(EgresoCaja e, TurnoCaja? turnoAbierto)
        => new(e.Id, e.Fecha, e.Tipo, e.Concepto, e.Monto, e.UsuarioNombre, e.Anulado, e.AnuladoPorNombre, e.SePuedeAnular(turnoAbierto));

    private async Task<ResumenDeCobros> ResumenAsync(Guid turnoId, CancellationToken ct)
    {
        var cobros = await db.Cobros.AsNoTracking().Include(c => c.Pagos).Where(c => c.TurnoCajaId == turnoId).ToListAsync(ct);
        return ResumenDeCobros.De(cobros);
    }

    // Un turno abierto muestra los totales en vivo; uno cerrado, la foto que quedó al cerrarlo.
    private Task<Dictionary<Guid, string>> NombresSucursalesAsync(CancellationToken ct)
        => db.Sucursales.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Nombre, ct);

    private async Task<TurnoCajaDto> MapearAsync(TurnoCaja t, CancellationToken ct, Dictionary<Guid, string>? sucursales = null)
    {
        sucursales ??= await NombresSucursalesAsync(ct);
        var resumen = t.EstaAbierto
            ? await ResumenAsync(t.Id, ct)
            : new ResumenDeCobros(t.TotalEfectivo, t.TotalQr, t.TotalTarjeta, t.CantidadCobros);
        var egresos = t.EstaAbierto ? await ResumenEgresosAsync(t.Id, ct) : new ResumenDeEgresos(t.TotalGastos, t.TotalRetiros, 0);
        var esperado = t.EfectivoDisponible(resumen, egresos);
        return new TurnoCajaDto(
            t.Id, t.EstaAbierto, t.AbiertoEn, t.AbiertoPorNombre, t.MontoInicial, t.CerradoEn, t.CerradoPorNombre,
            resumen.Efectivo, resumen.Qr, resumen.Tarjeta, resumen.Total, resumen.Cantidad, egresos.Gastos, egresos.Retiros,
            esperado, t.EfectivoContado, t.EfectivoContado is { } contado ? contado - esperado : null, t.Observacion,
            sucursales.Count > 1 ? sucursales.GetValueOrDefault(t.SucursalId) : null);
    }
}
