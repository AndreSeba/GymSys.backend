using PosGym.Domain.Comun;

namespace PosGym.Domain.Entidades;

public enum TipoEgreso
{
    // Se pagó algo con el efectivo de la caja: agua para reponer, artículos de limpieza, un servicio...
    Gasto,
    // Alguien se llevó efectivo (por ejemplo, la dueña saca la recaudación o lo deposita).
    Retiro,
}

// Efectivo que sale de la caja durante un turno. Baja el efectivo que debería haber al cerrar.
// Como un cobro, solo se anula dentro del mismo turno y con la caja abierta.
public class EgresoCaja : IPerteneceASucursal
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid GimnasioId { get; set; }
    public Guid SucursalId { get; set; }
    public Guid TurnoCajaId { get; private set; }
    public DateTimeOffset Fecha { get; private set; }
    public TipoEgreso Tipo { get; private set; }
    public string Concepto { get; private set; } = string.Empty;
    public decimal Monto { get; private set; }
    public Guid UsuarioId { get; private set; }
    public string UsuarioNombre { get; private set; } = string.Empty;

    public bool Anulado { get; private set; }
    public DateTimeOffset? AnuladoEn { get; private set; }
    public string? AnuladoPorNombre { get; private set; }

    private EgresoCaja() { }

    // efectivoDisponible: lo que debería haber en la caja ahora (inicial + cobros en efectivo − egresos anteriores).
    public static EgresoCaja Registrar(TurnoCaja turno, TipoEgreso tipo, string concepto, decimal monto, decimal efectivoDisponible,
        Guid usuarioId, string usuarioNombre, DateTimeOffset ahora)
    {
        if (!turno.EstaAbierto) throw ExcepcionDeNegocio.Conflicto("La caja está cerrada. Ábrela para registrar un egreso.");
        if (!Enum.IsDefined(tipo)) throw new ExcepcionDeNegocio("Indica si es un gasto o un retiro.");
        Dinero.ExigirPositivo(monto, "El monto del egreso");
        var redondeado = Dinero.Redondear(monto);
        if (redondeado > efectivoDisponible)
            throw ExcepcionDeNegocio.Conflicto($"En la caja debería haber Bs {efectivoDisponible:0.00} en efectivo. No alcanza para sacar Bs {redondeado:0.00}.");

        return new EgresoCaja
        {
            TurnoCajaId = turno.Id,
            Fecha = ahora,
            Tipo = tipo,
            Concepto = Texto.Requerido(concepto, "El concepto", 120),
            Monto = redondeado,
            UsuarioId = usuarioId,
            UsuarioNombre = usuarioNombre,
        };
    }

    public bool SePuedeAnular(TurnoCaja? turnoAbierto) => !Anulado && turnoAbierto is { EstaAbierto: true } t && t.Id == TurnoCajaId;

    public void Anular(TurnoCaja? turnoAbierto, string usuarioNombre, DateTimeOffset ahora)
    {
        if (Anulado) throw ExcepcionDeNegocio.Conflicto("Este egreso ya estaba anulado.");
        if (!SePuedeAnular(turnoAbierto))
            throw ExcepcionDeNegocio.Conflicto("Solo se puede anular un egreso del turno de caja abierto. Este turno ya se cerró.");
        Anulado = true;
        AnuladoEn = ahora;
        AnuladoPorNombre = usuarioNombre;
    }
}

// Totales de egresos válidos de un turno.
public sealed record ResumenDeEgresos(decimal Gastos, decimal Retiros, int Cantidad)
{
    public static readonly ResumenDeEgresos Ninguno = new(0, 0, 0);

    public static ResumenDeEgresos De(IEnumerable<EgresoCaja> egresos)
    {
        var validos = egresos.Where(e => !e.Anulado).ToList();
        return new ResumenDeEgresos(
            validos.Where(e => e.Tipo == TipoEgreso.Gasto).Sum(e => e.Monto),
            validos.Where(e => e.Tipo == TipoEgreso.Retiro).Sum(e => e.Monto),
            validos.Count);
    }

    public decimal Total => Gastos + Retiros;
}
