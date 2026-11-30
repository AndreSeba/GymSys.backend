using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;

namespace PosGym.UnitTests;

public class SucursalesTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 30, 10, 0, 0, TimeSpan.FromHours(-4));

    [Fact]
    public void Sucursal_SeCreaActivaYSinTickets()
    {
        var sucursal = Sucursal.Crear("  Equipetrol ", " Av. San Martín ", "", Ahora);
        Assert.Equal("Equipetrol", sucursal.Nombre);
        Assert.Equal("Av. San Martín", sucursal.Direccion);
        Assert.Null(sucursal.Telefono);
        Assert.True(sucursal.Activa);
        Assert.Equal(0, sucursal.UltimoNumeroCobro);
    }

    [Fact]
    public void Sucursal_ExigeNombreYLimitaLargo()
    {
        Assert.Throws<ExcepcionDeNegocio>(() => Sucursal.Crear("  ", null, null, Ahora));
        Assert.Throws<ExcepcionDeNegocio>(() => Sucursal.Crear(new string('x', 81), null, null, Ahora));
    }

    [Fact]
    public void Disciplina_CopiaConservaLosDatosYEsOtroRegistro()
    {
        var original = Disciplina.Crear("TRX", "Suspensión", 45, evitarChoques: false);
        original.CambiarEstado(false);

        var copia = original.Copiar();

        Assert.NotEqual(original.Id, copia.Id);
        Assert.Equal(("TRX", "Suspensión", 45, false, false), (copia.Nombre, copia.Descripcion, copia.DuracionClaseMinutos, copia.EvitarChoques, copia.Activa));
    }

    [Fact]
    public void Plan_CopiaApuntaALaDisciplinaCopiadaYTraeSusHorariosConIdsNuevos()
    {
        var original = Plan.Crear("Postparto", "3 clases", 480, 1, UnidadDuracion.Meses, Guid.NewGuid());
        original.DefinirHorarios(
        [
            ((Guid?)null, (IReadOnlyCollection<Sesion>)[new(DayOfWeek.Tuesday, new TimeOnly(9, 0)), new(DayOfWeek.Thursday, new TimeOnly(9, 0))]),
            ((Guid?)null, (IReadOnlyCollection<Sesion>)[new(DayOfWeek.Wednesday, new TimeOnly(17, 0))]),
        ]);
        var disciplinaCopiada = Guid.NewGuid();

        var copia = original.Copiar(disciplinaCopiada);

        Assert.NotEqual(original.Id, copia.Id);
        Assert.Equal(disciplinaCopiada, copia.DisciplinaId);
        Assert.Equal(480m, copia.Precio);
        Assert.Equal(original.Horarios.Select(h => h.Texto), copia.Horarios.Select(h => h.Texto));
        Assert.Empty(copia.Horarios.Select(h => h.Id).Intersect(original.Horarios.Select(h => h.Id)));
    }

    [Fact]
    public void Producto_CopiaArrancaConStockEnCeroPeroSigueControlandolo()
    {
        var original = Producto.Crear("Agua 600 ml", 5, "Bebidas");
        original.AjustarStock(true, 24);

        var copia = original.Copiar();

        Assert.NotEqual(original.Id, copia.Id);
        Assert.Equal(("Agua 600 ml", 5m, "Bebidas"), (copia.Nombre, copia.Precio, copia.Categoria));
        Assert.True(copia.ControlaStock);
        Assert.Equal(0, copia.Stock);
        Assert.True(copia.Agotado);
        Assert.Equal(24, original.Stock);
    }

    [Fact]
    public void Permisos_IncluyeSucursalesYSoloAdministracionLosTiene()
    {
        Assert.Contains(Permisos.SucursalesGestionar, Permisos.Todos);
        Assert.DoesNotContain(Permisos.SucursalesGestionar, Permisos.CajaPredeterminado);
        var roles = Rol.Predeterminados(Guid.NewGuid());
        Assert.True(roles.First(r => r.EsSistema).Tiene(Permisos.SucursalesGestionar));
        Assert.False(roles.First(r => !r.EsSistema).Tiene(Permisos.SucursalesGestionar));
    }
}
