using PosGym.Application.Abstracciones;
using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace PosGym.Application.Catalogo;

public sealed record PlanDto(
    Guid Id, string Nombre, string? Descripcion, decimal Precio, int DuracionCantidad, UnidadDuracion DuracionUnidad, string DuracionTexto, bool Activo,
    Guid? DisciplinaId, string? DisciplinaNombre, IReadOnlyList<HorarioDto> Horarios,
    string? Imagen, bool EsTaller, DateOnly? FechaInicio, DateOnly? FechaFin, string? DetalleHorario, int? Cupo, int Inscritos);

public sealed record GuardarPlanDto(
    string Nombre, string? Descripcion, decimal Precio, int DuracionCantidad, UnidadDuracion DuracionUnidad,
    Guid? DisciplinaId = null, IReadOnlyList<GuardarHorarioDto>? Horarios = null,
    bool EsTaller = false, DateOnly? FechaInicio = null, DateOnly? FechaFin = null, string? DetalleHorario = null, int? Cupo = null);

public sealed record ProductoDto(Guid Id, string Nombre, string? Categoria, decimal Precio, bool Activo, bool ControlaStock, int Stock, bool Agotado, bool StockBajo, string? Imagen);

public sealed record GuardarProductoDto(string Nombre, decimal Precio, string? Categoria, bool ControlaStock, int Stock);

public sealed record ImagenDto(string? DataUrl);

public sealed record ReponerStockDto(int Cantidad);

public sealed record CambiarEstadoDto(bool Activo);

public interface IPlanesService
{
    Task<IReadOnlyList<PlanDto>> ListarAsync(bool incluirInactivos, CancellationToken ct);
    Task<PlanDto> CrearAsync(GuardarPlanDto dto, CancellationToken ct);
    Task<PlanDto> ActualizarAsync(Guid id, GuardarPlanDto dto, CancellationToken ct);
    Task<PlanDto> CambiarEstadoAsync(Guid id, bool activo, CancellationToken ct);
    Task<PlanDto> CambiarImagenAsync(Guid id, string? dataUrl, CancellationToken ct);
    Task EliminarAsync(Guid id, CancellationToken ct);
}

public interface IProductosService
{
    Task<IReadOnlyList<ProductoDto>> ListarAsync(bool incluirInactivos, CancellationToken ct);
    Task<ProductoDto> CrearAsync(GuardarProductoDto dto, CancellationToken ct);
    Task<ProductoDto> ActualizarAsync(Guid id, GuardarProductoDto dto, CancellationToken ct);
    Task<ProductoDto> CambiarEstadoAsync(Guid id, bool activo, CancellationToken ct);
    Task<ProductoDto> CambiarImagenAsync(Guid id, string? dataUrl, CancellationToken ct);
    Task<ProductoDto> ReponerStockAsync(Guid id, int cantidad, CancellationToken ct);
    Task EliminarAsync(Guid id, CancellationToken ct);
}

public sealed class PlanesService(IAppDbContext db) : IPlanesService
{
    public async Task<IReadOnlyList<PlanDto>> ListarAsync(bool incluirInactivos, CancellationToken ct)
    {
        var planes = await db.Planes.AsNoTracking().Include(p => p.Horarios)
            .Where(p => incluirInactivos || p.Activo)
            .ToListAsync(ct);
        var disciplinas = await NombresDisciplinasAsync(db, ct);
        var inscritos = await InscritosAsync(db, planes.Where(p => p.EsTaller).Select(p => p.Id).ToList(), ct);
        return planes.Select(p => Mapear(p, disciplinas, inscritos))
            .OrderByDescending(p => p.Activo).ThenBy(p => p.DisciplinaNombre is null).ThenBy(p => p.DisciplinaNombre).ThenBy(p => p.Precio).ThenBy(p => p.Nombre)
            .ToList();
    }

    public async Task<PlanDto> CrearAsync(GuardarPlanDto dto, CancellationToken ct)
    {
        var plan = Plan.Crear(dto.Nombre, dto.Descripcion, dto.Precio, dto.DuracionCantidad, dto.DuracionUnidad, dto.DisciplinaId);
        plan.DefinirHorarios(Horarios.Convertir(dto.Horarios));
        plan.DefinirTaller(dto.EsTaller, dto.FechaInicio, dto.FechaFin, dto.DetalleHorario, dto.Cupo);
        await ValidarAsync(plan, ct);
        db.Planes.Add(plan);
        await db.SaveChangesAsync(ct);
        return await MapearUnoAsync(plan, ct);
    }

