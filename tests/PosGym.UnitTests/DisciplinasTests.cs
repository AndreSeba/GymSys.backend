using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;

namespace PosGym.UnitTests;

public class HorariosYDisciplinasTests
{
    private static readonly DateOnly Hoy = new(2026, 11, 27);

    private static List<Sesion> Clases(string dias, string hora)
    {
        var mapa = new Dictionary<char, DayOfWeek>
        {
            ['L'] = DayOfWeek.Monday, ['M'] = DayOfWeek.Tuesday, ['X'] = DayOfWeek.Wednesday, ['J'] = DayOfWeek.Thursday,
            ['V'] = DayOfWeek.Friday, ['S'] = DayOfWeek.Saturday, ['D'] = DayOfWeek.Sunday,
        };
        return dias.Select(c => new Sesion(mapa[c], TimeOnly.Parse(hora))).ToList();
    }

    private static Plan PlanCon(string nombre, Guid? disciplinaId, params List<Sesion>[] horarios)
    {
        var plan = Plan.Crear(nombre, null, 300, 1, UnidadDuracion.Meses, disciplinaId);
        plan.DefinirHorarios(horarios.Select(h => ((Guid?)null, (IReadOnlyCollection<Sesion>)h)).ToList());
        return plan;
    }

    [Fact]
    public void Horario_TextoJuntaLosDiasDeLaMismaHora()
    {
        var plan = PlanCon("Postparto", null,
            Clases("VXL", "7:00"),
            [.. Clases("XV", "17:00"), .. Clases("S", "9:00")]);
        Assert.Equal(["Lun, Mié y Vie 7:00", "Mié y Vie 17:00 · Sáb 9:00"], plan.Horarios.Select(h => h.Texto));
    }

    [Fact]
    public void Horario_RechazaVacioYRepetidos()
    {
        Assert.Throws<ExcepcionDeNegocio>(() => PlanCon("P", null, new List<Sesion>()));
        Assert.Throws<ExcepcionDeNegocio>(() => PlanCon("P", null, [.. Clases("L", "7:00"), .. Clases("L", "7:00")]));
        Assert.Throws<ExcepcionDeNegocio>(() => PlanCon("P", null, Clases("LXV", "7:00"), Clases("VXL", "7:00")));
    }

    [Fact]
    public void DefinirHorarios_ConservaLosQueTraenIdYQuitaLosQueFaltan()
    {
        var plan = PlanCon("Hipo", null, Clases("LXV", "7:00"), Clases("LXV", "9:00"));
        var primero = plan.Horarios[0];
        plan.DefinirHorarios([(primero.Id, Clases("LXV", "7:30")), (null, Clases("MJ", "11:00"))]);
        Assert.Equal(2, plan.Horarios.Count);
        Assert.Same(primero, plan.BuscarHorario(primero.Id));
        Assert.Equal("Lun, Mié y Vie 7:30", primero.Texto);
        Assert.DoesNotContain(plan.Horarios, h => h.Texto.Contains("9:00"));
    }

    [Fact]
    public void Choque_ClasesQueSeCruzanEnLaMismaDisciplina()
    {
        var hipo = Disciplina.Crear("Hipopresivos", null, 60, evitarChoques: true);
        var a = PlanCon("3 por semana", hipo.Id, Clases("LXV", "7:00"), Clases("LXV", "9:00"));
        var b = PlanCon("2 por semana", hipo.Id, Clases("XV", "9:30"));
        Assert.Null(hipo.BuscarChoque(a.Horarios.Select(h => (a.Nombre, h))));

        var choque = hipo.BuscarChoque(a.Horarios.Select(h => (a.Nombre, h)).Concat(b.Horarios.Select(h => (b.Nombre, h))));
        Assert.NotNull(choque);
        Assert.Contains("miércoles", choque);

        // Con la regla apagada (por ejemplo, dos salas) se permite.
        hipo.Actualizar("Hipopresivos", null, 60, evitarChoques: false);
        Assert.Null(hipo.BuscarChoque(a.Horarios.Select(h => (a.Nombre, h)).Concat(b.Horarios.Select(h => (b.Nombre, h)))));
    }

