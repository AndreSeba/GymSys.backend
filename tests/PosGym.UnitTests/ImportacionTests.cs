using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;

namespace PosGym.UnitTests;

public class ImportacionTests
{
    private static readonly DateOnly Hoy = new(2026, 11, 28);
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);
    private static Alumno Nueva() => Alumno.Crear("Ana", null, null, null, null, null, null, Ahora);

    [Theory]
    [InlineData(1, UnidadDuracion.Meses, "2026-12-14", "2026-11-15")]
    [InlineData(3, UnidadDuracion.Meses, "2027-02-28", "2026-12-01")]
    [InlineData(21, UnidadDuracion.Dias, "2026-03-21", "2026-03-01")]
    public void CalcularInicio_EsElInversoDeCalcularFin(int cantidad, UnidadDuracion unidad, string fin, string inicioEsperado)
    {
        var plan = Plan.Crear("P", null, 100, cantidad, unidad);
        var inicio = plan.CalcularInicio(DateOnly.Parse(fin));
        Assert.Equal(DateOnly.Parse(inicioEsperado), inicio);
        Assert.Equal(DateOnly.Parse(fin), plan.CalcularFin(inicio));
    }

    [Fact]
    public void Importar_CreaLaVigenciaYNoEsAlumnaNueva()
    {
        var disciplina = Guid.NewGuid();
        var plan = Plan.Crear("Hipo", null, 300, 1, UnidadDuracion.Meses, disciplina);
        var alumna = Nueva();
        var periodo = alumna.ImportarMembresia(plan, null, Hoy.AddDays(-20), Hoy.AddDays(9), Ahora);

        Assert.False(alumna.EsNuevo);
        Assert.Equal(Hoy.AddDays(9), alumna.MembresiaDe(disciplina)!.VigenteHasta);
        Assert.Equal(disciplina, periodo.DisciplinaId);
        // Al pagar en el sistema, renueva desde lo importado.
        var (desde, _) = alumna.AplicarMembresia(plan, Hoy);
        Assert.Equal(Hoy.AddDays(10), desde);
    }

    [Fact]
    public void Importar_NoAchicaUnaVigenciaQueLlegaMasLejos()
    {
        var plan = Plan.Crear("TRX", null, 300, 1, UnidadDuracion.Meses);
        var alumna = Nueva();
        alumna.AplicarMembresia(plan, Hoy);
        var antes = alumna.VigenteHasta;
        alumna.ImportarMembresia(plan, null, Hoy.AddDays(-40), Hoy.AddDays(-10), Ahora);
        Assert.Equal(antes, alumna.VigenteHasta);
        Assert.Equal(2, alumna.MembresiasPagadas);
    }

    [Fact]
    public void Importar_RechazaFechasAlReves()
    {
        var plan = Plan.Crear("TRX", null, 300, 1, UnidadDuracion.Meses);
        Assert.Throws<ExcepcionDeNegocio>(() => Nueva().ImportarMembresia(plan, null, Hoy, Hoy.AddDays(-1), Ahora));
    }

    [Fact]
    public void Recalcular_ConLoImportadoMantieneLaVigencia()
    {
        var plan = Plan.Crear("TRX", null, 300, 1, UnidadDuracion.Meses);
        var alumna = Nueva();
        var importado = alumna.ImportarMembresia(plan, null, Hoy.AddDays(-20), Hoy.AddDays(9), Ahora);
        alumna.AplicarMembresia(plan, Hoy);
        // Se anula el pago hecho en el sistema: queda lo importado.
        alumna.RecalcularMembresia([importado.ComoPeriodo()]);
        Assert.Equal(Hoy.AddDays(9), alumna.VigenteHasta);
        Assert.Equal(Hoy.AddDays(-20), alumna.VigenteDesde);
    }
}
