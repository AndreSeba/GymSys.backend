using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;

namespace PosGym.Infrastructure.Persistencia;

// Datos de prueba realistas (solo desarrollo): ~45 alumnos con dos meses de historia, armados con las MISMAS reglas
// del dominio (AplicarMembresia, Cobro.Crear, TurnoCaja.Cerrar, DescontarStock), así todo cuadra: vigencias, totales,
// stock y cierres de caja. Semilla fija: cada vez que se regenera la base sale lo mismo.
internal sealed class GeneradorHistorial
{
    private const int DiasDeHistoria = 70;
    private static readonly TimeSpan HoraBolivia = TimeSpan.FromHours(-4);

    private readonly Random _azar = new(20261127);
    private readonly Guid _gimnasioId;
    private readonly Guid _sucursalId;
    private readonly Usuario _admin;
    private readonly Usuario _cajera;
    private readonly IReadOnlyDictionary<string, Plan> _planes;
    private readonly IReadOnlyList<Producto> _productos;
    private readonly DateOnly _hoy;
    private int _numero;
    private readonly HashSet<string> _cis = [];

    public List<Alumno> Alumnos { get; } = [];
    public List<TurnoCaja> Turnos { get; } = [];
    public List<Cobro> Cobros { get; } = [];
    public List<EgresoCaja> Egresos { get; } = [];
    public int UltimoNumero => _numero;

    public GeneradorHistorial(Guid gimnasioId, Guid sucursalId, Usuario admin, Usuario cajera, IReadOnlyDictionary<string, Plan> planes, IReadOnlyList<Producto> productos, DateOnly hoy)
    {
        _gimnasioId = gimnasioId;
        _sucursalId = sucursalId;
        _admin = admin;
        _cajera = cajera;
        _planes = planes;
        _productos = productos;
        _hoy = hoy;
    }

    private enum Habito { Puntual, SeAtrasa, Abandona, Nueva, SinPagar }

    private sealed record Pago(DateOnly Dia, int Minuto, Alumno Alumno, Plan Plan, Horario? Horario);

