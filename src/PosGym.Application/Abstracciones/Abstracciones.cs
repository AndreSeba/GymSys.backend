using PosGym.Domain.Comun;
using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace PosGym.Application.Abstracciones;

// Acceso a datos que necesitan los casos de uso. Las entidades que implementan IPerteneceAGimnasio
// ya vienen filtradas por el gimnasio de la sesión (lo garantiza la implementación).
public interface IAppDbContext
{
    DbSet<Gimnasio> Gimnasios { get; }
    DbSet<Sucursal> Sucursales { get; }
    DbSet<UsuarioSucursal> UsuariosSucursales { get; }
    DbSet<Usuario> Usuarios { get; }
    DbSet<Rol> Roles { get; }
    DbSet<Alumno> Alumnos { get; }
    DbSet<Plan> Planes { get; }
    DbSet<Disciplina> Disciplinas { get; }
    DbSet<Oferta> Ofertas { get; }
    DbSet<Banner> Banners { get; }
    DbSet<Membresia> Membresias { get; }
    DbSet<PeriodoImportado> PeriodosImportados { get; }
    DbSet<Producto> Productos { get; }
    DbSet<TurnoCaja> TurnosCaja { get; }
    DbSet<Cobro> Cobros { get; }
    DbSet<EgresoCaja> EgresosCaja { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);

    // Ejecuta todo en una transacción: si algo falla, no queda nada a medias.
    Task<T> EnTransaccionAsync<T>(Func<CancellationToken, Task<T>> trabajo, CancellationToken ct);

    // Bloquea la fila del turno hasta el fin de la transacción: un cobro y el cierre de caja no se pisan.
    Task BloquearTurnoAsync(Guid turnoId, CancellationToken ct);
}

// Siguiente número de cobro de la sucursal, atómico (dos cajas a la vez nunca repiten número).
public interface INumeradorCobros
{
    Task<int> SiguienteAsync(Guid sucursalId, CancellationToken ct);
}

// Nombres de los filtros globales del DbContext. El de gimnasio no se salta nunca desde los casos de uso;
// el de sucursal sí, a propósito, donde algo es del gimnasio entero (por ejemplo la ficha de una alumna compartida).
public static class FiltrosDeDatos
{
    public const string Gimnasio = "Gimnasio";
    public const string Sucursal = "Sucursal";

    // Para IgnoreQueryFilters: ve todas las sucursales del gimnasio (el filtro por gimnasio sigue activo).
    public static readonly string[] TodasLasSucursales = [Sucursal];
}

// Quién hace el pedido. En la API sale del token.
public interface ISesionActual
{
    Guid? UsuarioId { get; }
    string Nombre { get; }
    Guid? GimnasioId { get; }
    bool EsSuperAdmin { get; }
    // Sucursal en la que trabaja en este pedido (cabecera X-Sucursal, o la primera que tiene). null = ninguna, o modo "todas".
    Guid? SucursalId { get; }
    // Puede usar todas las sucursales (rol Administración) y pidió verlas juntas: solo lectura, no se escribe en ninguna.
    bool ModoTodasLasSucursales { get; }
    // Las sucursales activas que puede usar. Con el rol Administración, todas.
    IReadOnlyCollection<Guid> Sucursales { get; }
    bool VeTodasLasSucursales { get; }
    // Permisos vigentes del usuario (se leen de su rol en cada pedido: un cambio de rol aplica al instante).
    IReadOnlyCollection<string> Permisos { get; }
}

public static class SesionActualExtensiones
{
    public static Guid ExigirUsuario(this ISesionActual sesion)
        => sesion.UsuarioId ?? throw new ExcepcionDeNegocio("Inicia sesión para continuar.", TipoError.NoAutorizado);

    public static Guid ExigirGimnasio(this ISesionActual sesion)
        => sesion.GimnasioId ?? throw new ExcepcionDeNegocio("La sesión no tiene un gimnasio asociado.", TipoError.Prohibido);

    // Para todo lo que escribe (cobrar, abrir caja, crear planes...): hay que estar en UNA sucursal, no en "todas".
    public static Guid ExigirSucursal(this ISesionActual sesion)
        => sesion.SucursalId ?? throw new ExcepcionDeNegocio(
            sesion.ModoTodasLasSucursales ? "Estás viendo todas las sucursales. Elige una sucursal para hacer esto." : "Tu usuario no tiene una sucursal asignada. Pídele a administración que te asigne una.",
            TipoError.Conflicto);

    public static bool Tiene(this ISesionActual sesion, string permiso) => sesion.Permisos.Contains(permiso);

    public static void ExigirPermiso(this ISesionActual sesion, string permiso, string accion)
    {
        if (!sesion.Tiene(permiso)) throw new ExcepcionDeNegocio($"Tu rol no permite {accion}.", TipoError.Prohibido);
    }
}

// Fecha y hora en la zona del gimnasio (Bolivia). "Hoy" no es el día UTC.
public interface IFechaLocal
{
    DateTimeOffset Ahora { get; }
    DateOnly Hoy { get; }
    // Rango [desde, hasta) en UTC que cubre ese día local completo.
    (DateTimeOffset Desde, DateTimeOffset Hasta) RangoDelDia(DateOnly dia);
}

public interface IHasherContrasenas
{
    string Hashear(string contrasena);
    bool Verificar(string contrasena, string hash);
}

public interface IEmisorTokens
{
    (string Token, DateTimeOffset ExpiraEn) Emitir(Usuario usuario);
}
