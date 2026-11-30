using PosGym.Domain.Comun;

namespace PosGym.Domain.Entidades;

// No implementa IPerteneceAGimnasio a propósito: el login busca por email antes de saber el gimnasio.
// Los servicios filtran por GimnasioId a mano.
//  - Usuario de un gimnasio: GimnasioId y RolId (sus permisos salen del rol).
//  - Superadministrador de la plataforma: sin gimnasio y sin rol.
public class Usuario
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid? GimnasioId { get; private set; }
    public Guid? RolId { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string HashContrasena { get; private set; } = string.Empty;
    public bool Activo { get; private set; } = true;

    public bool EsSuperAdmin => GimnasioId is null;

    private Usuario() { }

    public static Usuario CrearDeGimnasio(Guid gimnasioId, Guid rolId, string nombre, string email, string hashContrasena)
    {
        var usuario = new Usuario { GimnasioId = gimnasioId, RolId = rolId, HashContrasena = hashContrasena };
        usuario.ActualizarDatos(nombre, email);
        return usuario;
    }

    public static Usuario CrearSuperAdmin(string nombre, string email, string hashContrasena)
    {
        var usuario = new Usuario { HashContrasena = hashContrasena };
        usuario.ActualizarDatos(nombre, email);
        return usuario;
    }

    public static string NormalizarEmail(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();

    public void ActualizarDatos(string nombre, string email)
    {
        Nombre = Texto.Requerido(nombre, "El nombre", 80);
        var normalizado = NormalizarEmail(email);
        if (!normalizado.Contains('@') || normalizado.Length > 120)
            throw new ExcepcionDeNegocio("El email no es válido.");
        Email = normalizado;
    }

    public void CambiarContrasena(string hashContrasena) => HashContrasena = hashContrasena;

    public void AsignarRol(Rol rol)
    {
        if (EsSuperAdmin) throw new ExcepcionDeNegocio("El superadministrador no tiene rol de gimnasio.");
        if (rol.GimnasioId != GimnasioId) throw new ExcepcionDeNegocio("Ese rol es de otro gimnasio.");
        RolId = rol.Id;
    }

    public void CambiarEstado(bool activo) => Activo = activo;
}
