using PosGym.Domain.Comun;

namespace PosGym.Domain.Entidades;

// Un turno de caja: se abre con un monto de cambio y se cierra contando el efectivo.
// Solo puede haber un turno abierto por sucursal (índice único parcial en la base).
public class TurnoCaja : IPerteneceASucursal
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid GimnasioId { get; set; }
    public Guid SucursalId { get; set; }

    public DateTimeOffset AbiertoEn { get; private set; }
    public Guid AbiertoPorId { get; private set; }
    public string AbiertoPorNombre { get; private set; } = string.Empty;
    public decimal MontoInicial { get; private set; }

    public DateTimeOffset? CerradoEn { get; private set; }
    public Guid? CerradoPorId { get; private set; }
    public string? CerradoPorNombre { get; private set; }
    public string? Observacion { get; private set; }

    // Foto de los totales al cerrar: el reporte de un turno cerrado no cambia aunque cambie algo después.
    public decimal TotalEfectivo { get; private set; }
    public decimal TotalQr { get; private set; }
    public decimal TotalTarjeta { get; private set; }
    public int CantidadCobros { get; private set; }
    public decimal TotalGastos { get; private set; }
    public decimal TotalRetiros { get; private set; }
    public decimal? EfectivoContado { get; private set; }

    public bool EstaAbierto => CerradoEn is null;
    public decimal Total => TotalEfectivo + TotalQr + TotalTarjeta;
    // Lo que debería haber en el cajón: el cambio inicial, más lo cobrado en efectivo, menos lo que salió (egresos).
    public decimal EfectivoEsperado => MontoInicial + TotalEfectivo - TotalGastos - TotalRetiros;

    // Lo mismo, para un turno abierto (con los totales en vivo).
    public decimal EfectivoDisponible(ResumenDeCobros cobros, ResumenDeEgresos egresos) => MontoInicial + cobros.Efectivo - egresos.Total;
    public decimal? Diferencia => EfectivoContado is { } contado ? contado - EfectivoEsperado : null;

    private TurnoCaja() { }

    public static TurnoCaja Abrir(Guid usuarioId, string usuarioNombre, decimal montoInicial, DateTimeOffset ahora)
    {
        Dinero.ExigirNoNegativo(montoInicial, "El monto inicial");
        return new TurnoCaja
        {
            AbiertoEn = ahora,
            AbiertoPorId = usuarioId,
            AbiertoPorNombre = usuarioNombre,
            MontoInicial = Dinero.Redondear(montoInicial),
        };
    }

    public void Cerrar(ResumenDeCobros resumen, decimal efectivoContado, string? observacion, Guid usuarioId, string usuarioNombre, DateTimeOffset ahora)
        => Cerrar(resumen, ResumenDeEgresos.Ninguno, efectivoContado, observacion, usuarioId, usuarioNombre, ahora);

    public void Cerrar(ResumenDeCobros resumen, ResumenDeEgresos egresos, decimal efectivoContado, string? observacion, Guid usuarioId, string usuarioNombre, DateTimeOffset ahora)
    {
        if (!EstaAbierto) throw ExcepcionDeNegocio.Conflicto("Este turno ya está cerrado.");
        Dinero.ExigirNoNegativo(efectivoContado, "El efectivo contado");

        TotalEfectivo = resumen.Efectivo;
        TotalQr = resumen.Qr;
        TotalTarjeta = resumen.Tarjeta;
        CantidadCobros = resumen.Cantidad;
        TotalGastos = egresos.Gastos;
        TotalRetiros = egresos.Retiros;
        EfectivoContado = Dinero.Redondear(efectivoContado);
        Observacion = Texto.Opcional(observacion, "La observación", 300);
        CerradoEn = ahora;
        CerradoPorId = usuarioId;
        CerradoPorNombre = usuarioNombre;
    }
}

// Totales por medio de pago de un conjunto de cobros.
public sealed record ResumenDeCobros(decimal Efectivo, decimal Qr, decimal Tarjeta, int Cantidad)
{
    public static ResumenDeCobros De(IEnumerable<Cobro> cobros)
    {
        var validos = cobros.Where(c => !c.Anulado).ToList();
        decimal Suma(MedioDePago medio) => validos.SelectMany(c => c.Pagos).Where(p => p.Medio == medio).Sum(p => p.Monto);
        // Una deuda no es un cobro de la caja: no trae plata (la trae el cobro que la paga).
        return new ResumenDeCobros(Suma(MedioDePago.Efectivo), Suma(MedioDePago.Qr), Suma(MedioDePago.Tarjeta), validos.Count(c => !c.EsDeuda));
    }

    public decimal Total => Efectivo + Qr + Tarjeta;
}
