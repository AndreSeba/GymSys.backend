using PosGym.Domain.Comun;

namespace PosGym.Domain.Entidades;

// Un periodo ya pagado (una línea de plan de un cobro válido). Sirve para rehacer las vigencias, por ejemplo al anular.
public sealed record PeriodoPagado(Guid? DisciplinaId, Guid? PlanId, string PlanNombre, Guid? HorarioId, string? HorarioTexto, DateOnly Desde, DateOnly Hasta)
{
    public PeriodoPagado(Guid? planId, string planNombre, DateOnly desde, DateOnly hasta) : this(null, planId, planNombre, null, null, desde, hasta) { }
}

public enum EstadoMembresia
{
    SinPlan,
    AlDia,
    PorVencer,
    Vencido,
}

public class Alumno : IPerteneceAGimnasio
{
    // Con cuántos días de anticipación se avisa que la membresía está por vencer.
    public const int DiasAvisoVencimiento = 5;

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid GimnasioId { get; set; }
    public string Nombre { get; private set; } = string.Empty;
    public string? Ci { get; private set; }
    public string? Telefono { get; private set; }
    public string? Email { get; private set; }
    public string? Notas { get; private set; }

    // Para facturar (fase 2) y para el listado de "pendientes de facturar" de la fase 1.
    public string? RazonSocial { get; private set; }
    public string? Nit { get; private set; }

    public bool Activo { get; private set; } = true;
    public DateTimeOffset CreadoEn { get; private set; }

    // Una vigencia por disciplina (Hipopresivos hasta el 10, Embarazo hasta el 25...). Los planes sin disciplina
    // comparten una vigencia "general".
    private readonly List<Membresia> _membresias = [];
    public IReadOnlyList<Membresia> Membresias => _membresias;

    // Resumen: la membresía que termina más tarde. Se guarda aquí para listar y filtrar rápido.
    public Guid? PlanActualId { get; private set; }
    public string? PlanActualNombre { get; private set; }
    public DateOnly? VigenteDesde { get; private set; }
    public DateOnly? VigenteHasta { get; private set; }

    // Cuántas membresías pagó en total. 0 = alumno nuevo (sirve para las promos de "solo nuevos").
    public int MembresiasPagadas { get; private set; }

    private Alumno() { }

    public static Alumno Crear(string nombre, string? ci, string? telefono, string? email, string? razonSocial, string? nit, string? notas, DateTimeOffset ahora)
    {
        var alumno = new Alumno { CreadoEn = ahora };
        alumno.Actualizar(nombre, ci, telefono, email, razonSocial, nit, notas);
        return alumno;
    }

    public void Actualizar(string nombre, string? ci, string? telefono, string? email, string? razonSocial, string? nit, string? notas)
    {
        Nombre = Texto.Requerido(nombre, "El nombre", 120);
        Ci = Texto.Opcional(ci, "El CI", 20);
        Telefono = Texto.Opcional(telefono, "El teléfono", 30);
        Email = Texto.Opcional(email, "El email", 120)?.ToLowerInvariant();
        RazonSocial = Texto.Opcional(razonSocial, "La razón social", 120);
        Nit = Texto.Opcional(nit, "El NIT", 20);
        Notas = Texto.Opcional(notas, "Las notas", 500);
    }

    public void CambiarEstado(bool activo) => Activo = activo;

    public bool EsNuevo => MembresiasPagadas == 0;

    public Membresia? MembresiaDe(Guid? disciplinaId) => _membresias.FirstOrDefault(m => m.DisciplinaId == disciplinaId);

    // Las disciplinas que sigue: sin las que dejó (por ejemplo, pasó de Embarazo a Postparto y luego a TRX).
    public IEnumerable<Membresia> MembresiasActivas() => _membresias.Where(m => m.DejadaEl is null);

    // "Dejó esta disciplina": su vigencia vencida deja de contar para el estado, los vencidos y los avisos. No se borra
    // nada: si vuelve a pagar esa disciplina, reaparece sola.
    public void DejarDisciplina(Guid? disciplinaId, DateOnly hoy)
    {
        var membresia = MembresiaDe(disciplinaId) ?? throw ExcepcionDeNegocio.NoEncontrado("esa disciplina en el alumno");
        if (membresia.DejadaEl is not null) return;
        if (membresia.VigenteHasta >= hoy)
            throw new ExcepcionDeNegocio($"{membresia.PlanNombre} sigue vigente hasta el {membresia.VigenteHasta:dd/MM/yyyy}. Solo se puede quitar una disciplina vencida.");
        membresia.Dejar(hoy);
        ActualizarResumen();
    }

    // Desde cuándo corre una membresía nueva de esa disciplina: si todavía está vigente, empieza al día siguiente
    // de su vencimiento (no pierde días por pagar antes); si no, empieza hoy.
    public DateOnly InicioDeNuevaMembresia(DateOnly hoy, Guid? disciplinaId = null)
        => MembresiaDe(disciplinaId)?.VigenteHasta is { } hasta && hasta >= hoy ? hasta.AddDays(1) : hoy;

