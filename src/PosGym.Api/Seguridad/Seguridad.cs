using PosGym.Application.Abstracciones;
using PosGym.Infrastructure.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace PosGym.Api.Seguridad;

// La sesión sale del token; los permisos, de los claims que agrega Program.cs en cada pedido (los vigentes del rol).
public sealed class SesionDesdeToken(IHttpContextAccessor http) : ISesionActual
{
    private System.Security.Claims.ClaimsPrincipal? Usuario => http.HttpContext?.User;

    public Guid? UsuarioId => Guid.TryParse(Usuario?.FindFirst("sub")?.Value, out var id) ? id : null;
    public string Nombre => Usuario?.FindFirst("name")?.Value ?? string.Empty;
    public Guid? GimnasioId => Guid.TryParse(Usuario?.FindFirst(ClaimsPosGym.Gimnasio)?.Value, out var id) ? id : null;
    public bool EsSuperAdmin => Usuario?.FindFirst(ClaimsPosGym.SuperAdmin)?.Value == "true";

    // Cabecera que manda la web: el id de la sucursal en la que se está trabajando, o "todas" (solo Administración, solo lectura).
    public const string CabeceraSucursal = "X-Sucursal";
    private const string ValorTodas = "todas";
    private string? Cabecera => http.HttpContext?.Request.Headers[CabeceraSucursal].FirstOrDefault()?.Trim();

    public IReadOnlyCollection<Guid> Sucursales =>
        Usuario?.FindAll(ClaimsPosGym.Sucursal).Select(c => Guid.TryParse(c.Value, out var id) ? id : Guid.Empty).Where(id => id != Guid.Empty).ToList()
        ?? (IReadOnlyCollection<Guid>)[];
    public bool VeTodasLasSucursales => Usuario?.FindFirst(ClaimsPosGym.TodasLasSucursales)?.Value == "true";
    public bool ModoTodasLasSucursales => VeTodasLasSucursales && string.Equals(Cabecera, ValorTodas, StringComparison.OrdinalIgnoreCase);

    // Sin cabecera, la primera sucursal del usuario. Con cabecera, esa: si no es una de las suyas (se la quitaron, o
    // la desactivaron) se corta el pedido en vez de trabajar en otra sin avisar.
    public Guid? SucursalId
    {
        get
        {
            if (ModoTodasLasSucursales) return null;
            var permitidas = Sucursales;
            var pedida = Cabecera;
            if (string.IsNullOrEmpty(pedida)) return permitidas.Count > 0 ? permitidas.First() : null;
            if (Guid.TryParse(pedida, out var id) && permitidas.Contains(id)) return id;
            throw new PosGym.Domain.Comun.ExcepcionDeNegocio("No tienes acceso a esa sucursal.", PosGym.Domain.Comun.TipoError.Prohibido);
        }
    }

    public IReadOnlyCollection<string> Permisos =>
        Usuario?.FindAll(ClaimsPosGym.Permiso).Select(c => c.Value).ToHashSet() ?? (IReadOnlyCollection<string>)[];
}

// [Permiso(A, B)] = hace falta A o B. Siempre exige además pertenecer a un gimnasio.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class PermisoAttribute : AuthorizeAttribute
{
    public const string Prefijo = "permiso:";

    public PermisoAttribute(params string[] permisos)
    {
        Policy = Prefijo + string.Join('|', permisos);
    }
}

public static class Politicas
{
    // Cualquier usuario de un gimnasio (por ejemplo, para leer el catálogo o la apariencia).
    public const string Gimnasio = "Gimnasio";
    public const string SuperAdmin = "SuperAdmin";

    public static void Agregar(AuthorizationOptions o)
    {
        o.AddPolicy(Gimnasio, p => p.RequireAuthenticatedUser().RequireClaim(ClaimsPosGym.Gimnasio));
        o.AddPolicy(SuperAdmin, p => p.RequireAuthenticatedUser().RequireClaim(ClaimsPosGym.SuperAdmin, "true"));
    }
}

// Arma al vuelo las políticas "permiso:a|b" (sin tener que registrar una por cada combinación).
public sealed class ProveedorPoliticasPermiso(IOptions<AuthorizationOptions> opciones) : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _porDefecto = new(opciones);

    public Task<AuthorizationPolicy?> GetPolicyAsync(string nombre)
    {
        if (!nombre.StartsWith(PermisoAttribute.Prefijo, StringComparison.Ordinal)) return _porDefecto.GetPolicyAsync(nombre);

        var permisos = nombre[PermisoAttribute.Prefijo.Length..].Split('|', StringSplitOptions.RemoveEmptyEntries);
        var politica = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireClaim(ClaimsPosGym.Gimnasio)
            .RequireAssertion(c => permisos.Any(p => c.User.HasClaim(ClaimsPosGym.Permiso, p)))
            .Build();
        return Task.FromResult<AuthorizationPolicy?>(politica);
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _porDefecto.GetDefaultPolicyAsync();
    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _porDefecto.GetFallbackPolicyAsync();
}