    // (nombre, plan habitual, hábito, notas)
    private static readonly (string Nombre, string Plan, Habito Habito, string? Notas)[] Personas =
    [
        ("María Fernanda Rojas", "TRX mensual", Habito.Puntual, null),
        ("Carla Justiniano", "Embarazo", Habito.Puntual, "Embarazo de 24 semanas. Control médico al día."),
        ("Daniela Suárez", "Postparto", Habito.Abandona, "Postparto (cesárea, 3 meses)."),
        ("Lucía Vaca Díez", "Hipopresivos 3 por semana", Habito.Puntual, null),
        ("Valeria Antelo", "TRX mensual", Habito.SeAtrasa, null),
        ("Sofía Cuéllar", "TRX adolescentes", Habito.Puntual, "15 años. Autorización firmada por la mamá."),
        ("Andrea Paz", "TRX mensual", Habito.Abandona, null),
        ("Gabriela Ribera", "TRX mensual", Habito.SinPagar, "Vino a una clase de prueba."),
        ("Paola Méndez", "Bungee workout", Habito.Puntual, null),
        ("Mariana Saucedo", "TRX mensual", Habito.Puntual, null),
        ("Camila Rivero", "Reto 21 días", Habito.Nueva, null),
        ("Natalia Espinoza", "Embarazo", Habito.Puntual, "Embarazo de 34 semanas."),
        ("Adriana Salvatierra", "Embarazo", Habito.SeAtrasa, "Embarazo de 18 semanas."),
        ("Luciana Arteaga", "Postparto", Habito.Puntual, "Diástasis de 2 cm."),
        ("Fernanda Peña", "Hipopresivos 2 por semana", Habito.Puntual, null),
        ("Rosario Gutiérrez", "Hipopresivos 2 por semana", Habito.SeAtrasa, null),
        ("Patricia Moreno", "Hipopresivos 3 por semana", Habito.Puntual, null),
        ("Verónica Céspedes", "Hipopresivos 3 por semana", Habito.Abandona, null),
        ("Claudia Montaño", "TRX trimestral", Habito.Puntual, null),
        ("Karen Barba", "TRX mensual", Habito.Puntual, null),
        ("Jimena Roca", "Bungee workout", Habito.SeAtrasa, null),
        ("Alejandra Durán", "TRX mensual", Habito.Nueva, null),
        ("Micaela Chávez", "TRX adolescentes", Habito.Puntual, "14 años."),
        ("Belén Añez", "TRX adolescentes", Habito.Abandona, "16 años."),
        ("Silvia Rojas", "Hipopresivos 3 por semana", Habito.Puntual, null),
        ("Ana Lucía Ortiz", "TRX mensual", Habito.SeAtrasa, null),
        ("Mónica Aguilera", "Hipopresivos 3 por semana", Habito.Puntual, null),
        ("Tatiana Vargas", "Reto 21 días", Habito.Nueva, null),
        ("Diana Soliz", "TRX mensual", Habito.Abandona, null),
        ("Lorena Chávez", "Postparto", Habito.Nueva, "Postparto (parto normal, 2 meses)."),
        ("Ximena Pinto", "TRX trimestral", Habito.Puntual, null),
        ("Carolina Justiniano", "TRX mensual", Habito.Puntual, null),
        ("Stephanie Melgar", "Bungee workout", Habito.Puntual, null),
        ("Melany Suárez", "TRX mensual", Habito.SinPagar, null),
        ("Brenda Hurtado", "Reto 21 días", Habito.Abandona, null),
        ("Lizeth Mercado", "TRX mensual", Habito.SeAtrasa, null),
        ("Noelia Flores", "Hipopresivos 2 por semana", Habito.Puntual, null),
        ("Wendy Callaú", "Embarazo", Habito.Nueva, "Embarazo de 12 semanas. Primer embarazo."),
        ("Gisela Terrazas", "TRX mensual", Habito.Puntual, null),
        ("Raquel Ibáñez", "Hipopresivos 3 por semana", Habito.SeAtrasa, null),
        ("Diego Vaca", "TRX adolescentes", Habito.Puntual, "13 años, hijo de Fernanda Peña."),
        ("Lía Montenegro", "TRX mensual", Habito.Nueva, null),
        ("Pamela Zeballos", "Hipopresivos 3 por semana", Habito.Abandona, null),
        ("Cecilia Banegas", "TRX mensual", Habito.Puntual, null),
        ("Isabel Roca", "TRX trimestral", Habito.SeAtrasa, null),
    ];

    // Algunas alumnas pagan dos disciplinas a la vez (cada una con su propia fecha de próximo pago).
    private static readonly (string Nombre, string Plan)[] SegundaDisciplina =
    [
        ("Lucía Vaca Díez", "TRX mensual"),
        ("Mariana Saucedo", "Hipopresivos 2 por semana"),
        ("Luciana Arteaga", "Hipopresivos 3 por semana"),
        ("Karen Barba", "Bungee workout"),
        ("Fernanda Peña", "TRX mensual"),
    ];

