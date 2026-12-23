using PosGym.Application.Abstracciones;
using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace PosGym.Application.Cobros;

// Clases + PrecioPorClase (solo en líneas de plan): se cobran N clases a un monto libre en vez del plan completo.
public sealed record LineaNuevaDto(Guid? PlanId, Guid? ProductoId, int Cantidad = 1, Guid? HorarioId = null, int? Clases = null, decimal? PrecioPorClase = null,
    // MontoLibre + VigenteHasta (solo en planes con duración): lo que realmente pagó y hasta cuándo queda vigente.
    decimal? MontoLibre = null, DateOnly? VigenteHasta = null,
    // VigenteDesde: cuándo empieza el periodo, en vez del cálculo automático (siguió viniendo después de vencer).
    // Nota: detalle corto que queda en el ticket ("pagó medio mes").
    DateOnly? VigenteDesde = null, string? Nota = null,
    // DeudaId: el cobro que quedó debiendo y se paga completo en esta línea (en vez de un plan o un producto).
    Guid? DeudaId = null);

public sealed record PagoDto(MedioDePago Medio, decimal Monto);

public sealed record DescuentoDto(TipoDescuento Tipo, decimal Valor, string? Motivo);

public sealed record FacturaDto(string? RazonSocial, string? Nit);

public sealed record NuevoCobroDto(
    Guid? AlumnoId,
    IReadOnlyList<LineaNuevaDto> Lineas,
    DescuentoDto? Descuento,
    IReadOnlyList<PagoDto> Pagos,
    FacturaDto? Factura,
    // Una oferta vigente de la sucursal: el descuento lo calcula el servidor sobre los planes a los que aplica.
    Guid? OfertaId = null,
    // Deja los planes activos sin cobrar: queda la deuda y no entra plata a la caja.
    bool DejarDeuda = false,
    // Cuándo dijo que va a pagar (obligatorio al dejar deuda): ese día avisa la campanita.
    DateOnly? PagaraEl = null);

public sealed record TicketLineaDto(string Descripcion, int Cantidad, decimal PrecioUnitario, decimal Subtotal, DateOnly? VigenciaDesde, DateOnly? VigenciaHasta, string? Horario);

public sealed record TicketDto(
    Guid Id,
    int Numero,
    DateTimeOffset Fecha,
    string Cajero,
    string? Alumno,
    IReadOnlyList<TicketLineaDto> Lineas,
    decimal Subtotal,
    decimal Descuento,
    string? DescuentoMotivo,
    decimal Total,
    IReadOnlyList<PagoDto> Pagos,
    bool RequiereFactura,
    string? FacturaRazonSocial,
    string? FacturaNit,
    string? NumeroFactura,
    TicketGimnasioDto Gimnasio,
    bool Anulado,
    string? MotivoAnulacion,
    string? AnuladoPor,
    bool SePuedeAnular,
    string? AlumnoTelefono = null,
    bool EsDeuda = false,
    decimal Saldo = 0,
    DateOnly? PagaraEl = null);

// Direccion y Telefono son los de la sucursal donde se cobró (si no los tiene, los del gimnasio).
public sealed record TicketGimnasioDto(string Nombre, string? Nit, string? Direccion, string? Telefono, string? EncabezadoTicket, string? PieTicket, int AnchoMm, bool MostrarVigencia, string? Sucursal = null);

// Historial de ventas (módulo Ventas): filtros y totales del periodo.
public sealed record FiltroVentasDto(DateOnly? Desde, DateOnly? Hasta, MedioDePago? Medio, string? Estado, string? Texto);

// Total: lo que entró (efectivo + QR + tarjeta). PorCobrar: lo que quedó debiendo en el periodo y todavía no se pagó.
public sealed record TotalesVentasDto(decimal Efectivo, decimal Qr, decimal Tarjeta, decimal Total, int Cobros, int Anulados, decimal Descuentos, decimal PorCobrar = 0, int Deudas = 0);

public sealed record HistorialVentasDto(DateOnly Desde, DateOnly Hasta, TotalesVentasDto Totales, IReadOnlyList<CobroResumenDto> Cobros);

public sealed record CobroResumenDto(Guid Id, int Numero, DateTimeOffset Fecha, string? Alumno, string Detalle, decimal Total, string Medios, string Cajero, bool RequiereFactura, string? NumeroFactura, bool Anulado, bool SePuedeAnular, string? Sucursal = null, bool EsDeuda = false, decimal Saldo = 0);

