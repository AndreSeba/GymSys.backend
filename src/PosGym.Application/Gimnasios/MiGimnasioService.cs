using PosGym.Application.Abstracciones;
using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace PosGym.Application.Gimnasios;

// ───────────────────────── Ajustes del negocio ─────────────────────────

public sealed record DatosNegocioDto(string Nombre, string? Nit, string? Direccion, string? Telefono);

public sealed record AparienciaDto(string? Logo, string ColorMarca, TemaApariencia Tema);

public sealed record ComprobanteDto(string? Encabezado, string? Pie, int AnchoMm, bool MostrarVigencia);

public sealed record AjustesNegocioDto(DatosNegocioDto Datos, AparienciaDto Apariencia, ComprobanteDto Comprobante);

public interface IAjustesNegocioService
{
    Task<AjustesNegocioDto> ObtenerAsync(CancellationToken ct);
    // La apariencia la necesita cualquier usuario del gimnasio (logo y color en toda la app).
    Task<AparienciaDto> AparienciaAsync(CancellationToken ct);
    Task<AjustesNegocioDto> GuardarDatosAsync(DatosNegocioDto dto, CancellationToken ct);
    Task<AjustesNegocioDto> GuardarAparienciaAsync(AparienciaDto dto, CancellationToken ct);
    Task<AjustesNegocioDto> GuardarComprobanteAsync(ComprobanteDto dto, CancellationToken ct);
}

public sealed class AjustesNegocioService(IAppDbContext db, ISesionActual sesion) : IAjustesNegocioService
{
    public async Task<AjustesNegocioDto> ObtenerAsync(CancellationToken ct) => Mapear(await GimnasioAsync(ct));

    public async Task<AparienciaDto> AparienciaAsync(CancellationToken ct)
    {
        var g = await GimnasioAsync(ct);
        return new AparienciaDto(g.Logo, g.ColorMarca, g.Tema);
    }

    public Task<AjustesNegocioDto> GuardarDatosAsync(DatosNegocioDto dto, CancellationToken ct)
        => GuardarAsync(g => g.ActualizarDatos(dto.Nombre, dto.Nit, dto.Direccion, dto.Telefono), ct);

    public Task<AjustesNegocioDto> GuardarAparienciaAsync(AparienciaDto dto, CancellationToken ct)
        => GuardarAsync(g => g.ActualizarApariencia(dto.Logo, dto.ColorMarca, dto.Tema), ct);

    public Task<AjustesNegocioDto> GuardarComprobanteAsync(ComprobanteDto dto, CancellationToken ct)
        => GuardarAsync(g => g.ActualizarComprobante(dto.Encabezado, dto.Pie, dto.AnchoMm, dto.MostrarVigencia), ct);

    private async Task<AjustesNegocioDto> GuardarAsync(Action<Gimnasio> cambio, CancellationToken ct)
    {
        var g = await GimnasioAsync(ct);
        cambio(g);
        await db.SaveChangesAsync(ct);
        return Mapear(g);
    }

    private async Task<Gimnasio> GimnasioAsync(CancellationToken ct)
    {
        var id = sesion.ExigirGimnasio();
        return await db.Gimnasios.FirstOrDefaultAsync(g => g.Id == id, ct) ?? throw ExcepcionDeNegocio.NoEncontrado("el gimnasio");
    }

    private static AjustesNegocioDto Mapear(Gimnasio g) => new(
        new DatosNegocioDto(g.Nombre, g.Nit, g.Direccion, g.Telefono),
        new AparienciaDto(g.Logo, g.ColorMarca, g.Tema),
        new ComprobanteDto(g.EncabezadoTicket, g.PieTicket, g.AnchoTicketMm, g.MostrarVigenciaEnTicket));
}

// ───────────────────────── Usuarios del gimnasio ─────────────────────────

