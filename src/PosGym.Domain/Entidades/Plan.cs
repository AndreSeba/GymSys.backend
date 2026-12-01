using PosGym.Domain.Comun;

namespace PosGym.Domain.Entidades;

public enum UnidadDuracion
{
    Dias,
    Meses,
    // Clase suelta, pase por día, sesión de prueba: se cobra pero no crea vigencia ni vence.
    SinDuracion,
}

// Lo que se vende como membresía: "TRX mensual", "Reto 21 días", "Trimestral"...
public class Plan : IPerteneceASucursal
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid GimnasioId { get; set; }
    public Guid SucursalId { get; set; }
    public string Nombre { get; private set; } = string.Empty;
    public string? Descripcion { get; private set; }
    public decimal Precio { get; private set; }
    public int DuracionCantidad { get; private set; }
    public UnidadDuracion DuracionUnidad { get; private set; }
    public bool Activo { get; private set; } = true;

    public const int MaximoBytesImagen = 150_000;
    public string? Imagen { get; private set; }

    // Taller o curso extra: se cobra una vez (sin duración), tiene fecha propia y puede tener cupo.
    public bool EsTaller { get; private set; }
    public DateOnly? FechaInicio { get; private set; }
    public DateOnly? FechaFin { get; private set; }
    // Texto libre para el día y la hora del taller: "Sábado 15:00 a 18:00".
    public string? DetalleHorario { get; private set; }
    // Máximo de inscritos (null = sin límite).
    public int? Cupo { get; private set; }

    // A qué disciplina pertenece (null = plan general, sin disciplina). Cada disciplina lleva su propia vigencia.
    public Guid? DisciplinaId { get; private set; }

    // Horarios entre los que elige el alumno al pagar (por ejemplo "Lun, Mié y Vie 7:00"). Vacío = horario libre.
    private readonly List<Horario> _horarios = [];
    public IReadOnlyList<Horario> Horarios => _horarios;

    // Preparado para la facturación (fase 2): código de producto del SIN y unidad de medida.
    public string? CodigoProductoSin { get; private set; }

    private Plan() { }

    public static Plan Crear(string nombre, string? descripcion, decimal precio, int duracionCantidad, UnidadDuracion unidad, Guid? disciplinaId = null)
    {
        var plan = new Plan();
        plan.Actualizar(nombre, descripcion, precio, duracionCantidad, unidad, disciplinaId);
        return plan;
    }

    public void Actualizar(string nombre, string? descripcion, decimal precio, int duracionCantidad, UnidadDuracion unidad, Guid? disciplinaId = null)
    {
        DisciplinaId = disciplinaId;
        Nombre = Texto.Requerido(nombre, "El nombre del plan", 80);
        Descripcion = Texto.Opcional(descripcion, "La descripción", 200);
        Dinero.ExigirPositivo(precio, "El precio");
        if (unidad == UnidadDuracion.SinDuracion) duracionCantidad = 0;
        else if (duracionCantidad <= 0) throw new ExcepcionDeNegocio("La duración debe ser mayor a cero.");
        if (unidad == UnidadDuracion.Dias && duracionCantidad > 730) throw new ExcepcionDeNegocio("La duración en días no puede pasar de 730.");
        if (unidad == UnidadDuracion.Meses && duracionCantidad > 24) throw new ExcepcionDeNegocio("La duración en meses no puede pasar de 24.");
        Precio = Dinero.Redondear(precio);
        DuracionCantidad = duracionCantidad;
        DuracionUnidad = unidad;
    }

    public void CambiarEstado(bool activo) => Activo = activo;

    public void CambiarImagen(string? dataUrl) => Imagen = Comun.Imagen.Validar(dataUrl, "La foto", MaximoBytesImagen);

    // Se llama después de Actualizar: un taller no puede tener duración ni vigencia.
    public void DefinirTaller(bool esTaller, DateOnly? inicio, DateOnly? fin, string? detalleHorario, int? cupo)
    {
        if (!esTaller)
        {
            EsTaller = false; FechaInicio = null; FechaFin = null; DetalleHorario = null; Cupo = null;
            return;
        }
        if (TieneDuracion) throw new ExcepcionDeNegocio("Un taller se cobra una sola vez: elige 'sin duración'.");
        if (inicio is null) throw new ExcepcionDeNegocio("El taller necesita su fecha de inicio.");
        if (fin is { } f && f < inicio) throw new ExcepcionDeNegocio("La fecha de fin no puede ser anterior a la de inicio.");
        if (cupo is <= 0 or > 1000) throw new ExcepcionDeNegocio("El cupo debe estar entre 1 y 1000.");
        EsTaller = true;
        FechaInicio = inicio;
        FechaFin = fin;
        DetalleHorario = Texto.Opcional(detalleHorario, "El horario del taller", 100);
        Cupo = cupo;
    }

    public const int MaximoHorarios = 20;

    // Reemplaza la lista de horarios: los que traen Id se actualizan, los nuevos se agregan y los que faltan se quitan.
    // (Los cobros y membresías guardan el texto del horario, así que quitar uno no cambia el historial.)
    public void DefinirHorarios(IReadOnlyCollection<(Guid? Id, IReadOnlyCollection<Sesion> Sesiones)> horarios)
    {
        if (horarios.Count > MaximoHorarios) throw new ExcepcionDeNegocio($"Un plan puede tener hasta {MaximoHorarios} horarios.");

        var nuevos = new List<Horario>();
        foreach (var (id, sesiones) in horarios)
        {
            var existente = id is { } i ? _horarios.FirstOrDefault(h => h.Id == i) : null;
            if (existente is null && id is not null) throw ExcepcionDeNegocio.NoEncontrado("el horario");
            var horario = existente ?? new Horario();
            horario.CambiarSesiones(sesiones);
            if (nuevos.Any(n => n.SesionesTexto == horario.SesionesTexto))
                throw ExcepcionDeNegocio.Conflicto($"El horario {horario.Texto} está repetido en el plan {Nombre}.");
            nuevos.Add(horario);
        }

        _horarios.RemoveAll(h => !nuevos.Contains(h));
        _horarios.AddRange(nuevos.Where(n => !_horarios.Contains(n)));
    }

    public Horario? BuscarHorario(Guid id) => _horarios.FirstOrDefault(h => h.Id == id);

    // Una copia para otra sucursal, apuntando a la disciplina copiada (sus horarios se copian con ids nuevos).
    public Plan Copiar(Guid? disciplinaId)
    {
        var copia = Crear(Nombre, Descripcion, Precio, DuracionCantidad, DuracionUnidad, disciplinaId);
        copia.Activo = Activo;
        copia.CodigoProductoSin = CodigoProductoSin;
        copia.Imagen = Imagen;
        copia.DefinirTaller(EsTaller, FechaInicio, FechaFin, DetalleHorario, Cupo);
        copia.DefinirHorarios(_horarios.Select(h => ((Guid?)null, (IReadOnlyCollection<Sesion>)h.Sesiones.ToList())).ToList());
        return copia;
    }

    // Último día de vigencia, inclusive. 1 mes desde el 15/01 vence el 14/02; 21 días desde el 01/03 vence el 21/03.
    public bool TieneDuracion => DuracionUnidad != UnidadDuracion.SinDuracion;

    public DateOnly CalcularFin(DateOnly inicio) => !TieneDuracion ? throw new ExcepcionDeNegocio($"El plan {Nombre} no tiene duración.") : DuracionUnidad switch
    {
        UnidadDuracion.Meses => inicio.AddMonths(DuracionCantidad).AddDays(-1),
        _ => inicio.AddDays(DuracionCantidad - 1),
    };

    // Al revés: si vence ese día, cuándo empezó (para importar vigencias que solo traen la fecha de vencimiento).
    public DateOnly CalcularInicio(DateOnly fin) => !TieneDuracion ? throw new ExcepcionDeNegocio($"El plan {Nombre} no tiene duración.") : DuracionUnidad switch
    {
        UnidadDuracion.Meses => fin.AddDays(1).AddMonths(-DuracionCantidad),
        _ => fin.AddDays(-(DuracionCantidad - 1)),
    };

    public string DuracionTexto => (DuracionCantidad, DuracionUnidad) switch
    {
        (_, UnidadDuracion.SinDuracion) => "Sin duración",
        (1, UnidadDuracion.Meses) => "1 mes",
        (var n, UnidadDuracion.Meses) => $"{n} meses",
        (1, _) => "1 día",
        (var n, _) => $"{n} días",
    };
}