    public void Generar(DateTimeOffset ahora)
    {
        var pagos = new List<Pago>();
        foreach (var (persona, indice) in Personas.Select((p, i) => (p, i)))
            pagos.AddRange(CrearAlumnoYAgendarPagos(persona, indice, ahora));
        foreach (var (nombre, plan) in SegundaDisciplina)
        {
            var alumno = Alumnos.First(a => a.Nombre == nombre);
            var inicio = SinDomingo(_hoy.AddDays(-_azar.Next(10, 45)));
            pagos.AddRange(AgendarPagos(alumno, _planes[plan], Habito.Puntual, inicio));
        }

        // Ventas de mostrador (sin alumno) y el orden de todo el día.
        var porDia = pagos.GroupBy(p => p.Dia).ToDictionary(g => g.Key, g => g.OrderBy(p => p.Minuto).ToList());
        for (var dia = _hoy.AddDays(-DiasDeHistoria); dia <= _hoy; dia = dia.AddDays(1))
        {
            if (dia.DayOfWeek == DayOfWeek.Sunday) continue;
            var delDia = porDia.GetValueOrDefault(dia) ?? [];
            ArmarTurno(dia, manana: true, delDia.Where(p => p.Minuto < 12 * 60).ToList());
            if (dia < _hoy) ArmarTurno(dia, manana: false, delDia.Where(p => p.Minuto >= 12 * 60).ToList());
        }
    }

    private IEnumerable<Pago> CrearAlumnoYAgendarPagos((string Nombre, string Plan, Habito Habito, string? Notas) persona, int indice, DateTimeOffset ahora)
    {
        var plan = _planes[persona.Plan];
        var inicio = persona.Habito switch
        {
            Habito.Nueva => _hoy.AddDays(-_azar.Next(0, 12)),
            Habito.SinPagar => _hoy.AddDays(-_azar.Next(1, 20)),
            _ => _hoy.AddDays(-_azar.Next(25, DiasDeHistoria)),
        };
        inicio = SinDomingo(inicio);

        string ci;
        do ci = _azar.Next(3_000_000, 14_000_000).ToString(); while (!_cis.Add(ci));
        var telefono = (_azar.Next(0, 3) == 0 ? "6" : "7") + _azar.Next(0, 10_000_000).ToString("D7");
        var conNit = indice % 6 == 0;
        var alumno = Alumno.Crear(persona.Nombre, ci, telefono, null,
            conNit ? persona.Nombre.ToUpperInvariant() : null, conNit ? $"{ci}01{indice % 10}" : null, persona.Notas,
            Momento(inicio, 9 * 60));
        alumno.GimnasioId = _gimnasioId;
        Alumnos.Add(alumno);

        if (persona.Habito == Habito.SinPagar) yield break;
        foreach (var pago in AgendarPagos(alumno, plan, persona.Habito, inicio)) yield return pago;
    }

    // Simula cuándo vuelve a pagar, con la misma regla de vigencia del dominio. Siempre el mismo horario.
    private IEnumerable<Pago> AgendarPagos(Alumno alumno, Plan plan, Habito habito, DateOnly inicio)
    {
        var horario = plan.Horarios.Count == 0 ? null : plan.Horarios[_azar.Next(plan.Horarios.Count)];
        var maxPagos = habito == Habito.Abandona ? _azar.Next(1, 3) : 10;
        DateOnly? hasta = null;
        var dia = inicio;
        for (var n = 0; n < maxPagos && dia <= _hoy; n++)
        {
            yield return new Pago(dia, MinutoDelDia(), alumno, plan, horario);
            var desde = hasta is { } h && h >= dia ? h.AddDays(1) : dia;
            hasta = plan.CalcularFin(desde);
            var demora = habito switch
            {
                Habito.Puntual => _azar.Next(-3, 1),
                Habito.SeAtrasa => _azar.Next(1, 7),
                _ => _azar.Next(-2, 3),
            };
            dia = SinDomingo(hasta.Value.AddDays(demora));
        }
    }

    private int MinutoDelDia()
        // 60 % por la mañana (6:00–12:00) y 40 % por la tarde (16:00–21:00).
        => _azar.NextDouble() < 0.6 ? _azar.Next(6 * 60, 12 * 60) : _azar.Next(16 * 60, 21 * 60);

    private static DateOnly SinDomingo(DateOnly d) => d.DayOfWeek == DayOfWeek.Sunday ? d.AddDays(1) : d;