// Sucursales: las que tiene asignadas. Quien tiene el rol Administración usa todas, aunque no tenga ninguna marcada.
public sealed record UsuarioDto(Guid Id, string Nombre, string NombreUsuario, string Email, Guid? RolId, string? RolNombre, bool Activo, IReadOnlyList<Guid> Sucursales);

// Sucursales = null: al crear, la sucursal en la que trabaja quien lo crea; al editar, se dejan las que tiene.
public sealed record CrearUsuarioDto(string Nombre, string NombreUsuario, string Email, string Contrasena, Guid RolId, IReadOnlyList<Guid>? Sucursales = null);

public sealed record ActualizarUsuarioDto(string Nombre, string NombreUsuario, string Email, Guid RolId, bool Activo, string? NuevaContrasena, IReadOnlyList<Guid>? Sucursales = null);

public interface IUsuariosService
{
    Task<IReadOnlyList<UsuarioDto>> ListarAsync(CancellationToken ct);
    Task<UsuarioDto> CrearAsync(CrearUsuarioDto dto, CancellationToken ct);
    Task<UsuarioDto> ActualizarAsync(Guid id, ActualizarUsuarioDto dto, CancellationToken ct);
    Task EliminarAsync(Guid id, CancellationToken ct);
}

public sealed class UsuariosService(IAppDbContext db, ISesionActual sesion, IHasherContrasenas hasher) : IUsuariosService
{
    public const int LargoMinimoContrasena = 10;