// Un horario de un plan: una o más clases por semana. Ej.: Lun, Mié y Vie 7:00; o Mié y Vie 17:00 · Sáb 9:00.
public class Horario
{
    public const int MaximoSesiones = 14;

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid PlanId { get; private set; }

    // Las clases guardadas como texto ("1 07:00;3 07:00;5 07:00": día ISO, lunes = 1, y hora). Ordenadas y sin repetir.
    public string SesionesTexto { get; private set; } = string.Empty;

    internal Horario() { }

    public IReadOnlyList<Sesion> Sesiones => SesionesTexto.Split(';', StringSplitOptions.RemoveEmptyEntries)
        .Select(x => x.Split(' '))
        .Select(x => new Sesion((DayOfWeek)(int.Parse(x[0]) % 7), TimeOnly.ParseExact(x[1], "HH:mm")))
        .ToList();

    internal void CambiarSesiones(IReadOnlyCollection<Sesion> sesiones)
    {
        if (sesiones.Count == 0) throw new ExcepcionDeNegocio("Cada horario necesita al menos un día con su hora.");
        if (sesiones.Count > MaximoSesiones) throw new ExcepcionDeNegocio($"Un horario puede tener hasta {MaximoSesiones} clases por semana.");
        if (sesiones.Distinct().Count() != sesiones.Count) throw new ExcepcionDeNegocio("Hay un día y hora repetidos en el horario.");
        SesionesTexto = string.Join(';', sesiones.OrderBy(s => s.Orden).ThenBy(s => s.Hora).Select(s => $"{s.Orden} {s.Hora:HH:mm}"));
    }

    // "Lun, Mié y Vie 7:00" — las clases a la misma hora se juntan; si hay varias horas: "Mié y Vie 17:00 · Sáb 9:00".
    public string Texto => string.Join(" · ", Sesiones
        .GroupBy(s => s.Hora)
        .OrderBy(g => g.Min(s => s.Orden)).ThenBy(g => g.Key)
        .Select(g => $"{UnirDias(g.OrderBy(s => s.Orden).Select(s => Sesion.NombreCorto(s.Dia)).ToList())} {g.Key:H:mm}"));

    private static string UnirDias(IReadOnlyList<string> dias)
        => dias.Count == 1 ? dias[0] : $"{string.Join(", ", dias.Take(dias.Count - 1))} y {dias[^1]}";
}
