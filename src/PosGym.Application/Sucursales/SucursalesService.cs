using PosGym.Application.Abstracciones;
using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace PosGym.Application.Sucursales;

public sealed record SucursalDto(Guid Id, string Nombre, string? Direccion, string? Telefono, bool Activa);

// CopiarCatalogoDe (solo al crear): copia las disciplinas, planes con sus horarios y productos (con el stock en cero)
// de esa sucursal, para no armar todo de cero.
public sealed record GuardarSucursalDto(string Nombre, string? Direccion, string? Telefono, Guid? CopiarCatalogoDe = null);

public interface ISucursalesService
{
    // Todas las del gimnasio, también las desactivadas (para administrarlas).
    Task<IReadOnlyList<SucursalDto>> ListarAsync(CancellationToken ct);
    Task<SucursalDto> CrearAsync(GuardarSucursalDto dto, CancellationToken ct);
    Task<SucursalDto> ActualizarAsync(Guid id, GuardarSucursalDto dto, CancellationToken ct);
    Task<SucursalDto> CambiarEstadoAsync(Guid id, bool activa, CancellationToken ct);
}

public sealed class SucursalesService(IAppDbContext db, IFechaLocal fecha) : ISucursalesService
{
    public async Task<IReadOnlyList<SucursalDto>> ListarAsync(CancellationToken ct)
        => (await db.Sucursales.AsNoTracking().OrderByDescending(s => s.Activa).ThenBy(s => s.CreadoEn).ThenBy(s => s.Nombre).ToListAsync(ct))
            .Select(Mapear).ToList();

    public async Task<SucursalDto> CrearAsync(GuardarSucursalDto dto, CancellationToken ct)
    {
        var sucursal = Sucursal.Crear(dto.Nombre, dto.Direccion, dto.Telefono, fecha.Ahora);
        await ExigirNombreLibreAsync(sucursal.Nombre, null, ct);

        // Si algo falla al copiar, no queda la sucursal a medias.
        await db.EnTransaccionAsync(async t =>
        {
            db.Sucursales.Add(sucursal);
            if (dto.CopiarCatalogoDe is { } origenId) await CopiarCatalogoAsync(origenId, sucursal.Id, t);
            await db.SaveChangesAsync(t);
            return true;
        }, ct);
        return Mapear(sucursal);
    }

    public async Task<SucursalDto> ActualizarAsync(Guid id, GuardarSucursalDto dto, CancellationToken ct)
    {
        var sucursal = await BuscarAsync(id, ct);
        sucursal.ActualizarDatos(dto.Nombre, dto.Direccion, dto.Telefono);
        await ExigirNombreLibreAsync(sucursal.Nombre, id, ct);
        await db.SaveChangesAsync(ct);
        return Mapear(sucursal);
    }

    public async Task<SucursalDto> CambiarEstadoAsync(Guid id, bool activa, CancellationToken ct)
    {
        var sucursal = await BuscarAsync(id, ct);
        if (!activa && sucursal.Activa)
        {
            if (!await db.Sucursales.AnyAsync(s => s.Id != id && s.Activa, ct))
                throw ExcepcionDeNegocio.Conflicto("Tiene que quedar al menos una sucursal activa.");
            if (await db.TurnosCaja.IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales).AnyAsync(t => t.SucursalId == id && t.CerradoEn == null, ct))
                throw ExcepcionDeNegocio.Conflicto($"La caja de {sucursal.Nombre} está abierta. Ciérrala antes de desactivar la sucursal.");
        }
        sucursal.CambiarEstado(activa);
        await db.SaveChangesAsync(ct);
        return Mapear(sucursal);
    }

    // Las copias llevan SucursalId puesto: así el DbContext no las manda a la sucursal de la sesión.
    private async Task CopiarCatalogoAsync(Guid origenId, Guid destinoId, CancellationToken ct)
    {
        if (!await db.Sucursales.AnyAsync(s => s.Id == origenId, ct)) throw ExcepcionDeNegocio.NoEncontrado("la sucursal de origen");
        var todas = FiltrosDeDatos.TodasLasSucursales;

        var disciplinas = await db.Disciplinas.IgnoreQueryFilters(todas).AsNoTracking().Where(d => d.SucursalId == origenId).ToListAsync(ct);
        var copiaDe = new Dictionary<Guid, Disciplina>();
        foreach (var disciplina in disciplinas)
        {
            var copia = disciplina.Copiar();
            copia.SucursalId = destinoId;
            copiaDe[disciplina.Id] = copia;
            db.Disciplinas.Add(copia);
        }

        var planes = await db.Planes.IgnoreQueryFilters(todas).AsNoTracking().Include(p => p.Horarios).Where(p => p.SucursalId == origenId).ToListAsync(ct);
        foreach (var plan in planes)
        {
            var copia = plan.Copiar(plan.DisciplinaId is { } d && copiaDe.TryGetValue(d, out var disciplinaCopia) ? disciplinaCopia.Id : null);
            copia.SucursalId = destinoId;
            db.Planes.Add(copia);
        }

        var productos = await db.Productos.IgnoreQueryFilters(todas).AsNoTracking().Where(p => p.SucursalId == origenId).ToListAsync(ct);
        foreach (var producto in productos)
        {
            var copia = producto.Copiar();
            copia.SucursalId = destinoId;
            db.Productos.Add(copia);
        }
    }

    private async Task<Sucursal> BuscarAsync(Guid id, CancellationToken ct)
        => await db.Sucursales.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw ExcepcionDeNegocio.NoEncontrado("la sucursal");

    private async Task ExigirNombreLibreAsync(string nombre, Guid? excepto, CancellationToken ct)
    {
        var minuscula = nombre.ToLower();
        if (await db.Sucursales.AnyAsync(s => s.Nombre.ToLower() == minuscula && s.Id != excepto, ct))
            throw ExcepcionDeNegocio.Conflicto($"Ya existe una sucursal llamada '{nombre}'.");
    }

    internal static SucursalDto Mapear(Sucursal s) => new(s.Id, s.Nombre, s.Direccion, s.Telefono, s.Activa);
}
