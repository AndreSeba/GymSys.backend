using PosGym.Domain.Comun;

namespace PosGym.Domain.Entidades;

// Una disciplina del gimnasio: TRX, Hipopresivos, Embarazo, Postparto... Agrupa planes con sus horarios.
// Cada alumno tiene una vigencia (fecha de próximo pago) por disciplina.
public class Disciplina : IPerteneceASucursal
{
    public const int DuracionPredeterminada = 60;

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid GimnasioId { get; set; }
    public Guid SucursalId { get; set; }
    public string Nombre { get; private set; } = string.Empty;
    public string? Descripcion { get; private set; }
    // Cuánto dura cada clase: sirve para saber si dos horarios se cruzan.
    public int DuracionClaseMinutos { get; private set; } = DuracionPredeterminada;
    // Si está activo, los horarios de esta disciplina no pueden cruzarse entre sí (por ejemplo, una sola sala o una sola instructora).
    public bool EvitarChoques { get; private set; } = true;
    public bool Activa { get; private set; } = true;
    public const int MaximoBytesImagen = 150_000;
    public string? Imagen { get; private set; }

    private Disciplina() { }

    public static Disciplina Crear(string nombre, string? descripcion, int duracionClaseMinutos, bool evitarChoques)
    {
        var d = new Disciplina();
        d.Actualizar(nombre, descripcion, duracionClaseMinutos, evitarChoques);
        return d;
    }

    public void Actualizar(string nombre, string? descripcion, int duracionClaseMinutos, bool evitarChoques)
    {
        Nombre = Texto.Requerido(nombre, "El nombre de la disciplina", 60);
        Descripcion = Texto.Opcional(descripcion, "La descripción", 200);
        if (duracionClaseMinutos is < 10 or > 300) throw new ExcepcionDeNegocio("La duración de la clase debe estar entre 10 y 300 minutos.");
        DuracionClaseMinutos = duracionClaseMinutos;
        EvitarChoques = evitarChoques;
    }

    public void CambiarEstado(bool activa) => Activa = activa;

    public void CambiarImagen(string? dataUrl) => Imagen = Comun.Imagen.Validar(dataUrl, "La foto", MaximoBytesImagen);

    // Una copia para otra sucursal (al crearla "copiando el catálogo de" otra). La sucursal la completa quien la guarda.
    public Disciplina Copiar()
    {
        var copia = Crear(Nombre, Descripcion, DuracionClaseMinutos, EvitarChoques);
        copia.Activa = Activa;
        copia.Imagen = Imagen;
        return copia;
    }

    // Revisa que los horarios de la disciplina no se crucen. La misma clase (mismo día y misma hora) puede estar en
    // varios horarios o planes (por ejemplo, el sábado 9:00 de dos grupos de Postparto): eso no es un choque.
    // Devuelve el primer choque encontrado, o null.
    public string? BuscarChoque(IEnumerable<(string Plan, Horario Horario)> horarios)
    {
        if (!EvitarChoques) return null;

        var clases = horarios
            .SelectMany(h => h.Horario.Sesiones.Select(s => (h.Plan, Sesion: s)))
            .GroupBy(x => x.Sesion)
            .Select(g => g.First())
            .GroupBy(x => x.Sesion.Dia);

        foreach (var dia in clases)
        {
            var ordenadas = dia.OrderBy(x => x.Sesion.Hora).ToList();
            for (var i = 1; i < ordenadas.Count; i++)
            {
                var (planA, a) = ordenadas[i - 1];
                var (planB, b) = ordenadas[i];
                if ((b.Hora - a.Hora).TotalMinutes < DuracionClaseMinutos)
                    return $"En {Nombre} la clase del {Sesion.NombreDia(a.Dia)} a las {a.Hora:H:mm} ({planA}) se cruza con la de las {b.Hora:H:mm} ({planB}): " +
                           $"cada clase dura {DuracionClaseMinutos} min.";
            }
        }
        return null;
    }
}

// Una clase semanal: un día y una hora de inicio.
public sealed record Sesion(DayOfWeek Dia, TimeOnly Hora)
{
    private static readonly string[] Cortos = ["Dom", "Lun", "Mar", "Mié", "Jue", "Vie", "Sáb"];
    private static readonly string[] Largos = ["domingo", "lunes", "martes", "miércoles", "jueves", "viernes", "sábado"];

    // Lunes primero (la semana del gimnasio).
    public int Orden => Dia == DayOfWeek.Sunday ? 7 : (int)Dia;

    public static string NombreDia(DayOfWeek dia) => Largos[(int)dia];
    public static string NombreCorto(DayOfWeek dia) => Cortos[(int)dia];
}