// Un cobro completo, para la ficha del alumno (tablas de membresías, productos y pagos).
public sealed record CobroDetalleDto(
    Guid Id,
    int Numero,
    DateTimeOffset Fecha,
    string Cajero,
    IReadOnlyList<TicketLineaDto> Lineas,
    decimal Subtotal,
    decimal Descuento,
    string? DescuentoMotivo,
    decimal Total,
    IReadOnlyList<PagoDto> Pagos,
    bool RequiereFactura,
    string? NumeroFactura,
    bool Anulado,
    string? MotivoAnulacion,
    bool SePuedeAnular,
    string? Sucursal = null,
    bool EsDeuda = false,
    decimal Saldo = 0);

// Una deuda pendiente: el cobro que la dejó, a quién y cuánto.
public sealed record DeudaDto(Guid CobroId, int Numero, DateTimeOffset Fecha, Guid AlumnoId, string Alumno, string? Telefono, string Detalle, decimal Monto, int Dias, string Cajero, string? Sucursal, DateOnly? PagaraEl = null);

public sealed record FechaDePagoDto(DateOnly Fecha);

public sealed record AnularCobroDto(string Motivo);

public sealed record PendienteFacturaDto(Guid Id, int Numero, DateTimeOffset Fecha, string? Alumno, string RazonSocial, string Nit, string Detalle, decimal Total);

public sealed record RegistrarFacturaDto(string NumeroFactura);

public interface ICobrosService
{
    Task<TicketDto> CobrarAsync(NuevoCobroDto dto, CancellationToken ct);
    Task<TicketDto> TicketAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<CobroResumenDto>> DelDiaAsync(DateOnly? dia, CancellationToken ct);
    Task<IReadOnlyList<PendienteFacturaDto>> PendientesDeFacturaAsync(CancellationToken ct);
    Task RegistrarFacturaAsync(Guid id, RegistrarFacturaDto dto, CancellationToken ct);
    Task<TicketDto> AnularAsync(Guid id, AnularCobroDto dto, CancellationToken ct);
    Task<HistorialVentasDto> HistorialAsync(FiltroVentasDto filtro, CancellationToken ct);
    Task<IReadOnlyList<DeudaDto>> DeudasAsync(Guid? alumnoId, CancellationToken ct);
    Task FijarFechaDePagoAsync(Guid id, FechaDePagoDto dto, CancellationToken ct);
    Task<TicketDto> BorrarDeudaAsync(Guid id, AnularCobroDto dto, CancellationToken ct);
}

