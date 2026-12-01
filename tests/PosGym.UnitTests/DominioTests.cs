using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;

namespace PosGym.UnitTests;

public class PlanTests
{
    [Theory]
    [InlineData(1, UnidadDuracion.Meses, "2026-01-15", "2026-02-14")]
    [InlineData(3, UnidadDuracion.Meses, "2026-01-31", "2026-04-29")]
    [InlineData(21, UnidadDuracion.Dias, "2026-03-01", "2026-03-21")]
    [InlineData(1, UnidadDuracion.Dias, "2026-03-01", "2026-03-01")]
    public void CalcularFin_IncluyeElUltimoDia(int cantidad, UnidadDuracion unidad, string inicio, string finEsperado)
    {
        var plan = Plan.Crear("Plan", null, 100, cantidad, unidad);
        Assert.Equal(DateOnly.Parse(finEsperado), plan.CalcularFin(DateOnly.Parse(inicio)));
    }

    [Fact]
    public void Crear_RechazaPrecioCero()
        => Assert.Throws<ExcepcionDeNegocio>(() => Plan.Crear("Plan", null, 0, 1, UnidadDuracion.Meses));

    [Fact]
    public void SinDuracion_NoPideCantidad_NoCalculaVigencia_YSeCopia()
    {
        var plan = Plan.Crear("Clase suelta", null, 40, 0, UnidadDuracion.SinDuracion);
        Assert.False(plan.TieneDuracion);
        Assert.Equal("Sin duración", plan.DuracionTexto);
        Assert.Throws<ExcepcionDeNegocio>(() => plan.CalcularFin(new DateOnly(2026, 11, 30)));
        var copia = plan.Copiar(null);
        Assert.False(copia.TieneDuracion);
    }

    [Fact]
    public void ConDuracion_SigueExigiendoCantidadMayorACero()
        => Assert.Throws<ExcepcionDeNegocio>(() => Plan.Crear("Mensual", null, 300, 0, UnidadDuracion.Meses));
}

public class AlumnoTests
{
    private static readonly DateOnly Hoy = new(2026, 11, 27);
    private static Alumno NuevoAlumno() => Alumno.Crear("Ana", null, null, null, null, null, null, DateTimeOffset.UtcNow);
    private static Plan Mensual() => Plan.Crear("TRX", null, 300, 1, UnidadDuracion.Meses);

    [Fact]
    public void SinPlan_EmpiezaHoyYDejaDeSerNuevo()
    {
        var alumno = NuevoAlumno();
        Assert.True(alumno.EsNuevo);
        var (desde, hasta) = alumno.AplicarMembresia(Mensual(), Hoy);
        Assert.Equal(Hoy, desde);
        Assert.Equal(new DateOnly(2026, 12, 26), hasta);
        Assert.False(alumno.EsNuevo);
    }

    [Fact]
    public void RenovarAntesDeVencer_NoPierdeDias()
    {
        var alumno = NuevoAlumno();
        alumno.AplicarMembresia(Mensual(), Hoy.AddDays(-25)); // vence en 4 días
        var vencia = alumno.VigenteHasta!.Value;
        var (desde, _) = alumno.AplicarMembresia(Mensual(), Hoy);
        Assert.Equal(vencia.AddDays(1), desde);
    }

    [Fact]
    public void VigenciaLibre_EmpiezaDondeTerminaLaActual_YTerminaEnLaFechaAcordada()
    {
        var alumno = NuevoAlumno();
        alumno.AplicarMembresia(Mensual(), Hoy.AddDays(-25)); // vence en 4 días
        var vencia = alumno.VigenteHasta!.Value;
        var hastaAcordado = Hoy.AddMonths(3);
        var (desde, hasta) = alumno.AplicarMembresia(Mensual(), null, Hoy, hastaAcordado);
        Assert.Equal(vencia.AddDays(1), desde);
        Assert.Equal(hastaAcordado, hasta);
        Assert.Equal(hastaAcordado, alumno.VigenteHasta);
    }

