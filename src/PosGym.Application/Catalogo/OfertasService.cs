using Microsoft.EntityFrameworkCore;
using PosGym.Application.Abstracciones;
using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;

namespace PosGym.Application.Catalogo;

public sealed record OfertaDto(
    Guid Id, string Nombre, string? Descripcion, TipoDescuento Tipo, decimal Valor, DateOnly? Desde, DateOnly? Hasta,
    bool Activa, bool Vigente, IReadOnlyList<Guid> PlanIds);

public sealed record GuardarOfertaDto(
    string Nombre, string? Descripcion, TipoDescuento Tipo, decimal Valor, DateOnly? Desde, DateOnly? Hasta, IReadOnlyList<Guid>? PlanIds);

public interface IOfertasService
{
    Task<IReadOnlyList<OfertaDto>> ListarAsync(bool soloVigentes, CancellationToken ct);
    Task<OfertaDto> CrearAsync(GuardarOfertaDto dto, CancellationToken ct);
    Task<OfertaDto> ActualizarAsync(Guid id, GuardarOfertaDto dto, CancellationToken ct);
    Task<OfertaDto> CambiarEstadoAsync(Guid id, bool activa, CancellationToken ct);
    Task EliminarAsync(Guid id, CancellationToken ct);
}

public sealed class OfertasService(IAppDbContext db, IFechaLocal fecha) : IOfertasService
{
    public async Task<IReadOnlyList<OfertaDto>> ListarAsync(bool soloVigentes, CancellationToken ct)
    {
        var hoy = fecha.Hoy;
        var ofertas = await db.Ofertas.AsNoTracking().ToListAsync(ct);
        return ofertas.Where(o => !soloVigentes || o.VigenteEn(hoy))
            .OrderByDescending(o => o.VigenteEn(hoy)).ThenBy(o => o.Nombre)
            .Select(o => Mapear(o, hoy)).ToList();
    }

    public async Task<OfertaDto> CrearAsync(GuardarOfertaDto dto, CancellationToken ct)
    {
        var oferta = Oferta.Crear(dto.Nombre, dto.Descripcion, dto.Tipo, dto.Valor, dto.Desde, dto.Hasta, dto.PlanIds);
        await ValidarAsync(oferta, ct);
        db.Ofertas.Add(oferta);
        await db.SaveChangesAsync(ct);
        return Mapear(oferta, fecha.Hoy);
    }

    public async Task<OfertaDto> ActualizarAsync(Guid id, GuardarOfertaDto dto, CancellationToken ct)
    {
        var oferta = await BuscarAsync(id, ct);
        oferta.Actualizar(dto.Nombre, dto.Descripcion, dto.Tipo, dto.Valor, dto.Desde, dto.Hasta, dto.PlanIds);
        await ValidarAsync(oferta, ct);
        await db.SaveChangesAsync(ct);
        return Mapear(oferta, fecha.Hoy);
    }

    public async Task<OfertaDto> CambiarEstadoAsync(Guid id, bool activa, CancellationToken ct)
    {
        var oferta = await BuscarAsync(id, ct);
        oferta.CambiarEstado(activa);
        await db.SaveChangesAsync(ct);
        return Mapear(oferta, fecha.Hoy);
    }

    // Los cobros guardan el descuento aplicado, no la oferta: borrarla no cambia el historial.
    public async Task EliminarAsync(Guid id, CancellationToken ct)
    {
        db.Ofertas.Remove(await BuscarAsync(id, ct));
        await db.SaveChangesAsync(ct);
    }

    private async Task<Oferta> BuscarAsync(Guid id, CancellationToken ct)
        => await db.Ofertas.FirstOrDefaultAsync(o => o.Id == id, ct) ?? throw ExcepcionDeNegocio.NoEncontrado("la oferta");

    private async Task ValidarAsync(Oferta oferta, CancellationToken ct)
    {
        var minuscula = oferta.Nombre.ToLower();
        if (await db.Ofertas.AnyAsync(o => o.Nombre.ToLower() == minuscula && o.Id != oferta.Id, ct))
            throw ExcepcionDeNegocio.Conflicto($"Ya existe una oferta llamada '{oferta.Nombre}'.");
        if (oferta.PlanIds.Count > 0)
        {
            var ids = oferta.PlanIds;
            var existentes = await db.Planes.CountAsync(p => ids.Contains(p.Id), ct);
            if (existentes != ids.Count) throw new ExcepcionDeNegocio("Alguno de los planes elegidos no existe en esta sucursal.");
        }
    }

    internal static OfertaDto Mapear(Oferta o, DateOnly hoy)
        => new(o.Id, o.Nombre, o.Descripcion, o.Tipo, o.Valor, o.Desde, o.Hasta, o.Activa, o.VigenteEn(hoy), o.PlanIds);
}
