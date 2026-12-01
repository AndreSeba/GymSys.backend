using Microsoft.EntityFrameworkCore;
using PosGym.Application.Abstracciones;
using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;

namespace PosGym.Application.Catalogo;

public sealed record BannerDto(Guid Id, string Titulo, string Imagen, int Orden, bool Activo);

// Imagen = null al editar: se deja la que tiene.
public sealed record GuardarBannerDto(string Titulo, string? Imagen);

public sealed record OrdenarBannersDto(IReadOnlyList<Guid> Ids);

public interface IBannersService
{
    Task<IReadOnlyList<BannerDto>> ListarAsync(CancellationToken ct);
    Task<BannerDto> CrearAsync(GuardarBannerDto dto, CancellationToken ct);
    Task<BannerDto> ActualizarAsync(Guid id, GuardarBannerDto dto, CancellationToken ct);
    Task<BannerDto> CambiarEstadoAsync(Guid id, bool activo, CancellationToken ct);
    Task OrdenarAsync(IReadOnlyList<Guid> ids, CancellationToken ct);
    Task EliminarAsync(Guid id, CancellationToken ct);
}

public sealed class BannersService(IAppDbContext db) : IBannersService
{
    public async Task<IReadOnlyList<BannerDto>> ListarAsync(CancellationToken ct)
        => (await db.Banners.AsNoTracking().OrderBy(b => b.Orden).ThenBy(b => b.Titulo).ToListAsync(ct)).Select(Mapear).ToList();

    public async Task<BannerDto> CrearAsync(GuardarBannerDto dto, CancellationToken ct)
    {
        if (await db.Banners.CountAsync(ct) >= Banner.MaximoPorSucursal)
            throw ExcepcionDeNegocio.Conflicto($"Una sucursal puede tener hasta {Banner.MaximoPorSucursal} banners.");
        var orden = await db.Banners.AnyAsync(ct) ? await db.Banners.MaxAsync(b => b.Orden, ct) + 1 : 0;
        var banner = Banner.Crear(dto.Titulo, dto.Imagen, orden);
        db.Banners.Add(banner);
        await db.SaveChangesAsync(ct);
        return Mapear(banner);
    }

    public async Task<BannerDto> ActualizarAsync(Guid id, GuardarBannerDto dto, CancellationToken ct)
    {
        var banner = await BuscarAsync(id, ct);
        banner.Actualizar(dto.Titulo, dto.Imagen);
        await db.SaveChangesAsync(ct);
        return Mapear(banner);
    }

    public async Task<BannerDto> CambiarEstadoAsync(Guid id, bool activo, CancellationToken ct)
    {
        var banner = await BuscarAsync(id, ct);
        banner.CambiarEstado(activo);
        await db.SaveChangesAsync(ct);
        return Mapear(banner);
    }

    public async Task OrdenarAsync(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        var banners = await db.Banners.ToListAsync(ct);
        for (var i = 0; i < ids.Count; i++)
            banners.FirstOrDefault(b => b.Id == ids[i])?.CambiarOrden(i);
        await db.SaveChangesAsync(ct);
    }

    public async Task EliminarAsync(Guid id, CancellationToken ct)
    {
        db.Banners.Remove(await BuscarAsync(id, ct));
        await db.SaveChangesAsync(ct);
    }

    private async Task<Banner> BuscarAsync(Guid id, CancellationToken ct)
        => await db.Banners.FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw ExcepcionDeNegocio.NoEncontrado("el banner");

    private static BannerDto Mapear(Banner b) => new(b.Id, b.Titulo, b.Imagen, b.Orden, b.Activo);
}