public sealed class CobrosService(IAppDbContext db, INumeradorCobros numerador, ISesionActual sesion, IFechaLocal fecha) : ICobrosService
{
    public async Task<TicketDto> CobrarAsync(NuevoCobroDto dto, CancellationToken ct)
    {
        var sucursalId = sesion.ExigirSucursal();
        var usuarioId = sesion.ExigirUsuario();
        if (dto.Descuento is { Valor: > 0 }) sesion.ExigirPermiso(Permisos.CobrosDescuento, "aplicar descuentos");
        if (dto.DejarDeuda)
        {
            sesion.ExigirPermiso(Permisos.CobrosDeuda, "dejar una deuda");
            if (dto.PagaraEl is null) throw new ExcepcionDeNegocio("Indica cuándo va a pagar la deuda.");
        }
        if (dto.OfertaId is not null && dto.Descuento is { Valor: > 0 })
            throw new ExcepcionDeNegocio("Aplica una oferta o un descuento manual, no los dos.");
        var hayLibre = (dto.Lineas ?? []).Any(l => l.MontoLibre is not null || l.VigenteHasta is not null);
        if (hayLibre)
        {
            sesion.ExigirPermiso(Permisos.CobrosDescuento, "cobrar un monto o una vigencia distintos a los del plan");
            if (dto.OfertaId is not null) throw new ExcepcionDeNegocio("Una oferta no se combina con un monto libre.");
        }

        var cobroId = await db.EnTransaccionAsync(async t =>
        {
            var turnoId = await db.TurnosCaja.Where(x => x.CerradoEn == null).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(t)
                ?? throw ExcepcionDeNegocio.Conflicto("La caja está cerrada. Ábrela para poder cobrar.");
            // Si en este momento alguien está cerrando la caja, el cobro espera; después lee el turno ya cerrado
            // y Cobro.Crear lo rechaza.
            await db.BloquearTurnoAsync(turnoId, t);
            var turno = await db.TurnosCaja.FirstAsync(x => x.Id == turnoId, t);

            var alumno = dto.AlumnoId is { } alumnoId
                ? await db.Alumnos.Include(a => a.Membresias).FirstOrDefaultAsync(a => a.Id == alumnoId, t) ?? throw ExcepcionDeNegocio.NoEncontrado("el alumno")
                : null;

            var (lineas, deudas) = await ArmarLineasAsync(dto.Lineas ?? [], alumno, t);
            if (dto.DejarDeuda && deudas.Count > 0) throw new ExcepcionDeNegocio("Una deuda no se paga dejando otra deuda.");
            var numero = await numerador.SiguienteAsync(sucursalId, t);
            var descuento = dto.OfertaId is { } ofertaId
                ? await DescuentoDeOfertaAsync(ofertaId, lineas, t)
                : dto.Descuento is { } d ? new Descuento(d.Tipo, d.Valor, d.Motivo) : null;

            var cobro = Cobro.Crear(
                numero, turno, usuarioId, sesion.Nombre, alumno, lineas,
                descuento,
                (dto.Pagos ?? []).Select(p => (p.Medio, p.Monto)).ToList(),
                dto.Factura is { } f ? new DatosFactura(f.RazonSocial, f.Nit) : null,
                fecha.Ahora,
                dto.DejarDeuda,
                dto.PagaraEl,
                fecha.Hoy);
            foreach (var deuda in deudas) deuda.MarcarDeudaPagada(cobro.Id, fecha.Ahora);

            db.Cobros.Add(cobro);
            await db.SaveChangesAsync(t);
            return cobro.Id;
        }, ct);

        return await TicketAsync(cobroId, ct);
    }

    // El descuento de una oferta se calcula solo sobre las líneas de los planes a los que aplica (no sobre productos).
    private async Task<Descuento> DescuentoDeOfertaAsync(Guid ofertaId, IReadOnlyList<CobroLinea> lineas, CancellationToken ct)
    {
        var oferta = await db.Ofertas.FirstOrDefaultAsync(o => o.Id == ofertaId, ct) ?? throw ExcepcionDeNegocio.NoEncontrado("la oferta");
        if (!oferta.VigenteEn(fecha.Hoy)) throw new ExcepcionDeNegocio($"La oferta {oferta.Nombre} no está vigente.");
        var base_ = lineas.Where(l => l.PlanId is { } p && oferta.AplicaA(p)).Sum(l => l.Subtotal);
        if (base_ <= 0) throw new ExcepcionDeNegocio($"La oferta {oferta.Nombre} no aplica a nada de este cobro.");
        var monto = oferta.Tipo == TipoDescuento.Porcentaje ? Dinero.Redondear(base_ * oferta.Valor / 100m) : Math.Min(oferta.Valor, base_);
        return new Descuento(TipoDescuento.Monto, monto, $"Oferta: {oferta.Nombre}");
    }

    // Arma las líneas en el orden recibido. Las de plan renuevan la membresía del alumno en esa disciplina
    // (si paga dos planes seguidos de la misma disciplina, el segundo empieza cuando termina el primero).
    // Las de deuda pagan completo un cobro que quedó debiendo (devuelve esas deudas para marcarlas pagadas).
    private async Task<(List<CobroLinea> Lineas, List<Cobro> Deudas)> ArmarLineasAsync(IReadOnlyList<LineaNuevaDto> pedidas, Alumno? alumno, CancellationToken ct)
    {
        if (pedidas.Count > 50) throw new ExcepcionDeNegocio("Demasiadas líneas en un solo cobro.");

        var deudaIds = pedidas.Where(l => l.DeudaId is not null).Select(l => l.DeudaId!.Value).ToList();
        if (deudaIds.Count != deudaIds.Distinct().Count()) throw new ExcepcionDeNegocio("Cada deuda va una sola vez.");
        // La alumna es de todo el gimnasio: puede pagar en un local lo que quedó debiendo en otro.
        var deudas = deudaIds.Count == 0
            ? new Dictionary<Guid, Cobro>()
            : await db.Cobros.IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales).Include(c => c.Lineas)
                .Where(c => deudaIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);