    [Fact]
    public void VigenciaLibre_RechazaFechaAnteriorAlInicio_OMuyLejana()
    {
        var alumno = NuevoAlumno();
        Assert.Throws<ExcepcionDeNegocio>(() => alumno.AplicarMembresia(Mensual(), null, Hoy, Hoy.AddDays(-1)));
        Assert.Throws<ExcepcionDeNegocio>(() => alumno.AplicarMembresia(Mensual(), null, Hoy, Hoy.AddYears(5)));
    }

    [Fact]
    public void PlanLibre_CobraElMontoAcordado_ConSuVigencia()
    {
        var plan = Mensual();
        var linea = CobroLinea.DePlanLibre(plan, null, Hoy, Hoy.AddMonths(3), 1100);
        Assert.Equal(1100, linea.Subtotal);
        Assert.Equal(Hoy.AddMonths(3), linea.VigenciaHasta);
        Assert.Throws<ExcepcionDeNegocio>(() => CobroLinea.DePlanLibre(plan, null, Hoy, Hoy.AddMonths(3), 0));
    }

    [Fact]
    public void RenovarVencido_EmpiezaHoy()
    {
        var alumno = NuevoAlumno();
        alumno.AplicarMembresia(Mensual(), Hoy.AddDays(-60));
        var (desde, _) = alumno.AplicarMembresia(Mensual(), Hoy);
        Assert.Equal(Hoy, desde);
    }

    [Fact]
    public void Estados()
    {
        var alumno = NuevoAlumno();
        Assert.Equal(EstadoMembresia.SinPlan, alumno.EstadoAl(Hoy));
        alumno.AplicarMembresia(Mensual(), Hoy);
        Assert.Equal(EstadoMembresia.AlDia, alumno.EstadoAl(Hoy));
        Assert.Equal(EstadoMembresia.PorVencer, alumno.EstadoAl(alumno.VigenteHasta!.Value.AddDays(-2)));
        Assert.Equal(EstadoMembresia.PorVencer, alumno.EstadoAl(alumno.VigenteHasta!.Value));
        Assert.Equal(EstadoMembresia.Vencido, alumno.EstadoAl(alumno.VigenteHasta!.Value.AddDays(1)));
    }

    [Fact]
    public void DadoDeBaja_NoSeLeCobraPlan()
    {
        var alumno = NuevoAlumno();
        alumno.CambiarEstado(false);
        Assert.Throws<ExcepcionDeNegocio>(() => alumno.AplicarMembresia(Mensual(), Hoy));
    }
}

public class CobroTests
{
    private static readonly DateTimeOffset Ahora = DateTimeOffset.UtcNow;
    private static TurnoCaja TurnoAbierto() => TurnoCaja.Abrir(Guid.NewGuid(), "Caja", 100, Ahora);
    private static Producto Agua() => Producto.Crear("Agua", 5);

    private static Cobro Cobrar(TurnoCaja turno, IReadOnlyCollection<CobroLinea> lineas, Descuento? descuento, params (MedioDePago, decimal)[] pagos)
        => Cobro.Crear(1, turno, Guid.NewGuid(), "Caja", null, lineas, descuento, pagos, null, Ahora);

    [Fact]
    public void PlanSinDuracion_SeCobraSinAlumno_YNoTieneVigencia()
    {
        var plan = Plan.Crear("Clase suelta", null, 40, 0, UnidadDuracion.SinDuracion);
        var linea = CobroLinea.DePlanSinVigencia(plan, null);
        var cobro = Cobrar(TurnoAbierto(), [linea], null, (MedioDePago.Efectivo, 40));
        Assert.Equal(40, cobro.Total);
        Assert.Null(linea.VigenciaDesde);
        Assert.Null(linea.VigenciaHasta);
    }

    [Fact]
    public void PlanPorClases_CobraClasesPorMontoLibre_SinVigencia()
    {
        var plan = Plan.Crear("Embarazo", null, 450, 1, UnidadDuracion.Meses);
        var linea = CobroLinea.DePlanPorClases(plan, null, 3, 55);
        var cobro = Cobrar(TurnoAbierto(), [linea], null, (MedioDePago.Efectivo, 165));
        Assert.Equal(165, cobro.Total);
        Assert.Equal(3, linea.Cantidad);
        Assert.Equal(55, linea.PrecioUnitario);
        Assert.Null(linea.VigenciaDesde);
    }