    public (DateOnly Desde, DateOnly Hasta) AplicarMembresia(Plan plan, DateOnly hoy) => AplicarMembresia(plan, null, hoy);

    // Un periodo pagado de más de esto no se acepta (evita un año mal tecleado).
    public const int MaximoDiasVigenciaLibre = 800;

    // Hasta cuántos días atrás puede empezar un periodo puesto a mano (p. ej. siguió viniendo después de vencer).
    public const int MaximoDiasInicioAtras = 92;
    public const int MaximoDiasInicioAdelante = 92;

    // hastaLibre: la vigencia que se acordó con la persona (3 meses por un precio, 2 semanas, etc.) en vez de la del plan.
    // desdeManual: cuándo empieza el periodo, en vez del cálculo automático. Sirve para mantener el ciclo de quien
    // pagó tarde pero siguió viniendo (vencía el 15, paga el 20: el mes nuevo va del 16 al 15).
    public (DateOnly Desde, DateOnly Hasta) AplicarMembresia(Plan plan, Horario? horario, DateOnly hoy, DateOnly? hastaLibre = null, DateOnly? desdeManual = null)
    {
        if (!Activo) throw new ExcepcionDeNegocio($"{Nombre} está dado de baja. Reactívalo antes de cobrarle un plan.");
        if (horario is null && plan.Horarios.Count > 0) throw new ExcepcionDeNegocio($"Elige el horario de {plan.Nombre}.");
        if (horario is not null && plan.BuscarHorario(horario.Id) is null) throw new ExcepcionDeNegocio($"Ese horario no es del plan {plan.Nombre}.");

        var anterior = MembresiaDe(plan.DisciplinaId);
        var desde = desdeManual ?? InicioDeNuevaMembresia(hoy, plan.DisciplinaId);
        if (desdeManual is { } dm)
        {
            if (anterior is not null && dm <= anterior.VigenteHasta)
                throw new ExcepcionDeNegocio($"El periodo nuevo debe empezar después del {anterior.VigenteHasta:dd/MM/yyyy}, cuando termina el anterior.");
            if (dm.DayNumber < hoy.DayNumber - MaximoDiasInicioAtras) throw new ExcepcionDeNegocio("La fecha de inicio es demasiado antigua.");
            if (dm.DayNumber > hoy.DayNumber + MaximoDiasInicioAdelante) throw new ExcepcionDeNegocio("La fecha de inicio está demasiado adelante.");
        }
        var hasta = hastaLibre ?? plan.CalcularFin(desde);
        if (hastaLibre is not null)
        {
            if (hasta < desde) throw new ExcepcionDeNegocio($"La vigencia debe terminar el {desde:dd/MM/yyyy} o después (cuando empieza este periodo).");
            if (hasta.DayNumber - desde.DayNumber > MaximoDiasVigenciaLibre) throw new ExcepcionDeNegocio("La vigencia no puede pasar de unos 2 años.");
        }
        if (desdeManual is not null && hasta < hoy)
            throw new ExcepcionDeNegocio($"Empezando el {desde:dd/MM/yyyy}, ese periodo ya habría vencido el {hasta:dd/MM/yyyy}.");

        var membresia = MembresiaDe(plan.DisciplinaId);
        if (membresia is null)
        {
            membresia = new Membresia(this, plan.DisciplinaId);
            _membresias.Add(membresia);
        }
        // Si renueva sin cortar (todavía vigente, o el periodo nuevo empieza justo al día siguiente), se mantiene
        // la fecha original de inicio del periodo continuo.
        var sinCorte = anterior is not null && (membresia.VigenteHasta >= hoy || desde == membresia.VigenteHasta.AddDays(1));
        var inicio = sinCorte ? membresia.VigenteDesde : desde;
        membresia.Asignar(plan.Id, plan.Nombre, horario?.Id, horario?.Texto, inicio, hasta);

        MembresiasPagadas++;
        ActualizarResumen();
        return (desde, hasta);
    }

    // Una vigencia que viene del registro anterior (el Excel). Cuenta como un periodo pagado de esa disciplina:
    // si ya tenía una vigencia que llega más lejos, esa no se pisa.
    public PeriodoImportado ImportarMembresia(Plan plan, Horario? horario, DateOnly desde, DateOnly hasta, DateTimeOffset ahora)
    {
        var periodo = PeriodoImportado.Crear(this, plan, horario, desde, hasta, ahora);
        var membresia = MembresiaDe(plan.DisciplinaId);
        if (membresia is null)
        {
            membresia = new Membresia(this, plan.DisciplinaId);
            _membresias.Add(membresia);
            membresia.Asignar(plan.Id, plan.Nombre, horario?.Id, horario?.Texto, desde, hasta);
        }
        else if (hasta > membresia.VigenteHasta)
        {
            // Si empalma con lo que ya tenía, se mantiene el inicio del tramo continuo.
            var inicio = desde <= membresia.VigenteHasta.AddDays(1) ? membresia.VigenteDesde : desde;
            membresia.Asignar(plan.Id, plan.Nombre, horario?.Id, horario?.Texto, inicio, hasta);
        }
        MembresiasPagadas++;
        ActualizarResumen();
        return periodo;
    }

