using PosGym.Domain.Comun;

namespace PosGym.Domain.Entidades;

// Una vigencia que venía del Excel anterior al sistema (no tiene cobro). Se guarda aparte para que, si después se
// anula un cobro y se rehacen las vigencias, lo importado siga contando como un periodo pagado.
public class PeriodoImportado : IPerteneceAGimnasio
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid GimnasioId { get; set; }
    public Guid AlumnoId { get; private set; }
    public Guid? DisciplinaId { get; private set; }
    public Guid? PlanId { get; private set; }
    public string PlanNombre { get; private set; } = string.Empty;
    public Guid? HorarioId { get; private set; }
    public string? HorarioTexto { get; private set; }
    public DateOnly Desde { get; private set; }
    public DateOnly Hasta { get; private set; }
    public DateTimeOffset ImportadoEn { get; private set; }

    private PeriodoImportado() { }

    internal static PeriodoImportado Crear(Alumno alumno, Plan plan, Horario? horario, DateOnly desde, DateOnly hasta, DateTimeOffset ahora)
    {
        if (horario is not null && plan.BuscarHorario(horario.Id) is null) throw new ExcepcionDeNegocio($"Ese horario no es del plan {plan.Nombre}.");
        if (desde > hasta) throw new ExcepcionDeNegocio("La fecha de inicio es posterior al vencimiento.");
        if (hasta.DayNumber - desde.DayNumber > 800) throw new ExcepcionDeNegocio("El periodo importado es demasiado largo (más de dos años).");
        return new PeriodoImportado
        {
            GimnasioId = alumno.GimnasioId,
            AlumnoId = alumno.Id,
            DisciplinaId = plan.DisciplinaId,
            PlanId = plan.Id,
            PlanNombre = plan.Nombre,
            HorarioId = horario?.Id,
            HorarioTexto = horario?.Texto,
            Desde = desde,
            Hasta = hasta,
            ImportadoEn = ahora,
        };
    }

    public PeriodoPagado ComoPeriodo() => new(DisciplinaId, PlanId, PlanNombre, HorarioId, HorarioTexto, Desde, Hasta);
}
