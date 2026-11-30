using PosGym.Domain.Comun;

namespace PosGym.Domain.Entidades;

// Un local del gimnasio. Cada sucursal tiene su propio catálogo, su caja y su numeración de tickets;
// las alumnas son compartidas y se les puede cobrar en cualquiera.
public class Sucursal : IPerteneceAGimnasio
{
    public const string NombrePrincipal = "Principal";

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid GimnasioId { get; set; }
    public string Nombre { get; private set; } = string.Empty;
    public string? Direccion { get; private set; }
    public string? Telefono { get; private set; }
    public bool Activa { get; private set; } = true;
    public DateTimeOffset CreadoEn { get; private set; }

    // Correlativo de cobros de esta sucursal. Se incrementa de forma atómica en la base (ver INumeradorCobros).
    public int UltimoNumeroCobro { get; private set; }

    private Sucursal() { }

    public static Sucursal Crear(string nombre, string? direccion, string? telefono, DateTimeOffset ahora)
    {
        var sucursal = new Sucursal { CreadoEn = ahora };
        sucursal.ActualizarDatos(nombre, direccion, telefono);
        return sucursal;
    }

    public void ActualizarDatos(string nombre, string? direccion, string? telefono)
    {
        Nombre = Texto.Requerido(nombre, "El nombre de la sucursal", 80);
        Direccion = Texto.Opcional(direccion, "La dirección", 200);
        Telefono = Texto.Opcional(telefono, "El teléfono", 30);
    }

    public void CambiarEstado(bool activa) => Activa = activa;
}

// Qué sucursales puede usar un usuario. Quien tiene el rol Administración usa todas y no necesita filas aquí.
public class UsuarioSucursal
{
    public Guid UsuarioId { get; set; }
    public Guid SucursalId { get; set; }
}