    [Theory]
    [InlineData(0, 50)]
    [InlineData(100, 50)]
    [InlineData(2, 0)]
    [InlineData(2, -5)]
    public void PlanPorClases_RechazaClasesOMontoInvalido(int clases, decimal monto)
    {
        var plan = Plan.Crear("Embarazo", null, 450, 1, UnidadDuracion.Meses);
        Assert.Throws<ExcepcionDeNegocio>(() => CobroLinea.DePlanPorClases(plan, null, clases, monto));
    }

    [Fact]
    public void DescuentoPorcentaje_YPagoMixto()
    {
        var lineas = new[] { CobroLinea.DeProducto(Producto.Crear("Batido", 25), 4) }; // 100
        var cobro = Cobrar(TurnoAbierto(), lineas, new Descuento(TipoDescuento.Porcentaje, 20, "Promo"),
            (MedioDePago.Qr, 50), (MedioDePago.Efectivo, 30));
        Assert.Equal(100, cobro.Subtotal);
        Assert.Equal(20, cobro.DescuentoMonto);
        Assert.Equal(80, cobro.Total);
        Assert.Equal(2, cobro.Pagos.Count);
    }

    [Fact]
    public void PagosQueNoCuadran_SeRechazan()
        => Assert.Throws<ExcepcionDeNegocio>(() =>
            Cobrar(TurnoAbierto(), [CobroLinea.DeProducto(Agua(), 1)], null, (MedioDePago.Efectivo, 4)));

    [Fact]
    public void DescuentoMayorAlTotal_SeRechaza()
        => Assert.Throws<ExcepcionDeNegocio>(() =>
            Cobrar(TurnoAbierto(), [CobroLinea.DeProducto(Agua(), 1)], new Descuento(TipoDescuento.Monto, 6, null), (MedioDePago.Efectivo, 0)));

    [Fact]
    public void ConLaCajaCerrada_NoSeCobra()
    {
        var turno = TurnoAbierto();
        turno.Cerrar(new ResumenDeCobros(0, 0, 0, 0), 100, null, Guid.NewGuid(), "Caja", Ahora);
        var ex = Assert.Throws<ExcepcionDeNegocio>(() =>
            Cobrar(turno, [CobroLinea.DeProducto(Agua(), 1)], null, (MedioDePago.Efectivo, 5)));
        Assert.Equal(TipoError.Conflicto, ex.Tipo);
    }

    [Fact]
    public void PlanSinAlumno_SeRechaza()
    {
        var plan = Plan.Crear("TRX", null, 300, 1, UnidadDuracion.Meses);
        var linea = CobroLinea.DePlan(plan, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        Assert.Throws<ExcepcionDeNegocio>(() => Cobrar(TurnoAbierto(), [linea], null, (MedioDePago.Efectivo, 300)));
    }
}

public class AnulacionTests
{
    private static readonly DateTimeOffset Ahora = DateTimeOffset.UtcNow;

    private static (TurnoCaja Turno, Cobro Cobro) CobroDeAgua()
    {
        var turno = TurnoCaja.Abrir(Guid.NewGuid(), "Caja", 0, Ahora);
        var cobro = Cobro.Crear(1, turno, Guid.NewGuid(), "Caja", null, [CobroLinea.DeProducto(Producto.Crear("Agua", 5), 1)], null,
            [(MedioDePago.Efectivo, 5m)], null, Ahora);
        return (turno, cobro);
    }

    [Fact]
    public void ConLaCajaAbierta_SeAnula()
    {
        var (turno, cobro) = CobroDeAgua();
        cobro.Anular(turno, "Se equivocó de producto", "Laura", Ahora);
        Assert.True(cobro.Anulado);
        Assert.Equal("Laura", cobro.AnuladoPorNombre);
        Assert.Equal(0, ResumenDeCobros.De([cobro]).Cantidad); // ya no cuenta en la caja
    }

    [Fact]
    public void ConElTurnoCerrado_NoSeAnula()
    {
        var (turno, cobro) = CobroDeAgua();
        turno.Cerrar(ResumenDeCobros.De([cobro]), 5, null, Guid.NewGuid(), "Caja", Ahora);
        Assert.Throws<ExcepcionDeNegocio>(() => cobro.Anular(turno, "tarde", "Laura", Ahora));
        Assert.Throws<ExcepcionDeNegocio>(() => cobro.Anular(null, "tarde", "Laura", Ahora));
    }

