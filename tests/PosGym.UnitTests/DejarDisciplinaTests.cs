using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;

namespace PosGym.UnitTests;

// Una alumna que pasó de Postparto a TRX: el Postparto vencido se puede marcar como "dejado" para que no siga
// apareciendo como vencido ni avisando.
public class DejarDisciplinaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 22, 10, 0, 0, TimeSpan.FromHours(-4));
    private static readonly DateOnly Hoy = new(2026, 12, 22);
    private static readonly Guid Postparto = Guid.NewGuid();
    private static readonly Guid Trx = Guid.NewGuid();

    private static Plan PlanDe(Guid disciplina, string nombre) => Plan.Crear(nombre, null, 450, 1, UnidadDuracion.Meses, disciplina);

    private static Alumno Vivian()
    {
        var a = Alumno.Crear("Vivian", null, null, null, null, null, null, Ahora);
        a.ImportarMembresia(PlanDe(Postparto, "Postparto"), null, new(2026, 6, 12), new(2026, 7, 11), Ahora);
        a.ImportarMembresia(PlanDe(Trx, "TRX Normal"), null, new(2026, 12, 20), new(2027, 1, 19), Ahora);
        return a;
    }

    [Fact]
    public void Dejar_una_disciplina_vencida_la_saca_del_estado()
    {
        var a = Vivian();
        a.DejarDisciplina(Postparto, Hoy);
        Assert.Single(a.MembresiasActivas());
        Assert.Equal(new DateOnly(2027, 1, 19), a.VigenteHasta);
        Assert.Equal("TRX Normal", a.MembresiaPrincipal(Hoy)!.PlanNombre);
    }

    [Fact]
    public void No_se_puede_dejar_una_disciplina_vigente()
    {
        var a = Vivian();
        Assert.Throws<ExcepcionDeNegocio>(() => a.DejarDisciplina(Trx, Hoy));
    }

    [Fact]
    public void Si_deja_todas_queda_sin_plan()
    {
        var a = Alumno.Crear("Carla", null, null, null, null, null, null, Ahora);
        a.ImportarMembresia(PlanDe(Postparto, "Postparto"), null, new(2026, 10, 13), new(2026, 11, 12), Ahora);
        a.DejarDisciplina(Postparto, Hoy);
        Assert.Null(a.VigenteHasta);
        Assert.Equal(EstadoMembresia.SinPlan, a.EstadoAl(Hoy));
    }

    [Fact]
    public void Si_vuelve_a_pagar_esa_disciplina_reaparece()
    {
        var a = Vivian();
        a.DejarDisciplina(Postparto, Hoy);
        a.AplicarMembresia(PlanDe(Postparto, "Postparto"), null, Hoy);
        Assert.Equal(2, a.MembresiasActivas().Count());
    }

    [Fact]
    public void Recalcular_con_los_mismos_periodos_no_la_reactiva()
    {
        var a = Vivian();
        a.DejarDisciplina(Postparto, Hoy);
        a.RecalcularMembresia([
            new PeriodoPagado(Postparto, null, "Postparto", null, null, new(2026, 6, 12), new(2026, 7, 11)),
            new PeriodoPagado(Trx, null, "TRX Normal", null, null, new(2026, 12, 20), new(2027, 1, 19)),
        ]);
        Assert.Single(a.MembresiasActivas());
    }
}
