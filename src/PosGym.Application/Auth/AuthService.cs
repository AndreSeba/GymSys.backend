using PosGym.Application.Abstracciones;
using PosGym.Domain.Comun;
using PosGym.Application.Sucursales;
using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace PosGym.Application.Auth;

public sealed record LoginDto(string Usuario, string Contrasena);

public sealed record UsuarioSesionDto(
    Guid Id,
    string Nombre,
    string NombreUsuario,
    string Email,
    bool EsSuperAdmin,
    Guid? GimnasioId,
    string? GimnasioNombre,
    string? RolNombre,
    IReadOnlyList<string> Permisos,
    // Las sucursales activas que puede usar (con el rol Administración, todas) y si puede verlas juntas.
    IReadOnlyList<SucursalDto> Sucursales,
    bool VeTodasLasSucursales);

// Lo que un usuario puede hacer HOY, leído de la base en cada pedido.
public sealed record AccesoVigente(IReadOnlyList<string> Permisos, bool VeTodasLasSucursales, IReadOnlyList<Guid> Sucursales);

public sealed record SesionDto(string Token, DateTimeOffset ExpiraEn, UsuarioSesionDto Usuario);

public interface IAuthService
{
    Task<SesionDto> LoginAsync(LoginDto dto, CancellationToken ct);
    Task<UsuarioSesionDto> YoAsync(CancellationToken ct);

    // ¿Un token ya emitido sigue valiendo, y con qué permisos y sucursales? null = ya no vale: el usuario o su gimnasio
    // dejaron de existir o fueron desactivados (por ejemplo, gimnasio suspendido). Se consulta en cada pedido, así que un
    // cambio de rol, de permisos o de sucursales aplica al instante.
    Task<AccesoVigente?> AccesoVigenteAsync(Guid usuarioId, Guid? gimnasioId, CancellationToken ct);
}

public sealed class AuthService(IAppDbContext db, IHasherContrasenas hasher, IEmisorTokens tokens, ISesionActual sesion) : IAuthService
{
    // Mismo mensaje para usuario inexistente y contraseña incorrecta: no revela qué cuentas existen.
    private static ExcepcionDeNegocio CredencialesInvalidas() => new("Usuario o contraseña incorrectos.", TipoError.NoAutorizado);

    public async Task<SesionDto> LoginAsync(LoginDto dto, CancellationToken ct)
    {
        var nombreUsuario = Usuario.NormalizarNombreUsuario(dto.Usuario);
        var usuario = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.NombreUsuario == nombreUsuario, ct);
        if (usuario is null || !hasher.Verificar(dto.Contrasena ?? string.Empty, usuario.HashContrasena))
            throw CredencialesInvalidas();
        if (!usuario.Activo)
            throw new ExcepcionDeNegocio("Tu usuario está desactivado. Habla con la administración del gimnasio.", TipoError.Prohibido);

        if (usuario.GimnasioId is { } gimnasioId)
        {
            var activo = await db.Gimnasios.AsNoTracking().Where(g => g.Id == gimnasioId).Select(g => (bool?)g.Activo).FirstOrDefaultAsync(ct)
                ?? throw CredencialesInvalidas();
            if (!activo) throw new ExcepcionDeNegocio("El acceso de este gimnasio está suspendido. Comunícate con soporte.", TipoError.Prohibido);
        }

        var (token, expira) = tokens.Emitir(usuario);
        return new SesionDto(token, expira, await DescribirAsync(usuario, ct));
    }

    public async Task<UsuarioSesionDto> YoAsync(CancellationToken ct)
    {
        var id = sesion.ExigirUsuario();
        var usuario = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id && u.Activo, ct)
            ?? throw new ExcepcionDeNegocio("Tu sesión ya no es válida.", TipoError.NoAutorizado);
        return await DescribirAsync(usuario, ct);
    }

    public async Task<AccesoVigente?> AccesoVigenteAsync(Guid usuarioId, Guid? gimnasioId, CancellationToken ct)
    {
        var usuario = await db.Usuarios.AsNoTracking()
            .Where(u => u.Id == usuarioId && u.Activo && u.GimnasioId == gimnasioId)
            .Select(u => new { u.RolId })
            .FirstOrDefaultAsync(ct);
        if (usuario is null) return null;
        if (gimnasioId is null) return new AccesoVigente([], false, []); // superadmin: no tiene permisos ni sucursales de gimnasio

        if (!await db.Gimnasios.AsNoTracking().AnyAsync(g => g.Id == gimnasioId && g.Activo, ct)) return null;
        var rol = await RolAsync(usuario.RolId, gimnasioId.Value, ct);
        var todas = rol?.EsSistema == true;
        var sucursales = await SucursalesDelUsuarioAsync(usuarioId, gimnasioId.Value, todas, ct);
        return new AccesoVigente(rol?.Permisos ?? [], todas, sucursales.Select(s => s.Id).ToList());
    }

    private async Task<UsuarioSesionDto> DescribirAsync(Usuario usuario, CancellationToken ct)
    {
        if (usuario.GimnasioId is not { } gimnasioId)
            return new UsuarioSesionDto(usuario.Id, usuario.Nombre, usuario.NombreUsuario, usuario.Email, true, null, null, null, [], [], false);

        var gimnasioNombre = await db.Gimnasios.AsNoTracking().Where(g => g.Id == gimnasioId).Select(g => g.Nombre).FirstAsync(ct);
        var rol = await RolAsync(usuario.RolId, gimnasioId, ct);
        var todas = rol?.EsSistema == true;
        var sucursales = await SucursalesDelUsuarioAsync(usuario.Id, gimnasioId, todas, ct);
        return new UsuarioSesionDto(usuario.Id, usuario.Nombre, usuario.NombreUsuario, usuario.Email, false, gimnasioId, gimnasioNombre, rol?.Nombre, rol?.Permisos.ToList() ?? [],
            sucursales.Select(SucursalesService.Mapear).ToList(), todas);
    }

    // Las sucursales activas que puede usar. Con el rol Administración, todas; si no, las que tiene asignadas.
    // Se busca a mano por gimnasio: en el login y al validar el token todavía no hay sesión que filtre.
    private async Task<List<Sucursal>> SucursalesDelUsuarioAsync(Guid usuarioId, Guid gimnasioId, bool todas, CancellationToken ct)
    {
        var consulta = db.Sucursales.IgnoreQueryFilters().AsNoTracking().Where(s => s.GimnasioId == gimnasioId && s.Activa);
        if (!todas)
            consulta = consulta.Where(s => db.UsuariosSucursales.Any(us => us.UsuarioId == usuarioId && us.SucursalId == s.Id));
        return await consulta.OrderBy(s => s.CreadoEn).ThenBy(s => s.Nombre).ToListAsync(ct);
    }

    // Los roles están filtrados por el gimnasio de la sesión; en el login todavía no hay sesión, por eso se busca a mano.
    private Task<Rol?> RolAsync(Guid? rolId, Guid gimnasioId, CancellationToken ct)
        => rolId is null
            ? Task.FromResult<Rol?>(null)
            : db.Roles.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(r => r.Id == rolId && r.GimnasioId == gimnasioId, ct);
}
