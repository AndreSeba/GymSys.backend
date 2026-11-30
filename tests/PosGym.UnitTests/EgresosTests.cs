using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;

namespace PosGym.UnitTests;

public class EgresosTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 14, 0, 0, TimeSpan.Zero);
    private static readonly ResumenDeCobros Cobros = new(Efectivo: 300, Qr: 500, Tarjeta: 0, Cantidad: 4);

    private static TurnoCaja Turno() => TurnoCaja.Abrir(Guid.NewGuid(), "Caja", 100, Ahora);

    private static EgresoCaja Egreso(TurnoCaja turno, TipoEgreso tipo, decimal monto, decimal disponible)
        => EgresoCaja.Registrar(turno, tipo, "Botellones de agua", monto, disponible, Guid.NewGuid(), "Caja", Ahora);

    [Fact]
    public void Egresos_BajanElEfectivoEsperadoAlCerrar()
    {
        var turno = Turno();
        var gasto = Egreso(turno, TipoEgreso.Gasto, 40, 400);
        var retiro = Egreso(turno, TipoEgreso.Retiro, 200, 360);
        var egresos = ResumenDeEgresos.De([gasto, retiro]);
        Assert.Equal(160, turno.EfectivoDisponible(Cobros, egresos));

        turno.Cerrar(Cobros, egresos, 160, null, Guid.NewGuid(), "Caja", Ahora);
        Assert.Equal(40, turno.TotalGastos);
        Assert.Equal(200, turno.TotalRetiros);
        Assert.Equal(160, turno.EfectivoEsperado);
        Assert.Equal(0, turno.Diferencia);
        // El QR no pasa por la caja: no cuenta para el efectivo.
        Assert.Equal(800, turno.Total);
    }

    [Fact]
    public void Egreso_NoSacaMasDeLoQueHayNiConLaCajaCerrada()
    {
        var turno = Turno();
        Assert.Throws<ExcepcionDeNegocio>(() => Egreso(turno, TipoEgreso.Gasto, 400.01m, 400));
        Assert.Throws<ExcepcionDeNegocio>(() => Egreso(turno, TipoEgreso.Gasto, 0, 400));
        Assert.Throws<ExcepcionDeNegocio>(() => EgresoCaja.Registrar(turno, TipoEgreso.Gasto, "  ", 10, 400, Guid.NewGuid(), "Caja", Ahora));

        turno.Cerrar(Cobros, 400, null, Guid.NewGuid(), "Caja", Ahora);
        Assert.Throws<ExcepcionDeNegocio>(() => Egreso(turno, TipoEgreso.Gasto, 10, 400));
    }

    [Fact]
    public void Egreso_SoloSeAnulaEnSuTurnoAbiertoYUnaVez()
    {
        var turno = Turno();
        var gasto = Egreso(turno, TipoEgreso.Gasto, 40, 400);
        Assert.False(gasto.SePuedeAnular(Turno()));

        gasto.Anular(turno, "Laura", Ahora);
        Assert.True(gasto.Anulado);
        Assert.Equal(0, ResumenDeEgresos.De([gasto]).Total);
        Assert.Throws<ExcepcionDeNegocio>(() => gasto.Anular(turno, "Laura", Ahora));

        var otro = Egreso(turno, TipoEgreso.Retiro, 10, 400);
        turno.Cerrar(Cobros, 390, null, Guid.NewGuid(), "Caja", Ahora);
        Assert.Throws<ExcepcionDeNegocio>(() => otro.Anular(turno, "Laura", Ahora));
    }
}