        var planIds = pedidas.Where(l => l.PlanId is not null).Select(l => l.PlanId!.Value).Distinct().ToList();
        var productoIds = pedidas.Where(l => l.ProductoId is not null).Select(l => l.ProductoId!.Value).Distinct().ToList();
        var planes = await db.Planes.Include(p => p.Horarios).Where(p => planIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var productos = await db.Productos.Where(p => productoIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);

        var inscritos = await Catalogo.PlanesService.InscritosAsync(db, planes.Values.Where(p => p.EsTaller && p.Cupo != null).Select(p => p.Id).ToList(), ct);
        var lineas = new List<CobroLinea>(pedidas.Count);
        foreach (var pedida in pedidas)
        {
            if (new[] { pedida.PlanId, pedida.ProductoId, pedida.DeudaId }.Count(x => x is not null) != 1)
                throw new ExcepcionDeNegocio("Cada línea es un plan, un producto o una deuda.");

            if (pedida.DeudaId is { } deudaId)
            {
                var deuda = deudas.GetValueOrDefault(deudaId) ?? throw ExcepcionDeNegocio.NoEncontrado("la deuda");
                if (alumno is null || deuda.AlumnoId != alumno.Id) throw new ExcepcionDeNegocio("Esa deuda es de otro alumno.");
                lineas.Add(CobroLinea.DePagoDeDeuda(deuda));
                continue;
            }

            if (pedida.PlanId is { } planId)
            {
                var plan = planes.GetValueOrDefault(planId) ?? throw ExcepcionDeNegocio.NoEncontrado("el plan");
                if (alumno is null && plan.TieneDuracion && pedida.Clases is null) throw new ExcepcionDeNegocio("Para cobrar un plan hay que elegir al alumno.");
                if (pedida.Cantidad != 1) throw new ExcepcionDeNegocio("Un plan se cobra de a uno.");
                if (!plan.Activo) throw new ExcepcionDeNegocio($"El plan {plan.Nombre} está desactivado.");
                if (pedida.Clases is not null || pedida.PrecioPorClase is not null)
                {
                    if (plan.EsTaller) throw new ExcepcionDeNegocio($"{plan.Nombre} es un taller: no se cobra por clases.");
                    if (pedida.Clases is not { } clases || pedida.PrecioPorClase is not { } precioClase)
                        throw new ExcepcionDeNegocio("Indica cuántas clases y el monto por clase.");
                    var horarioClase = pedida.HorarioId is { } hId
                        ? plan.BuscarHorario(hId) ?? throw new ExcepcionDeNegocio($"Ese horario no es del plan {plan.Nombre}.")
                        : plan.Horarios.Count == 1 ? plan.Horarios[0] : null;
                    lineas.Add(CobroLinea.DePlanPorClases(plan, horarioClase, clases, precioClase));
                    continue;
                }
                if (plan is { EsTaller: true, Cupo: { } cupo })
                {
                    var tomados = inscritos.GetValueOrDefault(plan.Id);
                    if (tomados >= cupo) throw ExcepcionDeNegocio.Conflicto($"El taller {plan.Nombre} ya no tiene cupo ({cupo} inscritos).");
                    inscritos[plan.Id] = tomados + 1;
                }
                // Si el plan tiene un solo horario, va ese; si tiene varios, hay que elegir.
                var horario = pedida.HorarioId is { } horarioId
                    ? plan.BuscarHorario(horarioId) ?? throw new ExcepcionDeNegocio($"Ese horario no es del plan {plan.Nombre}.")
                    : plan.Horarios.Count == 1 ? plan.Horarios[0] : null;
                if (!plan.TieneDuracion)
                {
                    // Sin duración: no crea ni mueve ninguna vigencia.
                    lineas.Add(CobroLinea.DePlanSinVigencia(plan, horario));
                    continue;
                }
                // Empezar más tarde de lo que toca le regala días: eso requiere el mismo permiso que un descuento.
                // Empezar antes (mantener el ciclo de quien siguió viniendo) lo puede hacer cualquiera que cobra.
                if (pedida.VigenteDesde is { } desdePedido && desdePedido > alumno!.InicioDeNuevaMembresia(fecha.Hoy, plan.DisciplinaId))
                    sesion.ExigirPermiso(Permisos.CobrosDescuento, "hacer empezar un periodo más adelante");
                if (pedida.MontoLibre is not null || pedida.VigenteHasta is not null)
                {
                    if (pedida.MontoLibre is not { } monto || pedida.VigenteHasta is not { } hastaLibre)
                        throw new ExcepcionDeNegocio($"Para {plan.Nombre} indica el monto cobrado y hasta cuándo queda vigente.");
                    var (dLibre, hLibre) = alumno!.AplicarMembresia(plan, horario, fecha.Hoy, hastaLibre, pedida.VigenteDesde);
                    lineas.Add(CobroLinea.DePlanLibre(plan, horario, dLibre, hLibre, monto, pedida.Nota));
                    continue;
                }
                var (desde, hasta) = alumno!.AplicarMembresia(plan, horario, fecha.Hoy, desdeManual: pedida.VigenteDesde);
                lineas.Add(CobroLinea.DePlan(plan, horario, desde, hasta, pedida.Nota));
            }
            else
            {
                var producto = productos.GetValueOrDefault(pedida.ProductoId!.Value) ?? throw ExcepcionDeNegocio.NoEncontrado("el producto");
                lineas.Add(CobroLinea.DeProducto(producto, pedida.Cantidad));
                // Si el cobro falla después, la transacción revierte también el stock.
                producto.DescontarStock(pedida.Cantidad);
            }
        }
        return (lineas, deudas.Values.ToList());
    }