    public async Task<IReadOnlyList<UsuarioDto>> ListarAsync(CancellationToken ct)
    {
        var gimnasioId = sesion.ExigirGimnasio();
        var roles = await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Nombre, ct);
        var usuarios = await db.Usuarios.AsNoTracking()
            .Where(u => u.GimnasioId == gimnasioId)
            .OrderByDescending(u => u.Activo).ThenBy(u => u.Nombre)
            .ToListAsync(ct);
        var ids = usuarios.Select(u => u.Id).ToList();
        var asignadas = (await db.UsuariosSucursales.AsNoTracking().Where(us => ids.Contains(us.UsuarioId)).ToListAsync(ct))
            .GroupBy(us => us.UsuarioId).ToDictionary(g => g.Key, g => (IReadOnlyList<Guid>)g.Select(us => us.SucursalId).ToList());
        return usuarios.Select(u => Mapear(u, roles, asignadas.GetValueOrDefault(u.Id) ?? [])).ToList();
    }

    public async Task<UsuarioDto> CrearAsync(CrearUsuarioDto dto, CancellationToken ct)
    {
        var gimnasioId = sesion.ExigirGimnasio();
        var rol = await RolAsync(dto.RolId, ct);
        var usuario = Usuario.CrearDeGimnasio(gimnasioId, rol.Id, dto.Nombre, dto.NombreUsuario, dto.Email, hasher.Hashear(dto.Contrasena));
        ValidarContrasena(dto.Contrasena, usuario.NombreUsuario);
        await ExigirDatosLibresAsync(usuario, null, ct);
        var sucursales = await ResolverSucursalesAsync(dto.Sucursales, [], rol, ct);
        db.Usuarios.Add(usuario);
        db.UsuariosSucursales.AddRange(sucursales.Select(s => new UsuarioSucursal { UsuarioId = usuario.Id, SucursalId = s }));
        await db.SaveChangesAsync(ct);
        return Mapear(usuario, new Dictionary<Guid, string> { [rol.Id] = rol.Nombre }, sucursales);
    }

    public async Task<UsuarioDto> ActualizarAsync(Guid id, ActualizarUsuarioDto dto, CancellationToken ct)
    {
        var usuario = await BuscarAsync(id, ct);
        var rol = await RolAsync(dto.RolId, ct);

        // Nadie se cambia su propio rol ni se desactiva: así no se deja a sí mismo afuera por error.
        if (usuario.Id == sesion.UsuarioId && (usuario.RolId != rol.Id || !dto.Activo))
            throw new ExcepcionDeNegocio("No puedes cambiar tu propio rol ni desactivarte. Pídeselo a otra persona de administración.");

        var dejaDeSerAdmin = await EsAdminAsync(usuario, ct) && usuario.Activo && (!rol.EsSistema || !dto.Activo);
        if (dejaDeSerAdmin) await ExigirOtroAdminActivoAsync(usuario.Id, ct);

        usuario.ActualizarDatos(dto.Nombre, dto.NombreUsuario, dto.Email);
        await ExigirDatosLibresAsync(usuario, id, ct);
        usuario.AsignarRol(rol);
        usuario.CambiarEstado(dto.Activo);
        if (!string.IsNullOrEmpty(dto.NuevaContrasena))
        {
            ValidarContrasena(dto.NuevaContrasena, usuario.NombreUsuario);
            usuario.CambiarContrasena(hasher.Hashear(dto.NuevaContrasena));
        }

        // Solo se tocan las filas que cambian (quitar y volver a agregar la misma sucursal chocaría en el mismo guardado).
        var actuales = await db.UsuariosSucursales.Where(us => us.UsuarioId == id).ToListAsync(ct);
        var deseadas = await ResolverSucursalesAsync(dto.Sucursales, actuales.Select(a => a.SucursalId).ToList(), rol, ct);
        db.UsuariosSucursales.RemoveRange(actuales.Where(a => !deseadas.Contains(a.SucursalId)));
        db.UsuariosSucursales.AddRange(deseadas.Where(s => actuales.All(a => a.SucursalId != s)).Select(s => new UsuarioSucursal { UsuarioId = id, SucursalId = s }));

        await db.SaveChangesAsync(ct);
        return Mapear(usuario, new Dictionary<Guid, string> { [rol.Id] = rol.Nombre }, deseadas);
    }

    // Quien ya cobró o manejó la caja figura en tickets y cierres: se desactiva, no se borra.
    public async Task EliminarAsync(Guid id, CancellationToken ct)
    {
        if (id == sesion.UsuarioId) throw new ExcepcionDeNegocio("No puedes eliminarte a ti mismo.");
        var usuario = await BuscarAsync(id, ct);
        // De todas las sucursales: el usuario puede haber cobrado en cualquiera.
        var tieneMovimientos = await db.Cobros.IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales).AnyAsync(c => c.UsuarioId == id, ct)
                               || await db.TurnosCaja.IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales).AnyAsync(t => t.AbiertoPorId == id || t.CerradoPorId == id, ct);
        if (tieneMovimientos)
            throw ExcepcionDeNegocio.Conflicto($"{usuario.Nombre} ya tiene cobros o turnos de caja. Desactívalo para quitarle el acceso.");
        if (usuario.Activo && await EsAdminAsync(usuario, ct)) await ExigirOtroAdminActivoAsync(usuario.Id, ct);
        db.Usuarios.Remove(usuario);
        await db.SaveChangesAsync(ct);
    }

    private async Task<Usuario> BuscarAsync(Guid id, CancellationToken ct)
    {
        var gimnasioId = sesion.ExigirGimnasio();
        return await db.Usuarios.FirstOrDefaultAsync(u => u.Id == id && u.GimnasioId == gimnasioId, ct)
            ?? throw ExcepcionDeNegocio.NoEncontrado("el usuario");
    }

    private async Task<Rol> RolAsync(Guid rolId, CancellationToken ct)
        => await db.Roles.FirstOrDefaultAsync(r => r.Id == rolId, ct) ?? throw ExcepcionDeNegocio.NoEncontrado("el rol");

    // Qué sucursales quedan asignadas. Sin lista (null) se dejan las actuales; si no tenía ninguna, la sucursal de quien edita.
    // Con el rol Administración no hace falta ninguna (usa todas); con otro rol, al menos una.
    private async Task<IReadOnlyList<Guid>> ResolverSucursalesAsync(IReadOnlyList<Guid>? pedidas, IReadOnlyList<Guid> actuales, Rol rol, CancellationToken ct)
    {
        var ids = (pedidas ?? actuales).Distinct().ToList();
        if (ids.Count == 0 && pedidas is null && !rol.EsSistema && sesion.SucursalId is { } actual) ids = [actual];
        if (ids.Count == 0 && !rol.EsSistema) throw new ExcepcionDeNegocio("Elige al menos una sucursal para este usuario.");
        if (ids.Count > 0 && await db.Sucursales.CountAsync(s => ids.Contains(s.Id), ct) != ids.Count)
            throw ExcepcionDeNegocio.NoEncontrado("la sucursal");
        return ids;
    }

    private async Task<bool> EsAdminAsync(Usuario u, CancellationToken ct)
        => u.RolId is { } rolId && await db.Roles.AnyAsync(r => r.Id == rolId && r.EsSistema, ct);

    // Siempre tiene que quedar alguien activo con el rol Administración.
    private async Task ExigirOtroAdminActivoAsync(Guid excepto, CancellationToken ct)
    {
        var gimnasioId = sesion.ExigirGimnasio();
        var adminRolId = await db.Roles.Where(r => r.EsSistema).Select(r => r.Id).FirstAsync(ct);
        var otros = await db.Usuarios.AnyAsync(u => u.GimnasioId == gimnasioId && u.Id != excepto && u.Activo && u.RolId == adminRolId, ct);
        if (!otros) throw ExcepcionDeNegocio.Conflicto($"Tiene que quedar al menos una persona activa con el rol {Rol.NombreAdministracion}.");
    }

    private async Task ExigirDatosLibresAsync(Usuario usuario, Guid? excepto, CancellationToken ct)
    {
        if (await db.Usuarios.AnyAsync(u => u.NombreUsuario == usuario.NombreUsuario && u.Id != excepto, ct))
            throw ExcepcionDeNegocio.Conflicto("Ese nombre de usuario ya está en uso. Elige otro.");
        if (await db.Usuarios.AnyAsync(u => u.Email == usuario.Email && u.Id != excepto, ct))
            throw ExcepcionDeNegocio.Conflicto("Ya existe un usuario con ese correo electrónico.");
    }

    // Contraseña segura: 10+ caracteres con mayúscula, minúscula y número, y que no sea el nombre de usuario.
    // (En la base nunca se guarda: solo su hash BCrypt.)
    internal static void ValidarContrasena(string? contrasena, string? nombreUsuario = null)
    {
        if (string.IsNullOrEmpty(contrasena) || contrasena.Length < LargoMinimoContrasena)
            throw new ExcepcionDeNegocio($"La contraseña debe tener al menos {LargoMinimoContrasena} caracteres.");
        if (contrasena.Length > 72) throw new ExcepcionDeNegocio("La contraseña no puede pasar de 72 caracteres.");
        if (!contrasena.Any(char.IsUpper) || !contrasena.Any(char.IsLower) || !contrasena.Any(char.IsDigit))
            throw new ExcepcionDeNegocio("La contraseña debe tener mayúsculas, minúsculas y números.");
        if (!string.IsNullOrEmpty(nombreUsuario) && contrasena.Contains(nombreUsuario, StringComparison.OrdinalIgnoreCase))
            throw new ExcepcionDeNegocio("La contraseña no puede contener el nombre de usuario.");
    }

    private static UsuarioDto Mapear(Usuario u, IReadOnlyDictionary<Guid, string> roles, IReadOnlyList<Guid> sucursales)
        => new(u.Id, u.Nombre, u.NombreUsuario, u.Email, u.RolId, u.RolId is { } r ? roles.GetValueOrDefault(r) : null, u.Activo, sucursales);
}

