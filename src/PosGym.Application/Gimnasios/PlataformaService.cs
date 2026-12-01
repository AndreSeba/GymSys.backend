using PosGym.Application.Abstracciones;
using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace PosGym.Application.Gimnasios;

public sealed record GimnasioResumenDto(Guid Id, string Nombre, bool Activo, DateTimeOffset CreadoEn, int Alumnos, int Usuarios, DateTimeOffset? UltimoCobro);

public sealed record AltaGimnasioDto(string Nombre, string AdminNombre, string AdminNombreUsuario, string AdminEmail, string AdminContrasena);

// Panel del superadministrador (dueño de la plataforma): ve y da de alta gimnasios.
// Es lo único que cruza gimnasios a propósito; por eso no usa las tablas filtradas por gimnasio.
public interface IPlataformaService
{
    Task<IReadOnlyList<GimnasioResumenDto>> GimnasiosAsync(CancellationToken ct);
    Task<GimnasioResumenDto> AltaAsync(AltaGimnasioDto dto, CancellationToken ct);
    Task CambiarEstadoAsync(Guid id, bool activo, CancellationToken ct);
}

public sealed class PlataformaService(IAppDbContext db, IHasherContrasenas hasher, IFechaLocal fecha, IConsultasPlataforma consultas) : IPlataformaService
{
    public Task<IReadOnlyList<GimnasioResumenDto>> GimnasiosAsync(CancellationToken ct) => consultas.ResumenGimnasiosAsync(ct);

    public async Task<GimnasioResumenDto> AltaAsync(AltaGimnasioDto dto, CancellationToken ct)
    {
        UsuariosService.ValidarContrasena(dto.AdminContrasena, dto.AdminNombreUsuario?.Trim());
        var gimnasio = Gimnasio.Crear(dto.Nombre, fecha.Ahora);
        // Todo gimnasio nace con sus dos roles (Administración y Caja); el primer usuario es de Administración.
        var roles = Rol.Predeterminados(gimnasio.Id);
        var admin = Usuario.CrearDeGimnasio(gimnasio.Id, roles.First(r => r.EsSistema).Id, dto.AdminNombre, dto.AdminNombreUsuario, dto.AdminEmail, hasher.Hashear(dto.AdminContrasena));
        if (await db.Usuarios.AnyAsync(u => u.NombreUsuario == admin.NombreUsuario || u.Email == admin.Email, ct))
            throw ExcepcionDeNegocio.Conflicto("Ya existe un usuario con ese nombre de usuario o correo.");

        // ... y con su sucursal "Principal" (el gimnasio siempre tiene al menos una; después se agregan más).
        var principal = Sucursal.Crear(Sucursal.NombrePrincipal, null, null, fecha.Ahora);
        principal.GimnasioId = gimnasio.Id;

        db.Gimnasios.Add(gimnasio);
        db.Sucursales.Add(principal);
        db.Roles.AddRange(roles);
        db.Usuarios.Add(admin);
        await db.SaveChangesAsync(ct);
        return new GimnasioResumenDto(gimnasio.Id, gimnasio.Nombre, gimnasio.Activo, gimnasio.CreadoEn, 0, 1, null);
    }

    public async Task CambiarEstadoAsync(Guid id, bool activo, CancellationToken ct)
    {
        var gimnasio = await db.Gimnasios.FirstOrDefaultAsync(g => g.Id == id, ct) ?? throw ExcepcionDeNegocio.NoEncontrado("el gimnasio");
        gimnasio.CambiarEstado(activo);
        await db.SaveChangesAsync(ct);
    }
}

// Consultas que leen datos de todos los gimnasios. La implementación tiene que saltar el filtro por gimnasio
// de forma explícita; por eso vive aparte y solo la usa el panel de plataforma.
public interface IConsultasPlataforma
{
    Task<IReadOnlyList<GimnasioResumenDto>> ResumenGimnasiosAsync(CancellationToken ct);
}