    [Fact]
    public void Choque_LaMismaClaseEnDosGruposNoEsChoque()
    {
        // Afiche de Postparto: el sábado 9:00 está en dos grupos. Clases seguidas de una hora tampoco chocan.
        var postparto = Disciplina.Crear("Postparto", null, 60, evitarChoques: true);
        var plan = PlanCon("Postparto", postparto.Id, Clases("MJS", "9:00"), Clases("MJV", "10:00"), [.. Clases("XV", "17:00"), .. Clases("S", "9:00")]);
        Assert.Null(postparto.BuscarChoque(plan.Horarios.Select(h => (plan.Nombre, h))));

        // Si la clase dura 90 minutos, martes 9:00 y 10:00 sí se cruzan.
        postparto.Actualizar("Postparto", null, 90, evitarChoques: true);
        Assert.NotNull(postparto.BuscarChoque(plan.Horarios.Select(h => (plan.Nombre, h))));
    }

    [Fact]
    public void Membresia_CadaDisciplinaTieneSuPropiaVigencia()
    {
        var hipo = Guid.NewGuid();
        var embarazo = Guid.NewGuid();
        var alumno = Alumno.Crear("Ana", null, null, null, null, null, null, DateTimeOffset.UtcNow);
        var planHipo = PlanCon("Hipo", hipo, Clases("LXV", "7:00"));
        var planEmb = PlanCon("Embarazo", embarazo, Clases("LXV", "8:00"), Clases("LMJ", "17:00"));

        alumno.AplicarMembresia(planHipo, planHipo.Horarios[0], Hoy);
        var (desde, hasta) = alumno.AplicarMembresia(planEmb, planEmb.Horarios[1], Hoy.AddDays(10));

        // Embarazo empieza el día que paga, no cuando vence Hipopresivos.
        Assert.Equal(Hoy.AddDays(10), desde);
        Assert.Equal(2, alumno.Membresias.Count);
        Assert.Equal("Lun, Mar y Jue 17:00", alumno.MembresiaDe(embarazo)!.HorarioTexto);
        Assert.Equal(new DateOnly(2026, 12, 26), alumno.MembresiaDe(hipo)!.VigenteHasta);
        // Resumen: la que termina más tarde. Principal: la próxima a vencer.
        Assert.Equal(hasta, alumno.VigenteHasta);
        Assert.Equal("Hipo", alumno.MembresiaPrincipal(Hoy)!.PlanNombre);

        // Renovar Hipopresivos antes de que venza: sigue desde su propio vencimiento.
        var (desde2, _) = alumno.AplicarMembresia(planHipo, planHipo.Horarios[0], Hoy.AddDays(20));
        Assert.Equal(new DateOnly(2026, 12, 27), desde2);
        Assert.Equal(Hoy, alumno.MembresiaDe(hipo)!.VigenteDesde);
    }

    [Fact]
    public void Membresia_PorVencerSiAlgunaDisciplinaVencePronto()
    {
        var alumno = Alumno.Crear("Ana", null, null, null, null, null, null, DateTimeOffset.UtcNow);
        var a = PlanCon("A", Guid.NewGuid());
        var b = PlanCon("B", Guid.NewGuid());
        alumno.AplicarMembresia(a, Hoy.AddDays(-28)); // vence en 2 días
        alumno.AplicarMembresia(b, Hoy);              // vence en un mes
        Assert.Equal(EstadoMembresia.PorVencer, alumno.EstadoAl(Hoy));
        Assert.Equal("A", alumno.MembresiaPrincipal(Hoy)!.PlanNombre);
    }

    [Fact]
    public void Membresia_PlanConVariosHorariosExigeElegirUno()
    {
        var alumno = Alumno.Crear("Ana", null, null, null, null, null, null, DateTimeOffset.UtcNow);
        var plan = PlanCon("Embarazo", Guid.NewGuid(), Clases("LXV", "8:00"), Clases("LXV", "9:00"));
        var otro = PlanCon("Otro", Guid.NewGuid(), Clases("S", "8:00"));
        Assert.Throws<ExcepcionDeNegocio>(() => alumno.AplicarMembresia(plan, null, Hoy));
        Assert.Throws<ExcepcionDeNegocio>(() => alumno.AplicarMembresia(plan, otro.Horarios[0], Hoy));
    }