    [Fact]
    public void SinMotivo_NoSeAnula()
    {
        var (turno, cobro) = CobroDeAgua();
        Assert.Throws<ExcepcionDeNegocio>(() => cobro.Anular(turno, "  ", "Laura", Ahora));
    }

    [Fact]
    public void NoSeAnulaDosVeces()
    {
        var (turno, cobro) = CobroDeAgua();
        cobro.Anular(turno, "error", "Laura", Ahora);
        Assert.Throws<ExcepcionDeNegocio>(() => cobro.Anular(turno, "error", "Laura", Ahora));
    }

    [Fact]
    public void DevolverStock_SoloSiSeControla()
    {
        var con = Producto.Crear("Agua", 5);
        con.AjustarStock(true, 2);
        con.DevolverStock(3);
        Assert.Equal(5, con.Stock);
        var sin = Producto.Crear("Batido", 25);
        sin.DevolverStock(3);
        Assert.Equal(0, sin.Stock);
    }
}

public class RecalcularMembresiaTests
{
    private static Alumno ConPlan()
    {
        var a = Alumno.Crear("Ana", null, null, null, null, null, null, DateTimeOffset.UtcNow);
        a.AplicarMembresia(Plan.Crear("TRX", null, 300, 1, UnidadDuracion.Meses), new DateOnly(2026, 11, 1));
        return a;
    }

    [Fact]
    public void SinPeriodos_QuedaSinPlanYNuevo()
    {
        var a = ConPlan();
        a.RecalcularMembresia([]);
        Assert.Equal(EstadoMembresia.SinPlan, a.EstadoAl(new DateOnly(2026, 11, 10)));
        Assert.True(a.EsNuevo);
    }

    [Fact]
    public void TomaElUltimoPeriodoYElInicioDelTramoContinuo()
    {
        var a = ConPlan();
        var plan = Guid.NewGuid();
        a.RecalcularMembresia([
            new PeriodoPagado(plan, "TRX", new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 30)),
            new PeriodoPagado(plan, "TRX", new DateOnly(2026, 10, 10), new DateOnly(2026, 11, 9)),
            new PeriodoPagado(plan, "TRX", new DateOnly(2026, 11, 10), new DateOnly(2026, 12, 9)),
        ]);
        Assert.Equal(new DateOnly(2026, 10, 10), a.VigenteDesde); // el corte de octubre separa el tramo
        Assert.Equal(new DateOnly(2026, 12, 9), a.VigenteHasta);
        Assert.Equal(3, a.MembresiasPagadas);
    }
}

public class ProductoTests
{
    [Fact]
    public void SinControlDeStock_SeVendeSinLimite()
    {
        var p = Producto.Crear("Batido", 25);
        p.DescontarStock(1000);
        Assert.False(p.Agotado);
    }

    [Fact]
    public void ConStock_DescuentaYAgota()
    {
        var p = Producto.Crear("Agua", 5, "Bebidas");
        p.AjustarStock(true, 2);
        p.DescontarStock(2);
        Assert.Equal(0, p.Stock);
        Assert.True(p.Agotado);
        var ex = Assert.Throws<ExcepcionDeNegocio>(() => p.DescontarStock(1));
        Assert.Equal(TipoError.Conflicto, ex.Tipo);
    }

    [Fact]
    public void NoVendeMasDeLoQueHay()
    {
        var p = Producto.Crear("Agua", 5);
        p.AjustarStock(true, 3);
        Assert.Throws<ExcepcionDeNegocio>(() => p.DescontarStock(4));
        Assert.Equal(3, p.Stock);
    }

    [Fact]
    public void Reponer_SumaYActivaElControl()
    {
        var p = Producto.Crear("Toalla", 40);
        p.ReponerStock(5);
        Assert.True(p.ControlaStock);
        Assert.Equal(5, p.Stock);
    }