    public async Task<PlanDto> ActualizarAsync(Guid id, GuardarPlanDto dto, CancellationToken ct)
    {
        var plan = await BuscarAsync(id, ct);
        plan.Actualizar(dto.Nombre, dto.Descripcion, dto.Precio, dto.DuracionCantidad, dto.DuracionUnidad, dto.DisciplinaId);
        plan.DefinirHorarios(Horarios.Convertir(dto.Horarios));
        plan.DefinirTaller(dto.EsTaller, dto.FechaInicio, dto.FechaFin, dto.DetalleHorario, dto.Cupo);
        await ValidarAsync(plan, ct);
        await db.SaveChangesAsync(ct);
        return await MapearUnoAsync(plan, ct);
    }

    public async Task<PlanDto> CambiarEstadoAsync(Guid id, bool activo, CancellationToken ct)
    {
        var plan = await BuscarAsync(id, ct);
        plan.CambiarEstado(activo);
        // Al reactivar, sus horarios vuelven a contar para los choques.
        if (activo) await ValidarAsync(plan, ct);
        await db.SaveChangesAsync(ct);
        return await MapearUnoAsync(plan, ct);
    }

    // Un plan que ya se vendió queda en los tickets y el historial: no se borra, se desactiva.
    public async Task EliminarAsync(Guid id, CancellationToken ct)
    {
        var plan = await BuscarAsync(id, ct);
        if (await db.Cobros.SelectMany(c => c.Lineas).AnyAsync(l => l.PlanId == id, ct))
            throw ExcepcionDeNegocio.Conflicto($"El plan {plan.Nombre} ya se vendió. Desactívalo para que no aparezca en caja.");
        db.Planes.Remove(plan);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PlanDto> CambiarImagenAsync(Guid id, string? dataUrl, CancellationToken ct)
    {
        var plan = await BuscarAsync(id, ct);
        plan.CambiarImagen(dataUrl);
        await db.SaveChangesAsync(ct);
        return await MapearUnoAsync(plan, ct);
    }

    private async Task<PlanDto> MapearUnoAsync(Plan plan, CancellationToken ct)
        => Mapear(plan, await NombresDisciplinasAsync(db, ct), await InscritosAsync(db, [plan.Id], ct));

    // Cuántos cobros vigentes (no anulados) tiene cada plan: sirve para el cupo de los talleres.
    internal static async Task<Dictionary<Guid, int>> InscritosAsync(IAppDbContext db, IReadOnlyCollection<Guid> planIds, CancellationToken ct)
    {
        if (planIds.Count == 0) return [];
        return await db.Cobros.Where(c => !c.Anulado).SelectMany(c => c.Lineas)
            .Where(l => l.PlanId != null && planIds.Contains(l.PlanId.Value))
            .GroupBy(l => l.PlanId!.Value).Select(g => new { g.Key, N = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.N, ct);
    }

    private async Task ValidarAsync(Plan plan, CancellationToken ct)
    {
        var minuscula = plan.Nombre.ToLower();
        if (await db.Planes.AnyAsync(p => p.Nombre.ToLower() == minuscula && p.Id != plan.Id, ct))
            throw ExcepcionDeNegocio.Conflicto($"Ya existe un plan llamado '{plan.Nombre}'.");

        if (plan.DisciplinaId is not { } disciplinaId) return;
        var disciplina = await db.Disciplinas.AsNoTracking().FirstOrDefaultAsync(d => d.Id == disciplinaId, ct)
            ?? throw ExcepcionDeNegocio.NoEncontrado("la disciplina");
        await Horarios.ExigirSinChoquesAsync(db, disciplina, plan, ct);
    }

    private async Task<Plan> BuscarAsync(Guid id, CancellationToken ct)
        => await db.Planes.Include(p => p.Horarios).FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw ExcepcionDeNegocio.NoEncontrado("el plan");

    internal static Task<Dictionary<Guid, string>> NombresDisciplinasAsync(IAppDbContext db, CancellationToken ct)
        // De todas las sucursales: la membresía de una alumna puede ser de una disciplina de otro local.
        => db.Disciplinas.IgnoreQueryFilters(FiltrosDeDatos.TodasLasSucursales).AsNoTracking().ToDictionaryAsync(d => d.Id, d => d.Nombre, ct);

    internal static PlanDto Mapear(Plan p, IReadOnlyDictionary<Guid, string> disciplinas, IReadOnlyDictionary<Guid, int> inscritos)
        => new(p.Id, p.Nombre, p.Descripcion, p.Precio, p.DuracionCantidad, p.DuracionUnidad, p.DuracionTexto, p.Activo,
            p.DisciplinaId, p.DisciplinaId is { } d ? disciplinas.GetValueOrDefault(d) : null,
            p.Horarios.OrderBy(h => h.Sesiones.Min(s => s.Orden)).ThenBy(h => h.Sesiones.Min(s => s.Hora)).Select(Horarios.Mapear).ToList(),
            p.Imagen, p.EsTaller, p.FechaInicio, p.FechaFin, p.DetalleHorario, p.Cupo, inscritos.GetValueOrDefault(p.Id));
}

public sealed class ProductosService(IAppDbContext db) : IProductosService
{
    public async Task<IReadOnlyList<ProductoDto>> ListarAsync(bool incluirInactivos, CancellationToken ct)
    {
        var productos = await db.Productos.AsNoTracking()
            .Where(p => incluirInactivos || p.Activo)
            .OrderByDescending(p => p.Activo).ThenBy(p => p.Categoria).ThenBy(p => p.Nombre)
            .ToListAsync(ct);
        return productos.Select(Mapear).ToList();
    }

    public async Task<ProductoDto> CrearAsync(GuardarProductoDto dto, CancellationToken ct)
    {
        var producto = Producto.Crear(dto.Nombre, dto.Precio, dto.Categoria);
        producto.AjustarStock(dto.ControlaStock, dto.Stock);
        await ExigirNombreLibreAsync(producto.Nombre, null, ct);
        db.Productos.Add(producto);
        await db.SaveChangesAsync(ct);
        return Mapear(producto);
    }

    public async Task<ProductoDto> ActualizarAsync(Guid id, GuardarProductoDto dto, CancellationToken ct)
    {
        var producto = await BuscarAsync(id, ct);
        producto.Actualizar(dto.Nombre, dto.Precio, dto.Categoria);
        producto.AjustarStock(dto.ControlaStock, dto.Stock);
        await ExigirNombreLibreAsync(producto.Nombre, id, ct);
        await db.SaveChangesAsync(ct);
        return Mapear(producto);
    }

    public async Task<ProductoDto> CambiarImagenAsync(Guid id, string? dataUrl, CancellationToken ct)
    {
        var producto = await BuscarAsync(id, ct);
        producto.CambiarImagen(dataUrl);
        await db.SaveChangesAsync(ct);
        return Mapear(producto);
    }

    public async Task<ProductoDto> ReponerStockAsync(Guid id, int cantidad, CancellationToken ct)
    {
        var producto = await BuscarAsync(id, ct);
        producto.ReponerStock(cantidad);
        await db.SaveChangesAsync(ct);
        return Mapear(producto);
    }

    public async Task<ProductoDto> CambiarEstadoAsync(Guid id, bool activo, CancellationToken ct)
    {
        var producto = await BuscarAsync(id, ct);
        producto.CambiarEstado(activo);
        await db.SaveChangesAsync(ct);
        return Mapear(producto);
    }

    public async Task EliminarAsync(Guid id, CancellationToken ct)
    {
        var producto = await BuscarAsync(id, ct);
        if (await db.Cobros.SelectMany(c => c.Lineas).AnyAsync(l => l.ProductoId == id, ct))
            throw ExcepcionDeNegocio.Conflicto($"{producto.Nombre} ya se vendió. Desactívalo para que no aparezca en caja.");
        db.Productos.Remove(producto);
        await db.SaveChangesAsync(ct);
    }

    private async Task<Producto> BuscarAsync(Guid id, CancellationToken ct)
        => await db.Productos.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw ExcepcionDeNegocio.NoEncontrado("el producto");

    private async Task ExigirNombreLibreAsync(string nombre, Guid? excepto, CancellationToken ct)
    {
        var minuscula = nombre.ToLower();
        if (await db.Productos.AnyAsync(p => p.Nombre.ToLower() == minuscula && p.Id != excepto, ct))
            throw ExcepcionDeNegocio.Conflicto($"Ya existe un producto llamado '{nombre}'.");
    }

    internal static ProductoDto Mapear(Producto p)
        => new(p.Id, p.Nombre, p.Categoria, p.Precio, p.Activo, p.ControlaStock, p.Stock, p.Agotado,
            p.ControlaStock && p.Stock <= Producto.StockBajo, p.Imagen);
}