    public async Task<TicketDto> TicketAsync(Guid id, CancellationToken ct)
    {
        var cobro = await db.Cobros.AsNoTracking().Include(c => c.Lineas).Include(c => c.Pagos)
            .FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw ExcepcionDeNegocio.NoEncontrado("el cobro");
        var gimnasio = await db.Gimnasios.AsNoTracking().FirstAsync(g => g.Id == cobro.GimnasioId, ct);
        var sucursal = await db.Sucursales.AsNoTracking().FirstAsync(s => s.Id == cobro.SucursalId, ct);
        // El nombre de la sucursal solo sale en el ticket si el gimnasio tiene más de una.
        var variasSucursales = await db.Sucursales.CountAsync(ct) > 1;
        var turnoAbierto = await TurnoAbiertoAsync(ct);
        var alumnoTelefono = cobro.AlumnoId is { } alumnoId
            ? await db.Alumnos.AsNoTracking().Where(a => a.Id == alumnoId).Select(a => a.Telefono).FirstOrDefaultAsync(ct)
            : null;

        return new TicketDto(
            cobro.Id, cobro.Numero, cobro.Fecha, cobro.UsuarioNombre, cobro.AlumnoNombre,
            cobro.Lineas.OrderBy(l => l.Orden).ThenBy(l => l.Id).Select(l => new TicketLineaDto(l.Descripcion, l.Cantidad, l.PrecioUnitario, l.Subtotal, l.VigenciaDesde, l.VigenciaHasta, l.HorarioTexto)).ToList(),
            cobro.Subtotal, cobro.DescuentoMonto, cobro.DescuentoMotivo, cobro.Total,
            cobro.Pagos.OrderBy(p => p.Medio).Select(p => new PagoDto(p.Medio, p.Monto)).ToList(),
            cobro.RequiereFactura, cobro.FacturaRazonSocial, cobro.FacturaNit, cobro.NumeroFactura,
            new TicketGimnasioDto(gimnasio.Nombre, gimnasio.Nit, sucursal.Direccion ?? gimnasio.Direccion, sucursal.Telefono ?? gimnasio.Telefono, gimnasio.EncabezadoTicket, gimnasio.PieTicket, gimnasio.AnchoTicketMm, gimnasio.MostrarVigenciaEnTicket, variasSucursales ? sucursal.Nombre : null),
            cobro.Anulado, cobro.MotivoAnulacion, cobro.AnuladoPorNombre, cobro.SePuedeAnular(turnoAbierto),
            alumnoTelefono, cobro.EsDeuda, cobro.Saldo, cobro.PagaraEl);
    }

    public async Task<IReadOnlyList<CobroResumenDto>> DelDiaAsync(DateOnly? dia, CancellationToken ct)
    {
        var (desde, hasta) = fecha.RangoDelDia(dia ?? fecha.Hoy);
        var cobros = await db.Cobros.AsNoTracking().Include(c => c.Lineas).Include(c => c.Pagos)
            .Where(c => c.Fecha >= desde && c.Fecha < hasta)
            .OrderByDescending(c => c.Fecha).ThenByDescending(c => c.Numero)
            .ToListAsync(ct);
        var turnoAbierto = await TurnoAbiertoAsync(ct);
        var sucursales = await NombresSucursalesAsync(ct);

        return cobros.Select(c => Resumen(c, turnoAbierto, sucursales)).ToList();
    }