    // Rehace las vigencias a partir de los periodos pagados que siguen valiendo (por ejemplo, después de anular un cobro).
    // Por cada disciplina: el plan y horario actuales son los del periodo que termina más tarde; el inicio es el del tramo
    // continuo que llega hasta él.
    public void RecalcularMembresia(IReadOnlyCollection<PeriodoPagado> periodos)
    {
        MembresiasPagadas = periodos.Count;
        var porDisciplina = periodos.GroupBy(p => p.DisciplinaId ?? Guid.Empty).ToDictionary(g => g.Key, g => g.ToList());

        _membresias.RemoveAll(m => !porDisciplina.ContainsKey(m.DisciplinaId ?? Guid.Empty));
        foreach (var grupo in porDisciplina.Values)
        {
            var ordenados = grupo.OrderBy(p => p.Desde).ThenBy(p => p.Hasta).ToList();
            var ultimo = ordenados.MaxBy(p => p.Hasta)!;
            var inicio = ultimo.Desde;
            // Retrocede mientras el periodo anterior empalme (termina el día anterior al inicio, o después).
            foreach (var p in ordenados.Where(p => p != ultimo).OrderByDescending(p => p.Hasta))
            {
                if (p.Hasta >= inicio.AddDays(-1) && p.Desde < inicio) inicio = p.Desde;
            }

            var membresia = MembresiaDe(ultimo.DisciplinaId);
            if (membresia is null)
            {
                membresia = new Membresia(this, ultimo.DisciplinaId);
                _membresias.Add(membresia);
            }
            // Si la había dejado y no hay un periodo posterior a eso, sigue dejada.
            var sigueDejada = membresia.DejadaEl is { } dejada && ultimo.Hasta < dejada;
            membresia.Asignar(ultimo.PlanId, ultimo.PlanNombre, ultimo.HorarioId, ultimo.HorarioTexto, inicio, ultimo.Hasta, sigueDejada);
        }
        ActualizarResumen();
    }

    private void ActualizarResumen()
    {
        var ultima = MembresiasActivas().MaxBy(m => m.VigenteHasta);
        PlanActualId = ultima?.PlanId;
        PlanActualNombre = ultima?.PlanNombre;
        VigenteDesde = ultima?.VigenteDesde;
        VigenteHasta = ultima?.VigenteHasta;
    }

    // La que se muestra primero: entre las vigentes, la que vence antes (la próxima a pagar); si todas vencieron, la última.
    public Membresia? MembresiaPrincipal(DateOnly hoy)
        => MembresiasActivas().Where(m => m.VigenteHasta >= hoy).MinBy(m => m.VigenteHasta) ?? MembresiasActivas().MaxBy(m => m.VigenteHasta);

    public EstadoMembresia EstadoAl(DateOnly hoy) => Estado(MembresiaPrincipal(hoy)?.VigenteHasta ?? VigenteHasta, hoy);

    internal static EstadoMembresia Estado(DateOnly? vigenteHasta, DateOnly hoy)
    {
        if (vigenteHasta is not { } hasta) return EstadoMembresia.SinPlan;
        if (hasta < hoy) return EstadoMembresia.Vencido;
        return hasta.DayNumber - hoy.DayNumber <= DiasAvisoVencimiento ? EstadoMembresia.PorVencer : EstadoMembresia.AlDia;
    }
}

// La vigencia de un alumno en una disciplina: qué plan y horario tiene y hasta cuándo (la fecha de próximo pago).
public class Membresia : IPerteneceAGimnasio
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid GimnasioId { get; set; }
    public Guid AlumnoId { get; private set; }
    public Guid? DisciplinaId { get; private set; }
    public Guid? PlanId { get; private set; }
    public string PlanNombre { get; private set; } = string.Empty;
    public Guid? HorarioId { get; private set; }
    public string? HorarioTexto { get; private set; }
    public DateOnly VigenteDesde { get; private set; }
    public DateOnly VigenteHasta { get; private set; }
    // El día en que se marcó que dejó esta disciplina (null = la sigue).
    public DateOnly? DejadaEl { get; private set; }

    private Membresia() { }

    internal Membresia(Alumno alumno, Guid? disciplinaId)
    {
        GimnasioId = alumno.GimnasioId;
        AlumnoId = alumno.Id;
        DisciplinaId = disciplinaId;
    }

    internal void Dejar(DateOnly hoy) => DejadaEl = hoy;

    // Un periodo nuevo de esta disciplina la vuelve a activar (salvo al recalcular algo que ya estaba dejado).
    internal void Asignar(Guid? planId, string planNombre, Guid? horarioId, string? horarioTexto, DateOnly desde, DateOnly hasta, bool sigueDejada = false)
    {
        if (!sigueDejada) DejadaEl = null;
        PlanId = planId;
        PlanNombre = planNombre;
        HorarioId = horarioId;
        HorarioTexto = horarioTexto;
        VigenteDesde = desde;
        VigenteHasta = hasta;
    }

    public EstadoMembresia EstadoAl(DateOnly hoy) => Alumno.Estado(VigenteHasta, hoy);
}