    // Hora local de Bolivia pasada a UTC (Postgres guarda timestamptz y Npgsql solo acepta offset 0).
    private static DateTimeOffset Momento(DateOnly dia, int minuto) => new DateTimeOffset(dia.ToDateTime(TimeOnly.MinValue).AddMinutes(minuto), HoraBolivia).ToUniversalTime();

    private void ArmarTurno(DateOnly dia, bool manana, List<Pago> pagos)
    {
        var usuario = manana ? _cajera : _admin;
        var apertura = Momento(dia, manana ? 6 * 60 - 5 : 16 * 60 - 5);
        // Hoy solo hubo turno de la mañana, ya cerrado: la caja queda cerrada para mostrar "abrir caja" en la demo.
        var turno = TurnoCaja.Abrir(usuario.Id, usuario.Nombre, manana ? 100 : 50, apertura);
        turno.GimnasioId = _gimnasioId;
        turno.SucursalId = _sucursalId;
        Turnos.Add(turno);

        var ventasMostrador = _azar.Next(1, 5);
        var eventos = pagos.Select(p => (p.Minuto, (Pago?)p))
            .Concat(Enumerable.Range(0, ventasMostrador).Select(_ => (manana ? _azar.Next(6 * 60, 12 * 60) : _azar.Next(16 * 60, 21 * 60), (Pago?)null)))
            .OrderBy(e => e.Item1)
            .ToList();

        var cobrosDelTurno = new List<Cobro>();
        foreach (var (minuto, pago) in eventos)
        {
            var cobro = pago is { } p ? CobroDePlan(turno, usuario, dia, minuto, p) : VentaDeMostrador(turno, usuario, dia, minuto);
            if (cobro is null) continue;
            cobrosDelTurno.Add(cobro);
        }
        Cobros.AddRange(cobrosDelTurno);

        // Egresos: de vez en cuando se paga algo con el efectivo de la caja; al cierre de la tarde, a veces la dueña retira.
        var resumen = ResumenDeCobros.De(cobrosDelTurno);
        var egresosDelTurno = new List<EgresoCaja>();
        void Egreso(TipoEgreso tipo, string concepto, decimal monto, int minuto)
        {
            var disponible = turno.EfectivoDisponible(resumen, ResumenDeEgresos.De(egresosDelTurno));
            if (monto > disponible) return;
            var egreso = EgresoCaja.Registrar(turno, tipo, concepto, monto, disponible, usuario.Id, usuario.Nombre, Momento(dia, minuto));
            egreso.GimnasioId = _gimnasioId;
            egreso.SucursalId = _sucursalId;
            egresosDelTurno.Add(egreso);
        }
        string[] gastos = ["Botellones de agua", "Artículos de limpieza", "Pasaje de mensajería", "Hielo y vasos", "Fotocopias"];
        if (_azar.Next(0, 4) == 0) Egreso(TipoEgreso.Gasto, gastos[_azar.Next(gastos.Length)], _azar.Next(2, 9) * 5, manana ? 11 * 60 : 20 * 60);
        if (!manana && _azar.Next(0, 5) == 0) Egreso(TipoEgreso.Retiro, "Retiro de Laura (depósito)", 100, 21 * 60);
        Egresos.AddRange(egresosDelTurno);

        // Cierre: casi siempre cuadra; a veces falta o sobra algo, con su observación.
        var egresosResumen = ResumenDeEgresos.De(egresosDelTurno);
        var esperado = turno.EfectivoDisponible(resumen, egresosResumen);
        var (diferencia, observacion) = _azar.Next(0, 10) switch
        {
            0 => (-10m, "Faltan Bs 10, se revisará con la cajera."),
            1 => (5m, "Sobran Bs 5 (vuelto no entregado)."),
            _ => (0m, (string?)null),
        };
        var cierre = Momento(dia, manana ? 12 * 60 + 10 : 21 * 60 + 15);
        turno.Cerrar(resumen, egresosResumen, esperado + diferencia, observacion, usuario.Id, usuario.Nombre, cierre);
    }

