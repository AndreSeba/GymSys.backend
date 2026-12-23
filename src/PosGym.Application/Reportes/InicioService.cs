using PosGym.Application.Abstracciones;
using PosGym.Application.Alumnos;
using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace PosGym.Application.Reportes;

public sealed record IngresosDto(decimal Efectivo, decimal Qr, decimal Tarjeta, decimal Total, int Cobros);

public sealed record InicioDto(
    DateOnly Hoy,
    IngresosDto IngresosHoy,
    IngresosDto IngresosMes,
    int AlumnosActivos,
    int AlDia,
    int PorVencer,
    int Vencidos,
    int SinPlan,
    int PendientesFactura,
    bool CajaAbierta,
    IReadOnlyList<AlumnoDto> ProximosAVencer,
    IReadOnlyList<AlumnoDto> VencidosRecientes,
    IReadOnlyList<ProductoStockDto> ProductosPorAgotarse,
    // Deudas pendientes de todo el gimnasio (la alumna puede pagar en cualquier sucursal).
    int Deudas = 0,
    decimal MontoDeudas = 0);

public sealed record ProductoStockDto(Guid Id, string Nombre, int Stock, string? Sucursal = null);

public interface IInicioService
{
    Task<InicioDto> ObtenerAsync(CancellationToken ct);
}

public sealed class InicioService(IAppDbContext db, IFechaLocal fecha, ISesionActual sesion) : IInicioService
{
    public async Task<InicioDto> ObtenerAsync(CancellationToken ct)
    {
        var hoy = fecha.Hoy;
        var limiteAviso = hoy.AddDays(Alumno.DiasAvisoVencimiento);

        var alumnos = db.Alumnos.AsNoTracking().Include(a => a.Membresias).Where(a => a.Activo);
        var activos = await alumnos.CountAsync(ct);
        var sinPlan = await alumnos.CountAsync(a => a.VigenteHasta == null, ct);
        // Vencido: todas sus disciplinas vencieron. Por vencer: alguna vence en los próximos días.
        var vencidos = await alumnos.CountAsync(a => a.VigenteHasta < hoy, ct);
        var conAviso = alumnos.Where(a => a.VigenteHasta >= hoy && a.Membresias.Any(m => m.VigenteHasta >= hoy && m.VigenteHasta <= limiteAviso));
        var porVencer = await conAviso.CountAsync(ct);

        var proximos = await conAviso
            .OrderBy(a => a.Membresias.Where(m => m.VigenteHasta >= hoy).Min(m => m.VigenteHasta)).Take(10).ToListAsync(ct);
        // Vencidos en los últimos 30 días: los que vale la pena llamar para que renueven.
        var desdeVencidos = hoy.AddDays(-30);
        var recientes = await alumnos.Where(a => a.VigenteHasta < hoy && a.VigenteHasta >= desdeVencidos)
            .OrderByDescending(a => a.VigenteHasta).Take(10).ToListAsync(ct);

        var disciplinas = await Catalogo.PlanesService.NombresDisciplinasAsync(db, ct);
        var (inicioHoy, finHoy) = fecha.RangoDelDia(hoy);
        var (inicioMes, _) = fecha.RangoDelDia(new DateOnly(hoy.Year, hoy.Month, 1));

        var deudas = await db.Cobros.IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales).AsNoTracking()
            .Where(c => c.EsDeuda && !c.Anulado && c.Saldo > 0).Select(c => c.Saldo).ToListAsync(ct);
        return new InicioDto(
            hoy,
            await IngresosAsync(inicioHoy, finHoy, ct),
            await IngresosAsync(inicioMes, finHoy, ct),
            activos,
            activos - sinPlan - vencidos - porVencer,
            porVencer,
            vencidos,
            sinPlan,
            await db.Cobros.CountAsync(c => c.RequiereFactura && c.NumeroFactura == null && !c.Anulado, ct),
            sesion.SucursalId is not null && await db.TurnosCaja.AnyAsync(t => t.CerradoEn == null, ct),
            proximos.Select(a => AlumnosService.Mapear(a, hoy, disciplinas)).ToList(),
            recientes.Select(a => AlumnosService.Mapear(a, hoy, disciplinas)).ToList(),
            await StockBajoAsync(ct),
            deudas.Count,
            deudas.Sum());
    }

    // En el modo "todas" se indica de qué sucursal es cada producto.
    private async Task<IReadOnlyList<ProductoStockDto>> StockBajoAsync(CancellationToken ct)
    {
        var productos = await db.Productos.AsNoTracking()
            .Where(p => p.Activo && p.ControlaStock && p.Stock <= Producto.StockBajo)
            .OrderBy(p => p.Stock).ThenBy(p => p.Nombre)
            .Select(p => new { p.Id, p.Nombre, p.Stock, p.SucursalId })
            .ToListAsync(ct);
        var sucursales = sesion.ModoTodasLasSucursales
            ? await db.Sucursales.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Nombre, ct)
            : new Dictionary<Guid, string>();
        return productos.Select(p => new ProductoStockDto(p.Id, p.Nombre, p.Stock, sucursales.GetValueOrDefault(p.SucursalId))).ToList();
    }

    private async Task<IngresosDto> IngresosAsync(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken ct)
    {
        var cobros = db.Cobros.AsNoTracking().Where(c => c.Fecha >= desde && c.Fecha < hasta && !c.Anulado);
        var porMedio = await cobros.SelectMany(c => c.Pagos)
            .GroupBy(p => p.Medio)
            .Select(g => new { Medio = g.Key, Total = g.Sum(p => p.Monto) })
            .ToListAsync(ct);
        decimal Suma(MedioDePago medio) => porMedio.FirstOrDefault(x => x.Medio == medio)?.Total ?? 0;

        var efectivo = Suma(MedioDePago.Efectivo);
        var qr = Suma(MedioDePago.Qr);
        var tarjeta = Suma(MedioDePago.Tarjeta);
        return new IngresosDto(efectivo, qr, tarjeta, efectivo + qr + tarjeta, await cobros.CountAsync(c => !c.EsDeuda, ct));
    }
}
