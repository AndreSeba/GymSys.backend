using Microsoft.EntityFrameworkCore;
using PosGym.Application.Abstracciones;
using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;

namespace PosGym.Application.Catalogo;

// La página que ve el público al escanear el QR: sin sesión, solo lo que conviene mostrar.
public sealed record PlanPublicoDto(string Nombre, string? Descripcion, decimal Precio, string DuracionTexto, string? Imagen, IReadOnlyList<string> Horarios);

public sealed record DisciplinaPublicaDto(string Nombre, string? Descripcion, string? Imagen, int DuracionClaseMinutos, IReadOnlyList<PlanPublicoDto> Planes);

public sealed record TallerPublicoDto(
    string Nombre, string? Descripcion, decimal Precio, string? Imagen, DateOnly FechaInicio, DateOnly? FechaFin, string? DetalleHorario, int? CuposLibres);

public sealed record OfertaPublicaDto(string Nombre, string? Descripcion, string Descuento, DateOnly? Hasta, IReadOnlyList<string> Planes);

public sealed record BannerPublicoDto(string Titulo, string Imagen);

public sealed record PaginaPublicaDto(
    string Gimnasio, string? Logo, string ColorMarca, string Sucursal, string? Direccion, string? Telefono,
    IReadOnlyList<OfertaPublicaDto> Ofertas, IReadOnlyList<DisciplinaPublicaDto> Disciplinas,
    IReadOnlyList<PlanPublicoDto> OtrosPlanes, IReadOnlyList<TallerPublicoDto> Talleres, IReadOnlyList<BannerPublicoDto> Banners);

public interface IPublicoService
{
    Task<PaginaPublicaDto> ObtenerAsync(Guid sucursalId, CancellationToken ct);
}

public sealed class PublicoService(IAppDbContext db, IFechaLocal fecha) : IPublicoService
{
    public async Task<PaginaPublicaDto> ObtenerAsync(Guid sucursalId, CancellationToken ct)
    {
        // Sin sesión no hay filtros de gimnasio ni de sucursal: se filtra a mano por la sucursal pedida.
        var sucursal = await db.Sucursales.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(s => s.Id == sucursalId && s.Activa, ct)
            ?? throw ExcepcionDeNegocio.NoEncontrado("la sucursal");
        var gimnasio = await db.Gimnasios.AsNoTracking().FirstOrDefaultAsync(g => g.Id == sucursal.GimnasioId && g.Activo, ct)
            ?? throw ExcepcionDeNegocio.NoEncontrado("la sucursal");

        var hoy = fecha.Hoy;
        var planes = await db.Planes.IgnoreQueryFilters().AsNoTracking().Include(p => p.Horarios)
            .Where(p => p.SucursalId == sucursalId && p.Activo).ToListAsync(ct);
        var disciplinas = await db.Disciplinas.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.SucursalId == sucursalId && d.Activa).OrderBy(d => d.Nombre).ToListAsync(ct);
        var ofertas = (await db.Ofertas.IgnoreQueryFilters().AsNoTracking().Where(o => o.SucursalId == sucursalId && o.Activa).ToListAsync(ct))
            .Where(o => o.VigenteEn(hoy)).OrderBy(o => o.Hasta ?? DateOnly.MaxValue).ThenBy(o => o.Nombre).ToList();

        var banners = (await db.Banners.IgnoreQueryFilters().AsNoTracking().Where(b => b.SucursalId == sucursalId && b.Activo).OrderBy(b => b.Orden).ToListAsync(ct))
            .Select(b => new BannerPublicoDto(b.Titulo, b.Imagen)).ToList();

        var tallerIds = planes.Where(p => p.EsTaller && p.Cupo != null).Select(p => p.Id).ToList();
        var inscritos = tallerIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await db.Cobros.IgnoreQueryFilters().Where(c => c.SucursalId == sucursalId && !c.Anulado)
                .SelectMany(c => c.Lineas).Where(l => l.PlanId != null && tallerIds.Contains(l.PlanId.Value))
                .GroupBy(l => l.PlanId!.Value).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);

        static PlanPublicoDto Mapear(Plan p) => new(p.Nombre, p.Descripcion, p.Precio, p.DuracionTexto, p.Imagen,
            p.Horarios.OrderBy(h => h.Sesiones.Min(s => s.Orden)).ThenBy(h => h.Sesiones.Min(s => s.Hora)).Select(h => h.Texto).ToList());

        var regulares = planes.Where(p => !p.EsTaller).OrderBy(p => p.Precio).ThenBy(p => p.Nombre).ToList();
        var grupos = disciplinas
            .Select(d => new DisciplinaPublicaDto(d.Nombre, d.Descripcion, d.Imagen, d.DuracionClaseMinutos,
                regulares.Where(p => p.DisciplinaId == d.Id).Select(Mapear).ToList()))
            .Where(d => d.Planes.Count > 0).ToList();
        var activas = disciplinas.Select(d => d.Id).ToHashSet();
        var sueltos = regulares.Where(p => p.DisciplinaId is null || !activas.Contains(p.DisciplinaId.Value)).Select(Mapear).ToList();

        var talleres = planes.Where(p => p is { EsTaller: true, FechaInicio: not null } && (p.FechaFin ?? p.FechaInicio) >= hoy)
            .OrderBy(p => p.FechaInicio).ThenBy(p => p.Nombre)
            .Select(p => new TallerPublicoDto(p.Nombre, p.Descripcion, p.Precio, p.Imagen, p.FechaInicio!.Value, p.FechaFin, p.DetalleHorario,
                p.Cupo is { } c ? Math.Max(0, c - inscritos.GetValueOrDefault(p.Id)) : null))
            .ToList();

        var nombres = planes.ToDictionary(p => p.Id, p => p.Nombre);
        var publicas = ofertas.Select(o => new OfertaPublicaDto(o.Nombre, o.Descripcion,
            o.Tipo == TipoDescuento.Porcentaje ? $"{o.Valor:0.##}% de descuento" : $"Bs {o.Valor:0.##} de descuento", o.Hasta,
            o.PlanIds.Where(nombres.ContainsKey).Select(i => nombres[i]).ToList())).ToList();

        return new PaginaPublicaDto(gimnasio.Nombre, gimnasio.Logo, gimnasio.ColorMarca, sucursal.Nombre,
            sucursal.Direccion ?? gimnasio.Direccion, sucursal.Telefono ?? gimnasio.Telefono, publicas, grupos, sueltos, talleres, banners);
    }
}