    private Cobro CobroDePlan(TurnoCaja turno, Usuario usuario, DateOnly dia, int minuto, Pago pago)
    {
        var alumno = pago.Alumno;
        var eraNueva = alumno.EsNuevo;
        var (desde, hasta) = alumno.AplicarMembresia(pago.Plan, pago.Horario, dia);
        var lineas = new List<CobroLinea> { CobroLinea.DePlan(pago.Plan, pago.Horario, desde, hasta) };
        if (_azar.Next(0, 4) == 0) AgregarProductos(lineas, 1);

        // Black Week (última semana de noviembre): 20 % a las antiguas. A veces un descuento suelto.
        Descuento? descuento = null;
        if (!eraNueva && dia.Month == 11 && dia.Day >= 20) descuento = new Descuento(TipoDescuento.Porcentaje, 20, "Black Week antiguas");
        else if (_azar.Next(0, 15) == 0) descuento = new Descuento(TipoDescuento.Porcentaje, 10, "Pago adelantado");

        var pideFactura = alumno.Nit is not null || _azar.Next(0, 6) == 0;
        var cobro = Crear(turno, usuario, alumno, lineas, descuento, dia, minuto,
            pideFactura ? new DatosFactura(null, null) : null);

        // Las facturas viejas ya se emitieron afuera; las de los últimos días quedan pendientes.
        if (pideFactura && dia < _hoy.AddDays(-3))
            cobro.RegistrarFacturaExterna($"{1200 + _numero}", Momento(dia.AddDays(1), 10 * 60));
        return cobro;
    }

    private Cobro? VentaDeMostrador(TurnoCaja turno, Usuario usuario, DateOnly dia, int minuto)
    {
        var lineas = new List<CobroLinea>();
        AgregarProductos(lineas, _azar.Next(1, 3));
        return lineas.Count == 0 ? null : Crear(turno, usuario, null, lineas, null, dia, minuto, null);
    }

    private void AgregarProductos(List<CobroLinea> lineas, int cuantos)
    {
        foreach (var producto in _productos.OrderBy(_ => _azar.Next()).Take(cuantos))
        {
            var cantidad = producto.Precio < 10 ? _azar.Next(1, 3) : 1;
            if (producto.Agotado || (producto.ControlaStock && producto.Stock < cantidad)) continue;
            lineas.Add(CobroLinea.DeProducto(producto, cantidad));
            producto.DescontarStock(cantidad);
        }
    }

    private Cobro Crear(TurnoCaja turno, Usuario usuario, Alumno? alumno, List<CobroLinea> lineas, Descuento? descuento, DateOnly dia, int minuto, DatosFactura? factura)
    {
        var subtotal = lineas.Sum(l => l.Subtotal);
        var total = subtotal - (descuento is { } d ? Dinero.Redondear(subtotal * d.Valor / 100m) : 0);

        // QR es lo más común; después efectivo; a veces mixto (parte QR, parte efectivo) o tarjeta.
        var sorteo = _azar.Next(0, 100);
        IReadOnlyCollection<(MedioDePago, decimal)> pagos = sorteo switch
        {
            < 55 => [(MedioDePago.Qr, total)],
            < 88 => [(MedioDePago.Efectivo, total)],
            < 96 when total >= 100 => [(MedioDePago.Qr, 100m), (MedioDePago.Efectivo, total - 100m)],
            < 96 => [(MedioDePago.Efectivo, total)],
            _ => [(MedioDePago.Tarjeta, total)],
        };

        var cobro = Cobro.Crear(++_numero, turno, usuario.Id, usuario.Nombre, alumno, lineas, descuento, pagos, factura, Momento(dia, minuto));
        cobro.GimnasioId = _gimnasioId;
        cobro.SucursalId = _sucursalId;
        return cobro;
    }
}