    [Fact]
    public void Recalcular_RehaceCadaDisciplinaYQuitaLasQueYaNoTienenPagos()
    {
        var hipo = Guid.NewGuid();
        var embarazo = Guid.NewGuid();
        var alumno = Alumno.Crear("Ana", null, null, null, null, null, null, DateTimeOffset.UtcNow);
        alumno.AplicarMembresia(PlanCon("Hipo", hipo), Hoy);
        alumno.AplicarMembresia(PlanCon("Embarazo", embarazo), Hoy);

        // Se anuló el pago de Embarazo: solo queda Hipopresivos, con dos periodos seguidos.
        alumno.RecalcularMembresia([
            new PeriodoPagado(hipo, null, "Hipo", null, "Lun, Mié y Vie 7:00", Hoy.AddDays(-30), Hoy.AddDays(-1)),
            new PeriodoPagado(hipo, null, "Hipo", null, "Lun, Mié y Vie 7:00", Hoy, Hoy.AddDays(29)),
        ]);
        var unica = Assert.Single(alumno.Membresias);
        Assert.Equal(hipo, unica.DisciplinaId);
        Assert.Equal(Hoy.AddDays(-30), unica.VigenteDesde);
        Assert.Equal("Lun, Mié y Vie 7:00", unica.HorarioTexto);
        Assert.Equal(2, alumno.MembresiasPagadas);
    }

    [Fact]
    public void Membresia_PagoTardeQueSiguioViniendo_MantieneElCiclo()
    {
        // Vencía el 15/12 y paga el 20/12. Si siguió viniendo, el mes nuevo va del 16/12 al 15/01.
        var alumno = Alumno.Crear("Ana", null, null, null, null, null, null, DateTimeOffset.UtcNow);
        var plan = PlanCon("Mes completo", null, Clases("LXV", "7:00"));
        alumno.AplicarMembresia(plan, plan.Horarios[0], new DateOnly(2026, 11, 16));
        Assert.Equal(new DateOnly(2026, 12, 15), alumno.MembresiaDe(null)!.VigenteHasta);

        var pago = new DateOnly(2026, 12, 20);
        var (desde, hasta) = alumno.AplicarMembresia(plan, plan.Horarios[0], pago, desdeManual: new DateOnly(2026, 12, 16));
        Assert.Equal(new DateOnly(2026, 12, 16), desde);
        Assert.Equal(new DateOnly(2027, 1, 15), hasta);
        // Sin corte: el periodo continuo sigue contando desde el inicio original.
        Assert.Equal(new DateOnly(2026, 11, 16), alumno.MembresiaDe(null)!.VigenteDesde);
    }

    [Fact]
    public void Membresia_PagoTardeSinFechaManual_EmpiezaElDiaQuePaga()
    {
        var alumno = Alumno.Crear("Ana", null, null, null, null, null, null, DateTimeOffset.UtcNow);
        var plan = PlanCon("Mes completo", null, Clases("LXV", "7:00"));
        alumno.AplicarMembresia(plan, plan.Horarios[0], new DateOnly(2026, 11, 16));
        var (desde, hasta) = alumno.AplicarMembresia(plan, plan.Horarios[0], new DateOnly(2026, 12, 20));
        Assert.Equal(new DateOnly(2026, 12, 20), desde);
        Assert.Equal(new DateOnly(2027, 1, 19), hasta);
        Assert.Equal(new DateOnly(2026, 12, 20), alumno.MembresiaDe(null)!.VigenteDesde);
    }

    [Fact]
    public void Membresia_FechaManual_NoPisaElPeriodoAnteriorNiQuedaVencida()
    {
        var alumno = Alumno.Crear("Ana", null, null, null, null, null, null, DateTimeOffset.UtcNow);
        var plan = PlanCon("Mes completo", null, Clases("LXV", "7:00"));
        alumno.AplicarMembresia(plan, plan.Horarios[0], new DateOnly(2026, 11, 16));
        var pago = new DateOnly(2026, 12, 20);
        // Empieza dentro del periodo ya pagado.
        Assert.Throws<ExcepcionDeNegocio>(() => alumno.AplicarMembresia(plan, plan.Horarios[0], pago, desdeManual: new DateOnly(2026, 12, 10)));
        // Un periodo que ya habría terminado antes de hoy.
        Assert.Throws<ExcepcionDeNegocio>(() => alumno.AplicarMembresia(plan, plan.Horarios[0], new DateOnly(2027, 2, 20), desdeManual: new DateOnly(2026, 12, 16)));
    }

    [Fact]
    public void LineaDePlan_LaNotaQuedaEnLaDescripcion()
    {
        var plan = PlanCon("Mes completo", null, Clases("LXV", "7:00"));
        var linea = CobroLinea.DePlanLibre(plan, plan.Horarios[0], Hoy, Hoy.AddDays(13), 190, "  pagó medio mes ");
        Assert.Equal("Mes completo · pagó medio mes", linea.Descripcion);
        Assert.Equal("Mes completo", CobroLinea.DePlan(plan, plan.Horarios[0], Hoy, Hoy.AddDays(29), "  ").Descripcion);
    }
}
