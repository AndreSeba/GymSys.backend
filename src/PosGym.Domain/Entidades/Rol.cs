using PosGym.Domain.Comun;

namespace PosGym.Domain.Entidades;

// Un rol del gimnasio: un nombre y un conjunto de permisos. Cada usuario del gimnasio tiene uno.
// "Administración" es el rol del sistema: siempre tiene TODOS los permisos (también los que se agreguen
// en el futuro) y no se edita ni se elimina, así el gimnasio nunca se queda sin quien lo maneje.
public class Rol : IPerteneceAGimnasio
{
    public const string NombreAdministracion = "Administración";
    public const string NombreCaja = "Caja";

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid GimnasioId { get; set; }
    public string Nombre { get; private set; } = string.Empty;
    public string? Descripcion { get; private set; }
    public bool EsSistema { get; private set; }

    private List<string> _permisos = [];
    public IReadOnlyList<string> Permisos => EsSistema ? Entidades.Permisos.Todos : _permisos;

    private Rol() { }

    public static Rol Crear(string nombre, string? descripcion, IEnumerable<string> permisos)
    {
        var rol = new Rol();
        rol.Aplicar(nombre, descripcion, permisos);
        return rol;
    }

    public static IReadOnlyList<Rol> Predeterminados(Guid gimnasioId)
    {
        var admin = new Rol { GimnasioId = gimnasioId, Nombre = NombreAdministracion, Descripcion = "Acceso total. No se puede modificar.", EsSistema = true };
        var caja = Crear(NombreCaja, "Cobra, maneja su turno de caja y registra alumnos.", Entidades.Permisos.CajaPredeterminado);
        caja.GimnasioId = gimnasioId;
        return [admin, caja];
    }

    public void Actualizar(string nombre, string? descripcion, IEnumerable<string> permisos)
    {
        if (EsSistema) throw ExcepcionDeNegocio.Conflicto($"El rol {NombreAdministracion} tiene todos los permisos y no se modifica.");
        Aplicar(nombre, descripcion, permisos);
    }

    private void Aplicar(string nombre, string? descripcion, IEnumerable<string> permisos)
    {
        Nombre = Texto.Requerido(nombre, "El nombre del rol", 60);
        Descripcion = Texto.Opcional(descripcion, "La descripción", 200);
        var lista = permisos.Select(p => p.Trim()).Distinct().ToList();
        var desconocido = lista.FirstOrDefault(p => !Entidades.Permisos.Existe(p));
        if (desconocido is not null) throw new ExcepcionDeNegocio($"El permiso '{desconocido}' no existe.");
        if (lista.Count == 0) throw new ExcepcionDeNegocio("Marca al menos un permiso para el rol.");
        // Se guardan en el orden del catálogo, para que se lean siempre igual.
        _permisos = Entidades.Permisos.Todos.Where(lista.Contains).ToList();
    }

    public bool Tiene(string permiso) => Permisos.Contains(permiso);
}
