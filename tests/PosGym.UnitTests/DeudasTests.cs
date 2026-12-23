using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;

namespace PosGym.UnitTests;

public class DeudasTests
{
    private static readonly DateTimeOffset Ahora = DateTimeOffset.UtcNow;
    private static readonly DateOnly Hoy = new(2026, 12, 20);
    private static Alumno Ana() => Alumno.Crear("Ana", null, null, null, null, null, null, Ahora);
    private static Plan Trx() => Plan.Crear("TRX", null, 450, 1, UnidadDuracion.Meses);

    private static Cobro DejarDeuda(TurnoCaja turno, Alumno alumno)
    {
        var (desde, hasta) = alumno.AplicarMembresia(Trx(), Hoy);
        return Cobro.Crear(1, turno, Guid.NewGuid(), "Caja", alumno, [CobroLinea.DePlan(Trx(), desde, hasta)], null, [], null, Ahora, dejarDeuda: true);
    }

    [Fact]
    public void Una_deuda_activa_el_plan_sin_traer_plata_a_la_caja()
    {
        var turno = TurnoCaja.Abrir(Guid.NewGuid(), "Caja", 0, Ahora);
        var alumno = Ana();
        var deuda = DejarDeuda(turno, alumno);

        Assert.True(deuda.DeudaPendiente);
        Assert.Equal(450, deuda.Saldo);
        Assert.Empty(deuda.Pagos);
        Assert.Equal(Hoy.AddMonths(1).AddDays(-1), alumno.VigenteHasta);
        var resumen = ResumenDeCobros.De([deuda]);
        Assert.Equal(0, resumen.Total);
        Assert.Equal(0, resumen.Cantidad);
    }

    [Fact]
    public void Una_deuda_no_lleva_productos_ni_pagos_ni_factura_y_necesita_alumno()
    {
        var turno = TurnoCaja.Abrir(Guid.NewGuid(), "Caja", 0, Ahora);
        var alumno = Ana();
        var plan = CobroLinea.DePlan(Trx(), Hoy, Hoy.AddMonths(1));
        Assert.Throws<ExcepcionDeNegocio>(() => Cobro.Crear(1, turno, Guid.NewGuid(), "Caja", alumno,
            [plan, CobroLinea.DeProducto(Producto.Crear("Agua", 5), 1)], null, [], null, Ahora, dejarDeuda: true));
        Assert.Throws<ExcepcionDeNegocio>(() => Cobro.Crear(1, turno, Guid.NewGuid(), "Caja", alumno,
            [CobroLinea.DePlan(Trx(), Hoy, Hoy.AddMonths(1))], null, [(MedioDePago.Efectivo, 450m)], null, Ahora, dejarDeuda: true));
        Assert.Throws<ExcepcionDeNegocio>(() => Cobro.Crear(1, turno, Guid.NewGuid(), "Caja", alumno,
            [CobroLinea.DePlan(Trx(), Hoy, Hoy.AddMonths(1))], null, [], new DatosFactura("Ana", "123"), Ahora, dejarDeuda: true));
        Assert.Throws<ExcepcionDeNegocio>(() => Cobro.Crear(1, turno, Guid.NewGuid(), "Caja", null,
            [CobroLinea.DeProducto(Producto.Crear("Agua", 5), 1)], null, [], null, Ahora, dejarDeuda: true));
    }

    [Fact]
    public void Pagar_la_deuda_entra_en_la_caja_del_dia_que_se_paga()
    {
        var turnoAyer = TurnoCaja.Abrir(Guid.NewGuid(), "Caja", 0, Ahora);
        var alumno = Ana();
        var deuda = DejarDeuda(turnoAyer, alumno);

        var turnoHoy = TurnoCaja.Abrir(Guid.NewGuid(), "Caja", 0, Ahora);
        var pago = Cobro.Crear(2, turnoHoy, Guid.NewGuid(), "Caja", alumno, [CobroLinea.DePagoDeDeuda(deuda)], null, [(MedioDePago.Qr, 450m)], null, Ahora);
        deuda.MarcarDeudaPagada(pago.Id, Ahora);

        Assert.False(deuda.DeudaPendiente);
        Assert.Equal(0, deuda.Saldo);
        Assert.Equal(TipoLinea.Deuda, pago.Lineas[0].Tipo);
        Assert.Equal(deuda.Id, pago.Lineas[0].DeudaCobroId);
        Assert.Equal(450, ResumenDeCobros.De([pago]).Qr);
        // Ya pagada no se vuelve a pagar.
        Assert.Throws<ExcepcionDeNegocio>(() => CobroLinea.DePagoDeDeuda(deuda));
    }

    [Fact]
    public void Una_deuda_pagada_no_se_anula_hasta_anular_el_pago_y_ahi_vuelve_a_quedar_pendiente()
    {
        var turno = TurnoCaja.Abrir(Guid.NewGuid(), "Caja", 0, Ahora);
        var alumno = Ana();
        var deuda = DejarDeuda(turno, alumno);
        var pago = Cobro.Crear(2, turno, Guid.NewGuid(), "Caja", alumno, [CobroLinea.DePagoDeDeuda(deuda)], null, [(MedioDePago.Efectivo, 450m)], null, Ahora);
        deuda.MarcarDeudaPagada(pago.Id, Ahora);

        Assert.False(deuda.SePuedeAnular(turno));
        Assert.Throws<ExcepcionDeNegocio>(() => deuda.Anular(turno, "error", "Laura", Ahora));

        pago.Anular(turno, "se equivocó", "Laura", Ahora);
        deuda.ReabrirDeuda();
        Assert.True(deuda.DeudaPendiente);
        Assert.Equal(450, deuda.Saldo);
    }

    [Fact]
    public void Una_deuda_sin_pagar_se_puede_anular_desde_otro_turno()
    {
        var turnoAnterior = TurnoCaja.Abrir(Guid.NewGuid(), "Caja", 0, Ahora);
        var deuda = DejarDeuda(turnoAnterior, Ana());
        var otroTurno = TurnoCaja.Abrir(Guid.NewGuid(), "Caja", 0, Ahora);

        Assert.True(deuda.SePuedeAnular(otroTurno));
        deuda.Anular(otroTurno, "no volvió", "Laura", Ahora);
        Assert.False(deuda.DeudaPendiente);
    }

    [Fact]
    public void Una_deuda_sin_pagar_se_borra_aun_con_la_caja_cerrada()
    {
        var deuda = DejarDeuda(TurnoCaja.Abrir(Guid.NewGuid(), "Caja", 0, Ahora), Ana());
        Assert.True(deuda.SePuedeAnular(null));
        deuda.Anular(null, "avisó y no vino", "Caja", Ahora);
        Assert.True(deuda.Anulado);
    }

    [Fact]
    public void La_fecha_de_pago_va_entre_hoy_y_tres_meses()
    {
        var deuda = DejarDeuda(TurnoCaja.Abrir(Guid.NewGuid(), "Caja", 0, Ahora), Ana());
        deuda.FijarFechaDePago(Hoy.AddDays(5), Hoy);
        Assert.Equal(Hoy.AddDays(5), deuda.PagaraEl);
        Assert.Throws<ExcepcionDeNegocio>(() => deuda.FijarFechaDePago(Hoy.AddDays(-1), Hoy));
        Assert.Throws<ExcepcionDeNegocio>(() => deuda.FijarFechaDePago(Hoy.AddDays(Cobro.MaximoDiasParaPagar + 1), Hoy));
    }
}