    [Theory]
    [InlineData("data:text/html;base64,PGgxPg==")]
    [InlineData("https://ejemplo.com/foto.png")]
    public void Imagen_SoloAceptaImagenes(string dataUrl)
        => Assert.Throws<ExcepcionDeNegocio>(() => Producto.Crear("X", 1).CambiarImagen(dataUrl));

    [Fact]
    public void Imagen_RechazaArchivosGrandes()
    {
        var grande = "data:image/webp;base64," + new string('A', Producto.MaximoBytesImagen * 2);
        Assert.Throws<ExcepcionDeNegocio>(() => Producto.Crear("X", 1).CambiarImagen(grande));
    }
}

public class TurnoCajaTests
{
    [Fact]
    public void Cierre_CalculaEsperadoYDiferencia()
    {
        var turno = TurnoCaja.Abrir(Guid.NewGuid(), "Caja", 100, DateTimeOffset.UtcNow);
        turno.Cerrar(new ResumenDeCobros(Efectivo: 250, Qr: 300, Tarjeta: 0, Cantidad: 5), efectivoContado: 340, null, Guid.NewGuid(), "Caja", DateTimeOffset.UtcNow);
        Assert.Equal(350, turno.EfectivoEsperado);
        Assert.Equal(-10, turno.Diferencia);
        Assert.Equal(550, turno.Total);
        Assert.False(turno.EstaAbierto);
    }

    [Fact]
    public void NoSeCierraDosVeces()
    {
        var turno = TurnoCaja.Abrir(Guid.NewGuid(), "Caja", 0, DateTimeOffset.UtcNow);
        turno.Cerrar(new ResumenDeCobros(0, 0, 0, 0), 0, null, Guid.NewGuid(), "Caja", DateTimeOffset.UtcNow);
        Assert.Throws<ExcepcionDeNegocio>(() => turno.Cerrar(new ResumenDeCobros(0, 0, 0, 0), 0, null, Guid.NewGuid(), "Caja", DateTimeOffset.UtcNow));
    }
}

public class RolTests
{
    [Fact]
    public void Administracion_TieneTodoYNoSeEdita()
    {
        var gimnasioId = Guid.NewGuid();
        var roles = Rol.Predeterminados(gimnasioId);
        var admin = roles.Single(r => r.EsSistema);
        Assert.Equal(Permisos.Todos.Count, admin.Permisos.Count);
        Assert.Throws<ExcepcionDeNegocio>(() => admin.Actualizar("Otro", null, [Permisos.InicioVer]));
        var caja = roles.Single(r => !r.EsSistema);
        Assert.True(caja.Tiene(Permisos.CobrosCrear));
        Assert.False(caja.Tiene(Permisos.UsuariosGestionar));
        Assert.All(roles, r => Assert.Equal(gimnasioId, r.GimnasioId));
    }

    [Fact]
    public void Crear_ValidaPermisos()
    {
        Assert.Throws<ExcepcionDeNegocio>(() => Rol.Crear("X", null, ["no.existe"]));
        Assert.Throws<ExcepcionDeNegocio>(() => Rol.Crear("X", null, []));
        var rol = Rol.Crear("Ventas", null, [Permisos.VentasVer, Permisos.InicioVer, Permisos.VentasVer]);
        Assert.Equal([Permisos.InicioVer, Permisos.VentasVer], rol.Permisos); // sin repetidos, en el orden del catálogo
    }

    [Fact]
    public void Usuario_DeGimnasioYSuperAdmin()
    {
        var gimnasioId = Guid.NewGuid();
        var otroRol = Rol.Predeterminados(Guid.NewGuid()).First();
        var u = Usuario.CrearDeGimnasio(gimnasioId, Guid.NewGuid(), "Ana", "ana", "ana@x.com", "hash");
        Assert.False(u.EsSuperAdmin);
        Assert.Throws<ExcepcionDeNegocio>(() => u.AsignarRol(otroRol)); // rol de otro gimnasio
        var s = Usuario.CrearSuperAdmin("Soporte", "soporte", "s@x.com", "hash");
        Assert.True(s.EsSuperAdmin);
        Assert.Null(s.RolId);
    }
}