    public async Task<IReadOnlyList<PendienteFacturaDto>> PendientesDeFacturaAsync(CancellationToken ct)
    {
        var cobros = await db.Cobros.AsNoTracking().Include(c => c.Lineas)
            .Where(c => c.RequiereFactura && c.NumeroFactura == null && !c.Anulado)
            .OrderBy(c => c.Numero)
            .ToListAsync(ct);
        return cobros.Select(c => new PendienteFacturaDto(c.Id, c.Numero, c.Fecha, c.AlumnoNombre, c.FacturaRazonSocial!, c.FacturaNit!, Detalle(c), c.Total)).ToList();
    }

    public async Task RegistrarFacturaAsync(Guid id, RegistrarFacturaDto dto, CancellationToken ct)
    {
        var cobro = await db.Cobros.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw ExcepcionDeNegocio.NoEncontrado("el cobro");
        cobro.RegistrarFacturaExterna(dto.NumeroFactura, fecha.Ahora);
        await db.SaveChangesAsync(ct);
    }

    public async Task<TicketDto> AnularAsync(Guid id, AnularCobroDto dto, CancellationToken ct)
    {
        sesion.ExigirSucursal();
        await db.EnTransaccionAsync(async t =>
        {
            // Mismo candado que cobrar y cerrar caja: nadie cierra el turno mientras se anula.
            var turnoId = await db.TurnosCaja.Where(x => x.CerradoEn == null).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(t);
            if (turnoId is { } idTurno) await db.BloquearTurnoAsync(idTurno, t);
            var turno = turnoId is { } idT ? await db.TurnosCaja.FirstAsync(x => x.Id == idT, t) : null;

            var cobro = await db.Cobros.Include(c => c.Lineas).FirstOrDefaultAsync(c => c.Id == id, t)
                ?? throw ExcepcionDeNegocio.NoEncontrado("el cobro");
            cobro.Anular(turno, dto.Motivo, sesion.Nombre, fecha.Ahora);

            // Si este cobro pagaba deudas, vuelven a quedar pendientes.
            var deudaIds = cobro.Lineas.Where(l => l.DeudaCobroId is not null).Select(l => l.DeudaCobroId!.Value).ToList();
            if (deudaIds.Count > 0)
                foreach (var deuda in await db.Cobros.IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales).Where(c => deudaIds.Contains(c.Id)).ToListAsync(t))
                    deuda.ReabrirDeuda();

            // Lo vendido vuelve al stock.
            var productoIds = cobro.Lineas.Where(l => l.ProductoId is not null).Select(l => l.ProductoId!.Value).ToList();
            var productos = await db.Productos.Where(p => productoIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, t);
            foreach (var linea in cobro.Lineas.Where(l => l.ProductoId is not null))
                productos.GetValueOrDefault(linea.ProductoId!.Value)?.DevolverStock(linea.Cantidad);

            // Si pagaba una membresía, la vigencia se rehace con los pagos que siguen valiendo.
            if (cobro.AlumnoId is { } alumnoId && cobro.Lineas.Any(l => l.Tipo == TipoLinea.Plan && l.VigenciaDesde != null))
            {
                var alumno = await db.Alumnos.Include(a => a.Membresias).FirstAsync(a => a.Id == alumnoId, t);
                // De todas las sucursales: la alumna es compartida y la vigencia se rehace con todo lo que pagó, en cualquier local.
                var periodos = await db.Cobros.IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales).AsNoTracking()
                    .Where(c => c.AlumnoId == alumnoId && !c.Anulado && c.Id != cobro.Id)
                    .SelectMany(c => c.Lineas)
                    .Where(l => l.Tipo == TipoLinea.Plan && l.VigenciaDesde != null)
                    .Select(l => new { l.DisciplinaId, l.PlanId, l.Descripcion, l.HorarioId, l.HorarioTexto, l.VigenciaDesde, l.VigenciaHasta })
                    .ToListAsync(t);
                var importados = await db.PeriodosImportados.AsNoTracking().Where(p => p.AlumnoId == alumnoId).ToListAsync(t);
                alumno.RecalcularMembresia(periodos
                    .Select(p => new PeriodoPagado(p.DisciplinaId, p.PlanId, p.Descripcion, p.HorarioId, p.HorarioTexto, p.VigenciaDesde!.Value, p.VigenciaHasta!.Value))
                    .Concat(importados.Select(p => p.ComoPeriodo()))
                    .ToList());
            }

            await db.SaveChangesAsync(t);
            return true;
        }, ct);
        return await TicketAsync(id, ct);
    }

    public const int MaximoDiasHistorial = 366;
    public const int MaximoCobrosHistorial = 3000;

    public async Task<HistorialVentasDto> HistorialAsync(FiltroVentasDto filtro, CancellationToken ct)
    {
        var hasta = filtro.Hasta ?? fecha.Hoy;
        var desde = filtro.Desde ?? new DateOnly(hasta.Year, hasta.Month, 1);
        if (desde > hasta) throw new ExcepcionDeNegocio("La fecha 'desde' es posterior a 'hasta'.");
        if (hasta.DayNumber - desde.DayNumber > MaximoDiasHistorial) throw new ExcepcionDeNegocio("Elige un periodo de hasta un año.");

        var (inicio, _) = fecha.RangoDelDia(desde);
        var (_, fin) = fecha.RangoDelDia(hasta);
        var consulta = db.Cobros.AsNoTracking().Include(c => c.Lineas).Include(c => c.Pagos)
            .Where(c => c.Fecha >= inicio && c.Fecha < fin);

        consulta = filtro.Estado switch
        {
            "anulados" => consulta.Where(c => c.Anulado),
            "deudas" => consulta.Where(c => c.EsDeuda && !c.Anulado && c.Saldo > 0),
            "todos" => consulta,
            _ => consulta.Where(c => !c.Anulado),
        };
        if (filtro.Medio is { } medio) consulta = consulta.Where(c => c.Pagos.Any(p => p.Medio == medio));
        if (!string.IsNullOrWhiteSpace(filtro.Texto))
        {
            var t = filtro.Texto.Trim().ToLower();
            var numero = int.TryParse(t, out var n) ? n : -1;
            consulta = consulta.Where(c => c.Numero == numero
                                           || (c.AlumnoNombre != null && c.AlumnoNombre.ToLower().Contains(t))
                                           || c.UsuarioNombre.ToLower().Contains(t));
        }

        var cobros = await consulta.OrderByDescending(c => c.Numero).Take(MaximoCobrosHistorial).ToListAsync(ct);
        var turnoAbierto = await TurnoAbiertoAsync(ct);
        var sucursales = await NombresSucursalesAsync(ct);
        var validos = cobros.Where(c => !c.Anulado).ToList();
        decimal Suma(MedioDePago m) => validos.SelectMany(c => c.Pagos).Where(p => p.Medio == m).Sum(p => p.Monto);
        var efectivo = Suma(MedioDePago.Efectivo);
        var qr = Suma(MedioDePago.Qr);
        var tarjeta = Suma(MedioDePago.Tarjeta);
        var deudasPendientes = validos.Where(c => c.DeudaPendiente).ToList();
        var totales = new TotalesVentasDto(
            efectivo, qr, tarjeta, efectivo + qr + tarjeta,
            validos.Count(c => !c.EsDeuda), cobros.Count(c => c.Anulado), validos.Sum(c => c.DescuentoMonto),
            deudasPendientes.Sum(c => c.Saldo), deudasPendientes.Count);

        return new HistorialVentasDto(desde, hasta, totales, cobros.Select(c => Resumen(c, turnoAbierto, sucursales)).ToList());
    }

    private static CobroResumenDto Resumen(Cobro c, TurnoCaja? turnoAbierto, Dictionary<Guid, string> sucursales)
        => new(c.Id, c.Numero, c.Fecha, c.AlumnoNombre, Detalle(c), c.Total, Medios(c),
            c.UsuarioNombre, c.RequiereFactura, c.NumeroFactura, c.Anulado, c.SePuedeAnular(turnoAbierto), sucursales.GetValueOrDefault(c.SucursalId),
            c.EsDeuda, c.Saldo);

    private static string Medios(Cobro c)
        => c.EsDeuda ? (c.Saldo > 0 ? "Debe" : "Deuda pagada") : string.Join(" + ", c.Pagos.OrderBy(p => p.Medio).Select(p => NombreMedio(p.Medio)));

    public async Task<IReadOnlyList<DeudaDto>> DeudasAsync(Guid? alumnoId, CancellationToken ct)
    {
        var consulta = db.Cobros.IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales).AsNoTracking().Include(c => c.Lineas)
            .Where(c => c.EsDeuda && !c.Anulado && c.Saldo > 0);
        if (alumnoId is { } id) consulta = consulta.Where(c => c.AlumnoId == id);
        var deudas = await consulta.OrderBy(c => c.Fecha).Take(1000).ToListAsync(ct);
        var ids = deudas.Select(c => c.AlumnoId!.Value).Distinct().ToList();
        var telefonos = await db.Alumnos.AsNoTracking().Where(a => ids.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Telefono, ct);
        var sucursales = await NombresSucursalesAsync(ct);
        var ahora = fecha.Ahora;
        return deudas.Select(c => new DeudaDto(
            c.Id, c.Numero, c.Fecha, c.AlumnoId!.Value, c.AlumnoNombre ?? "", telefonos.GetValueOrDefault(c.AlumnoId!.Value),
            Detalle(c), c.Saldo, Math.Max(0, (int)(ahora - c.Fecha).TotalDays), c.UsuarioNombre,
            sucursales.Count > 1 ? sucursales.GetValueOrDefault(c.SucursalId) : null, c.PagaraEl)).ToList();
    }

    // La alumna avisó otro día de pago.
    public async Task FijarFechaDePagoAsync(Guid id, FechaDePagoDto dto, CancellationToken ct)
    {
        var cobro = await db.Cobros.IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales).FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw ExcepcionDeNegocio.NoEncontrado("la deuda");
        cobro.FijarFechaDePago(dto.Fecha, fecha.Hoy);
        await db.SaveChangesAsync(ct);
    }

    // Avisó que pagaba y no volvió: se borra la deuda (queda anulada, con su motivo) y el periodo se quita de la vigencia.
    public async Task<TicketDto> BorrarDeudaAsync(Guid id, AnularCobroDto dto, CancellationToken ct)
    {
        var esDeuda = await db.Cobros.IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales).AnyAsync(c => c.Id == id && c.EsDeuda, ct);
        if (!esDeuda) throw new ExcepcionDeNegocio("Ese cobro no es una deuda.");
        return await AnularAsync(id, dto, ct);
    }

    // En el modo "todas" no hay una caja propia: nada se puede anular desde ahí.
    private async Task<TurnoCaja?> TurnoAbiertoAsync(CancellationToken ct)
        => sesion.SucursalId is null ? null : await db.TurnosCaja.AsNoTracking().FirstOrDefaultAsync(t => t.CerradoEn == null, ct);

    private Task<Dictionary<Guid, string>> NombresSucursalesAsync(CancellationToken ct)
        => db.Sucursales.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Nombre, ct);

    internal static CobroDetalleDto MapearDetalle(Cobro c, TurnoCaja? turnoAbierto, string? sucursal = null)
        => new(c.Id, c.Numero, c.Fecha, c.UsuarioNombre,
            c.Lineas.OrderBy(l => l.Orden).ThenBy(l => l.Id).Select(l => new TicketLineaDto(l.Descripcion, l.Cantidad, l.PrecioUnitario, l.Subtotal, l.VigenciaDesde, l.VigenciaHasta, l.HorarioTexto)).ToList(),
            c.Subtotal, c.DescuentoMonto, c.DescuentoMotivo, c.Total,
            c.Pagos.OrderBy(p => p.Medio).Select(p => new PagoDto(p.Medio, p.Monto)).ToList(),
            c.RequiereFactura, c.NumeroFactura, c.Anulado, c.MotivoAnulacion, c.SePuedeAnular(turnoAbierto), sucursal, c.EsDeuda, c.Saldo);

    private static string Detalle(Cobro c)
        => string.Join(", ", c.Lineas.Select(l => l.Cantidad > 1 ? $"{l.Cantidad}× {l.Descripcion}" : l.Descripcion));

    internal static string NombreMedio(MedioDePago medio) => medio switch
    {
        MedioDePago.Efectivo => "Efectivo",
        MedioDePago.Qr => "QR",
        _ => "Tarjeta",
    };
}
