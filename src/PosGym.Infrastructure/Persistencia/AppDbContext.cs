using PosGym.Application.Abstracciones;
using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace PosGym.Infrastructure.Persistencia;

public class AppDbContext(DbContextOptions<AppDbContext> options, ISesionActual sesion) : DbContext(options), IAppDbContext
{
    public const string Esquema = "posgym";

    // La configuración de Postgres en un solo lugar (inyección de dependencias y herramientas de migración).
    public static DbContextOptionsBuilder Configurar(DbContextOptionsBuilder opciones, string cadena)
        => opciones
            .UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__ef_migraciones", Esquema))
            .UseSnakeCaseNamingConvention();

    public DbSet<Gimnasio> Gimnasios => Set<Gimnasio>();
    public DbSet<Sucursal> Sucursales => Set<Sucursal>();
    public DbSet<UsuarioSucursal> UsuariosSucursales => Set<UsuarioSucursal>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Rol> Roles => Set<Rol>();
    public DbSet<Alumno> Alumnos => Set<Alumno>();
    public DbSet<Plan> Planes => Set<Plan>();
    public DbSet<Disciplina> Disciplinas => Set<Disciplina>();
    public DbSet<Oferta> Ofertas => Set<Oferta>();
    public DbSet<Banner> Banners => Set<Banner>();
    public DbSet<Membresia> Membresias => Set<Membresia>();
    public DbSet<PeriodoImportado> PeriodosImportados => Set<PeriodoImportado>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<TurnoCaja> TurnosCaja => Set<TurnoCaja>();
    public DbSet<Cobro> Cobros => Set<Cobro>();
    public DbSet<EgresoCaja> EgresosCaja => Set<EgresoCaja>();

    // EF lo evalúa en cada consulta: cada pedido ve solo su gimnasio. Sin gimnasio en sesión, no ve nada.
    private Guid? GimnasioIdActual => sesion.GimnasioId;

    // Lo mismo con la sucursal: en el modo "todas" (solo lectura, rol Administración) se ven todas las del gimnasio;
    // si no, solo la sucursal de la sesión. Sin sucursal en sesión, no se ve nada.
    private Guid? SucursalIdActual => sesion.SucursalId;
    private bool ModoTodasLasSucursales => sesion.ModoTodasLasSucursales;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(12, 2);
        // Los enums se guardan como texto: la base se entiende sola (y un enum reordenado no rompe datos).
        configurationBuilder.Properties<TemaApariencia>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<UnidadDuracion>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<MedioDePago>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TipoDescuento>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TipoLinea>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TipoEgreso>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Esquema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        var aplicarFiltro = typeof(AppDbContext).GetMethod(nameof(AplicarFiltroPorGimnasio),
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var aplicarFiltroSucursal = typeof(AppDbContext).GetMethod(nameof(AplicarFiltroPorSucursal),
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        foreach (var tipo in modelBuilder.Model.GetEntityTypes().Select(e => e.ClrType)
                     .Where(t => typeof(IPerteneceAGimnasio).IsAssignableFrom(t)))
        {
            aplicarFiltro.MakeGenericMethod(tipo).Invoke(this, [modelBuilder]);
            if (typeof(IPerteneceASucursal).IsAssignableFrom(tipo))
                aplicarFiltroSucursal.MakeGenericMethod(tipo).Invoke(this, [modelBuilder]);
        }
    }

    // Filtros con nombre: así un caso de uso puede saltarse el de sucursal (IgnoreQueryFilters([...])) sin tocar el de gimnasio.
    private void AplicarFiltroPorGimnasio<T>(ModelBuilder modelBuilder) where T : class, IPerteneceAGimnasio
        => modelBuilder.Entity<T>().HasQueryFilter(FiltrosDeDatos.Gimnasio, e => e.GimnasioId == GimnasioIdActual);

    private void AplicarFiltroPorSucursal<T>(ModelBuilder modelBuilder) where T : class, IPerteneceASucursal
        => modelBuilder.Entity<T>().HasQueryFilter(FiltrosDeDatos.Sucursal, e => ModoTodasLasSucursales || e.SucursalId == SucursalIdActual);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AsignarGimnasio();
        AsignarSucursal();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        AsignarGimnasio();
        AsignarSucursal();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    // Igual que con el gimnasio: al insertar se completa la sucursal de la sesión (hay que estar en una, no en "todas")
    // y después no se puede mover un registro a otra sucursal. Solo la crea con otra sucursal quien ya la trae puesta
    // (copiar un catálogo a una sucursal nueva, o los datos demo).
    private void AsignarSucursal()
    {
        foreach (var entrada in ChangeTracker.Entries<IPerteneceASucursal>())
        {
            if (entrada.State == EntityState.Added)
            {
                if (entrada.Entity.SucursalId == Guid.Empty) entrada.Entity.SucursalId = sesion.ExigirSucursal();
            }
            else if (entrada.State == EntityState.Modified && entrada.Property(e => e.SucursalId).IsModified)
            {
                throw new InvalidOperationException("No se puede mover un registro a otra sucursal.");
            }
        }
    }

    // Los servicios nunca fijan GimnasioId: se completa aquí al insertar y no se puede cambiar después.
    // Así ningún caso de uso puede escribir, ni por error, en el gimnasio de otro.
    private void AsignarGimnasio()
    {
        foreach (var entrada in ChangeTracker.Entries<IPerteneceAGimnasio>())
        {
            if (entrada.State == EntityState.Added)
            {
                if (entrada.Entity.GimnasioId == Guid.Empty)
                    entrada.Entity.GimnasioId = sesion.GimnasioId
                        ?? throw new ExcepcionDeNegocio("La sesión no tiene un gimnasio asociado.", TipoError.Prohibido);
                else if (sesion.GimnasioId is { } actual && entrada.Entity.GimnasioId != actual)
                    throw new InvalidOperationException("No se puede crear un registro en otro gimnasio.");
            }
            else if (entrada.State == EntityState.Modified && entrada.Property(e => e.GimnasioId).IsModified)
            {
                throw new InvalidOperationException("No se puede mover un registro a otro gimnasio.");
            }
        }
    }

    public async Task<T> EnTransaccionAsync<T>(Func<CancellationToken, Task<T>> trabajo, CancellationToken ct)
    {
        if (Database.CurrentTransaction is not null) return await trabajo(ct);

        await using var transaccion = await Database.BeginTransactionAsync(ct);
        var resultado = await trabajo(ct);
        await transaccion.CommitAsync(ct);
        return resultado;
    }

    public async Task BloquearTurnoAsync(Guid turnoId, CancellationToken ct)
    {
        if (Database.CurrentTransaction is null)
            throw new InvalidOperationException("El bloqueo del turno solo tiene sentido dentro de una transacción.");
        await Database.ExecuteSqlAsync($"SELECT 1 FROM posgym.turnos_caja WHERE id = {turnoId} FOR UPDATE", ct);
    }
}