// ───────────────────────── Roles y permisos ─────────────────────────

public sealed record RolDto(Guid Id, string Nombre, string? Descripcion, bool EsSistema, IReadOnlyList<string> Permisos, int Usuarios);

public sealed record GuardarRolDto(string Nombre, string? Descripcion, IReadOnlyList<string> Permisos);

public interface IRolesService
{
    IReadOnlyList<PermisoInfo> CatalogoDePermisos();
    Task<IReadOnlyList<RolDto>> ListarAsync(CancellationToken ct);
    Task<RolDto> CrearAsync(GuardarRolDto dto, CancellationToken ct);
    Task<RolDto> ActualizarAsync(Guid id, GuardarRolDto dto, CancellationToken ct);
    Task EliminarAsync(Guid id, CancellationToken ct);
}

public sealed class RolesService(IAppDbContext db) : IRolesService
{
    public IReadOnlyList<PermisoInfo> CatalogoDePermisos() => Permisos.Catalogo;

    public async Task<IReadOnlyList<RolDto>> ListarAsync(CancellationToken ct)
    {
        var roles = await db.Roles.AsNoTracking().OrderByDescending(r => r.EsSistema).ThenBy(r => r.Nombre).ToListAsync(ct);
        var ids = roles.Select(r => (Guid?)r.Id).ToList();
        var conteo = await db.Usuarios.AsNoTracking().Where(u => ids.Contains(u.RolId))
            .GroupBy(u => u.RolId).Select(g => new { g.Key, Cantidad = g.Count() }).ToListAsync(ct);
        return roles.Select(r => Mapear(r, conteo.FirstOrDefault(c => c.Key == r.Id)?.Cantidad ?? 0)).ToList();
    }