public class AparienciaTests
{
    [Theory]
    [InlineData("#e91e63", true)]
    [InlineData("#F5C400", true)]
    [InlineData("rojo", false)]
    [InlineData("#12345", false)]
    public void Color(string color, bool valido)
    {
        var g = Gimnasio.Crear("Gym", DateTimeOffset.UtcNow);
        if (valido)
        {
            g.ActualizarApariencia(null, color, TemaApariencia.Oscuro);
            Assert.Equal(color.ToUpperInvariant(), g.ColorMarca);
        }
        else Assert.Throws<ExcepcionDeNegocio>(() => g.ActualizarApariencia(null, color, TemaApariencia.Claro));
    }

    [Fact]
    public void Comprobante_SoloAnchos58u80()
    {
        var g = Gimnasio.Crear("Gym", DateTimeOffset.UtcNow);
        g.ActualizarComprobante("Encabezado", "Pie", 58, false);
        Assert.Equal(58, g.AnchoTicketMm);
        Assert.Throws<ExcepcionDeNegocio>(() => g.ActualizarComprobante(null, null, 70, true));
    }
}

public class TalleresYOfertasTests
{
    private static Plan PlanSinDuracion() => Plan.Crear("Taller", null, 100, 0, UnidadDuracion.SinDuracion);

    [Fact]
    public void Taller_ExigeSinDuracionYFechaDeInicio()
    {
        var plan = PlanSinDuracion();
        plan.DefinirTaller(true, new DateOnly(2027, 1, 10), null, "Sábado 15:00", 10);
        Assert.True(plan.EsTaller);
        Assert.Equal(10, plan.Cupo);
        Assert.Throws<ExcepcionDeNegocio>(() => PlanSinDuracion().DefinirTaller(true, null, null, null, null));
        Assert.Throws<ExcepcionDeNegocio>(() => Plan.Crear("Mensual", null, 100, 1, UnidadDuracion.Meses).DefinirTaller(true, new DateOnly(2027, 1, 10), null, null, null));
        Assert.Throws<ExcepcionDeNegocio>(() => PlanSinDuracion().DefinirTaller(true, new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 9), null, null));
        Assert.Throws<ExcepcionDeNegocio>(() => PlanSinDuracion().DefinirTaller(true, new DateOnly(2027, 1, 10), null, null, 0));
    }

    [Fact]
    public void Taller_AlDesmarcarlo_LimpiaSusDatos_YSeCopia()
    {
        var plan = PlanSinDuracion();
        plan.DefinirTaller(true, new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 12), "Tarde", 5);
        var copia = plan.Copiar(null);
        Assert.True(copia.EsTaller);
        Assert.Equal(5, copia.Cupo);
        plan.DefinirTaller(false, null, null, null, null);
        Assert.False(plan.EsTaller);
        Assert.Null(plan.FechaInicio);
        Assert.Null(plan.Cupo);
    }

    [Fact]
    public void Oferta_Vigencia_YPlanes()
    {
        var plan = Guid.NewGuid();
        var o = Oferta.Crear("Black Week", null, TipoDescuento.Porcentaje, 20, new DateOnly(2026, 11, 24), new DateOnly(2026, 11, 30), [plan]);
        Assert.True(o.VigenteEn(new DateOnly(2026, 11, 24)));
        Assert.True(o.VigenteEn(new DateOnly(2026, 11, 30)));
        Assert.False(o.VigenteEn(new DateOnly(2026, 12, 1)));
        Assert.True(o.AplicaA(plan));
        Assert.False(o.AplicaA(Guid.NewGuid()));
        o.CambiarEstado(false);
        Assert.False(o.VigenteEn(new DateOnly(2026, 11, 25)));
        Assert.True(Oferta.Crear("Todos", null, TipoDescuento.Monto, 5, null, null, null).AplicaA(Guid.NewGuid()));
    }

    [Theory]
    [InlineData(TipoDescuento.Porcentaje, 0)]
    [InlineData(TipoDescuento.Porcentaje, 101)]
    [InlineData(TipoDescuento.Monto, 0)]
    [InlineData(TipoDescuento.Monto, -3)]
    public void Oferta_RechazaValoresInvalidos(TipoDescuento tipo, decimal valor)
        => Assert.Throws<ExcepcionDeNegocio>(() => Oferta.Crear("X", null, tipo, valor, null, null, null));
}