    public async Task<RolDto> CrearAsync(GuardarRolDto dto, CancellationToken ct)
    {
        var rol = Rol.Crear(dto.Nombre, dto.Descripcion, dto.Permisos ?? []);
        await ExigirNombreLibreAsync(rol.Nombre, null, ct);
        db.Roles.Add(rol);
        await db.SaveChangesAsync(ct);
        return Mapear(rol, 0);
    }

    public async Task<RolDto> ActualizarAsync(Guid id, GuardarRolDto dto, CancellationToken ct)
    {
        var rol = await BuscarAsync(id, ct);
        rol.Actualizar(dto.Nombre, dto.Descripcion, dto.Permisos ?? []);
        await ExigirNombreLibreAsync(rol.Nombre, id, ct);
        await db.SaveChangesAsync(ct);
        return Mapear(rol, await db.Usuarios.CountAsync(u => u.RolId == id, ct));
    }

    public async Task EliminarAsync(Guid id, CancellationToken ct)
    {
        var rol = await BuscarAsync(id, ct);
        if (rol.EsSistema) throw ExcepcionDeNegocio.Conflicto($"El rol {Rol.NombreAdministracion} no se puede eliminar.");
        var usuarios = await db.Usuarios.CountAsync(u => u.RolId == id, ct);
        if (usuarios > 0)
            throw ExcepcionDeNegocio.Conflicto($"El rol {rol.Nombre} tiene {usuarios} {(usuarios == 1 ? "usuario" : "usuarios")}. Cámbialos de rol antes de eliminarlo.");
        db.Roles.Remove(rol);
        await db.SaveChangesAsync(ct);
    }

    private async Task<Rol> BuscarAsync(Guid id, CancellationToken ct)
        => await db.Roles.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw ExcepcionDeNegocio.NoEncontrado("el rol");

    private async Task ExigirNombreLibreAsync(string nombre, Guid? excepto, CancellationToken ct)
    {
        var minuscula = nombre.ToLower();
        if (await db.Roles.AnyAsync(r => r.Nombre.ToLower() == minuscula && r.Id != excepto, ct))
            throw ExcepcionDeNegocio.Conflicto($"Ya existe un rol llamado '{nombre}'.");
    }

    private static RolDto Mapear(Rol r, int usuarios) => new(r.Id, r.Nombre, r.Descripcion, r.EsSistema, r.Permisos.ToList(), usuarios);
}
