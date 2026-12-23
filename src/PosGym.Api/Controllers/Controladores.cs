using PosGym.Api.Seguridad;
using PosGym.Application.Alumnos;
using PosGym.Application.Auth;
using PosGym.Application.Caja;
using PosGym.Application.Catalogo;
using PosGym.Application.Cobros;
using PosGym.Application.Gimnasios;
using PosGym.Application.Importacion;
using PosGym.Application.Reportes;
using PosGym.Application.Sucursales;
using PosGym.Domain.Entidades;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using P = PosGym.Domain.Entidades.Permisos;

namespace PosGym.Api.Controllers;

// Controladores delgados: reciben, delegan al caso de uso y devuelven. Cada acción declara qué permiso exige
// ([Permiso(A, B)] = A o B). Las reglas de negocio y algún permiso fino (por ejemplo, descuentos) van en Application.

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService auth) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    public Task<SesionDto> Login(LoginDto dto, CancellationToken ct) => auth.LoginAsync(dto, ct);

    [Authorize]
    [HttpGet("yo")]
    public Task<UsuarioSesionDto> Yo(CancellationToken ct) => auth.YoAsync(ct);
}

[ApiController]
[Route("api/inicio")]
public sealed class InicioController(IInicioService inicio) : ControllerBase
{
    [HttpGet, Permiso(P.InicioVer)]
    public Task<InicioDto> Obtener(CancellationToken ct) => inicio.ObtenerAsync(ct);
}

// La campanita: planes que se acabaron y deudas que hay que cobrar hoy.
[ApiController]
[Route("api/notificaciones")]
public sealed class NotificacionesController(INotificacionesService notificaciones) : ControllerBase
{
    [HttpGet, Permiso(P.CobrosCrear, P.AlumnosVer, P.VentasVer)]
    public Task<IReadOnlyList<NotificacionDto>> Obtener(CancellationToken ct) => notificaciones.ObtenerAsync(ct);
}

[ApiController]
[Route("api/alumnos")]
public sealed class AlumnosController(IAlumnosService alumnos) : ControllerBase
{
    // Cobrar también necesita buscar al alumno.
    [HttpGet, Permiso(P.AlumnosVer, P.CobrosCrear)]
    public Task<IReadOnlyList<AlumnoDto>> Buscar([FromQuery] string? q, [FromQuery] EstadoMembresia? estado, [FromQuery] bool inactivos, CancellationToken ct)
        => alumnos.BuscarAsync(q, estado, inactivos, ct);

    [HttpGet("{id:guid}"), Permiso(P.AlumnosVer, P.CobrosCrear)]
    public Task<AlumnoFichaDto> Obtener(Guid id, CancellationToken ct) => alumnos.ObtenerAsync(id, ct);

    // Desde Cobrar se puede registrar a un alumno nuevo al momento.
    [HttpPost, Permiso(P.AlumnosEditar, P.CobrosCrear)]
    public Task<AlumnoDto> Crear(GuardarAlumnoDto dto, CancellationToken ct) => alumnos.CrearAsync(dto, ct);

    [HttpPut("{id:guid}"), Permiso(P.AlumnosEditar)]
    public Task<AlumnoDto> Actualizar(Guid id, GuardarAlumnoDto dto, CancellationToken ct) => alumnos.ActualizarAsync(id, dto, ct);

    [HttpPut("{id:guid}/estado"), Permiso(P.AlumnosEditar)]
    public Task<AlumnoDto> CambiarEstado(Guid id, CambiarEstadoDto dto, CancellationToken ct) => alumnos.CambiarEstadoAsync(id, dto.Activo, ct);

    // "Dejó esta disciplina": oculta una vigencia vencida que ya no sigue (no borra el historial).
    [HttpPut("{id:guid}/dejar-disciplina"), Permiso(P.AlumnosEditar)]
    public Task<AlumnoDto> DejarDisciplina(Guid id, DejarDisciplinaDto dto, CancellationToken ct) => alumnos.DejarDisciplinaAsync(id, dto.DisciplinaId, ct);

    [HttpDelete("{id:guid}"), Permiso(P.AlumnosEliminar)]
    public async Task<IActionResult> Eliminar(Guid id, CancellationToken ct)
    {
        await alumnos.EliminarAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/importacion")]
public sealed class ImportacionController(IImportacionService importacion) : ControllerBase
{
    // Devuelve las hojas del archivo como texto; la web asigna las columnas y después llama a /alumnos.
    [HttpPost("archivo"), Permiso(P.AlumnosImportar), RequestSizeLimit(6_000_000)]
    public ActionResult<PlanillaDto> LeerArchivo(IFormFile archivo)
    {
        if (archivo is null || archivo.Length == 0) return BadRequest(new ProblemDetails { Title = "Archivo vacío", Detail = "Elige un archivo de Excel o CSV." });
        if (archivo.Length > 5_000_000) return BadRequest(new ProblemDetails { Title = "Archivo muy grande", Detail = "El archivo pasa de 5 MB." });
        using var contenido = archivo.OpenReadStream();
        return importacion.LeerArchivo(contenido, archivo.FileName);
    }

    // Confirmar = false: solo simula y devuelve qué pasaría con cada fila.
    [HttpPost("alumnos"), Permiso(P.AlumnosImportar), RequestSizeLimit(4_000_000)]
    public Task<ResultadoImportacionDto> Alumnos(ImportarAlumnosDto dto, CancellationToken ct) => importacion.ImportarAlumnosAsync(dto, ct);
}

[ApiController]
[Route("api/planes")]
public sealed class PlanesController(IPlanesService planes) : ControllerBase
{
    [HttpGet, Permiso(P.CobrosCrear, P.CatalogoEditar, P.StockReponer, P.AlumnosVer, P.AlumnosImportar, P.VentasVer, P.InicioVer, P.CajaOperar)]
    public Task<IReadOnlyList<PlanDto>> Listar([FromQuery] bool inactivos, CancellationToken ct) => planes.ListarAsync(inactivos, ct);

    [HttpPost, Permiso(P.CatalogoEditar)]
    public Task<PlanDto> Crear(GuardarPlanDto dto, CancellationToken ct) => planes.CrearAsync(dto, ct);

    [HttpPut("{id:guid}"), Permiso(P.CatalogoEditar)]
    public Task<PlanDto> Actualizar(Guid id, GuardarPlanDto dto, CancellationToken ct) => planes.ActualizarAsync(id, dto, ct);

    [HttpPut("{id:guid}/imagen"), Permiso(P.CatalogoEditar), RequestSizeLimit(400_000)]
    public Task<PlanDto> CambiarImagen(Guid id, ImagenDto dto, CancellationToken ct) => planes.CambiarImagenAsync(id, dto.DataUrl, ct);

    [HttpPut("{id:guid}/estado"), Permiso(P.CatalogoEditar)]
    public Task<PlanDto> CambiarEstado(Guid id, CambiarEstadoDto dto, CancellationToken ct) => planes.CambiarEstadoAsync(id, dto.Activo, ct);

    [HttpDelete("{id:guid}"), Permiso(P.CatalogoEditar)]
    public async Task<IActionResult> Eliminar(Guid id, CancellationToken ct)
    {
        await planes.EliminarAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/disciplinas")]
public sealed class DisciplinasController(IDisciplinasService disciplinas) : ControllerBase
{
    [HttpGet, Permiso(P.CobrosCrear, P.CatalogoEditar, P.StockReponer, P.AlumnosVer, P.AlumnosImportar, P.VentasVer, P.InicioVer, P.CajaOperar)]
    public Task<IReadOnlyList<DisciplinaDto>> Listar([FromQuery] bool inactivas, CancellationToken ct) => disciplinas.ListarAsync(inactivas, ct);

    [HttpPost, Permiso(P.CatalogoEditar)]
    public Task<DisciplinaDto> Crear(GuardarDisciplinaDto dto, CancellationToken ct) => disciplinas.CrearAsync(dto, ct);

    [HttpPut("{id:guid}"), Permiso(P.CatalogoEditar)]
    public Task<DisciplinaDto> Actualizar(Guid id, GuardarDisciplinaDto dto, CancellationToken ct) => disciplinas.ActualizarAsync(id, dto, ct);

    [HttpPut("{id:guid}/imagen"), Permiso(P.CatalogoEditar), RequestSizeLimit(400_000)]
    public Task<DisciplinaDto> CambiarImagen(Guid id, ImagenDto dto, CancellationToken ct) => disciplinas.CambiarImagenAsync(id, dto.DataUrl, ct);

    [HttpPut("{id:guid}/estado"), Permiso(P.CatalogoEditar)]
    public Task<DisciplinaDto> CambiarEstado(Guid id, CambiarEstadoDto dto, CancellationToken ct) => disciplinas.CambiarEstadoAsync(id, dto.Activo, ct);

    [HttpDelete("{id:guid}"), Permiso(P.CatalogoEditar)]
    public async Task<IActionResult> Eliminar(Guid id, CancellationToken ct)
    {
        await disciplinas.EliminarAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/productos")]
public sealed class ProductosController(IProductosService productos) : ControllerBase
{
    [HttpGet, Permiso(P.CobrosCrear, P.CatalogoEditar, P.StockReponer, P.AlumnosVer, P.AlumnosImportar, P.VentasVer, P.InicioVer, P.CajaOperar)]
    public Task<IReadOnlyList<ProductoDto>> Listar([FromQuery] bool inactivos, CancellationToken ct) => productos.ListarAsync(inactivos, ct);

    [HttpPost, Permiso(P.CatalogoEditar)]
    public Task<ProductoDto> Crear(GuardarProductoDto dto, CancellationToken ct) => productos.CrearAsync(dto, ct);

    [HttpPut("{id:guid}"), Permiso(P.CatalogoEditar)]
    public Task<ProductoDto> Actualizar(Guid id, GuardarProductoDto dto, CancellationToken ct) => productos.ActualizarAsync(id, dto, ct);

    [HttpPut("{id:guid}/estado"), Permiso(P.CatalogoEditar)]
    public Task<ProductoDto> CambiarEstado(Guid id, CambiarEstadoDto dto, CancellationToken ct) => productos.CambiarEstadoAsync(id, dto.Activo, ct);

    // La foto llega ya achicada desde el navegador; el tope de tamaño lo pone el dominio.
    [HttpPut("{id:guid}/imagen"), Permiso(P.CatalogoEditar), RequestSizeLimit(400_000)]
    public Task<ProductoDto> CambiarImagen(Guid id, ImagenDto dto, CancellationToken ct) => productos.CambiarImagenAsync(id, dto.DataUrl, ct);

    [HttpPost("{id:guid}/reponer"), Permiso(P.StockReponer)]
    public Task<ProductoDto> Reponer(Guid id, ReponerStockDto dto, CancellationToken ct) => productos.ReponerStockAsync(id, dto.Cantidad, ct);

    [HttpDelete("{id:guid}"), Permiso(P.CatalogoEditar)]
    public async Task<IActionResult> Eliminar(Guid id, CancellationToken ct)
    {
        await productos.EliminarAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/caja")]
public sealed class CajaController(ICajaService caja) : ControllerBase
{
    // 204 sin contenido = no hay caja abierta. (Cobrar lo consulta para saber si puede cobrar.)
    [HttpGet("actual"), Permiso(P.CajaOperar, P.CobrosCrear, P.CajaEgresos)]
    public async Task<ActionResult<TurnoCajaDto>> Actual(CancellationToken ct)
        => await caja.TurnoAbiertoAsync(ct) is { } turno ? turno : NoContent();

    [HttpPost("abrir"), Permiso(P.CajaOperar)]
    public Task<TurnoCajaDto> Abrir(AbrirCajaDto dto, CancellationToken ct) => caja.AbrirAsync(dto, ct);

    [HttpPost("cerrar"), Permiso(P.CajaOperar)]
    public Task<TurnoCajaDto> Cerrar(CerrarCajaDto dto, CancellationToken ct) => caja.CerrarAsync(dto, ct);

    [HttpGet("historial"), Permiso(P.CajaOperar, P.VentasVer)]
    public Task<IReadOnlyList<TurnoCajaDto>> Historial([FromQuery] int cantidad = 30, CancellationToken ct = default) => caja.HistorialAsync(cantidad, ct);

    [HttpGet("{id:guid}/reporte"), Permiso(P.CajaOperar, P.VentasVer)]
    public Task<ReporteTurnoDto> Reporte(Guid id, CancellationToken ct) => caja.ReporteAsync(id, ct);

    // Sin turnoId: los egresos del turno abierto.
    [HttpGet("egresos"), Permiso(P.CajaOperar, P.CajaEgresos, P.VentasVer)]
    public Task<IReadOnlyList<EgresoDto>> Egresos([FromQuery] Guid? turnoId, CancellationToken ct) => caja.EgresosAsync(turnoId, ct);

    [HttpPost("egresos"), Permiso(P.CajaEgresos)]
    public Task<EgresoDto> RegistrarEgreso(RegistrarEgresoDto dto, CancellationToken ct) => caja.RegistrarEgresoAsync(dto, ct);

    [HttpPut("egresos/{id:guid}/anular"), Permiso(P.CajaEgresos)]
    public Task<EgresoDto> AnularEgreso(Guid id, CancellationToken ct) => caja.AnularEgresoAsync(id, ct);
}

[ApiController]
[Route("api/cobros")]
public sealed class CobrosController(ICobrosService cobros) : ControllerBase
{
    [HttpPost, Permiso(P.CobrosCrear)]
    public Task<TicketDto> Cobrar(NuevoCobroDto dto, CancellationToken ct) => cobros.CobrarAsync(dto, ct);

    // Abre el ticket quien trabaja con cobros: cobrar, caja, ventas, anular, facturas o la ficha del alumno.
    [HttpGet("{id:guid}/ticket"), Permiso(P.CobrosCrear, P.CajaOperar, P.VentasVer, P.CobrosAnular, P.FacturasGestionar, P.AlumnosVer)]
    public Task<TicketDto> Ticket(Guid id, CancellationToken ct) => cobros.TicketAsync(id, ct);

    [HttpGet, Permiso(P.CajaOperar, P.VentasVer)]
    public Task<IReadOnlyList<CobroResumenDto>> DelDia([FromQuery] DateOnly? dia, CancellationToken ct) => cobros.DelDiaAsync(dia, ct);

    // Deudas pendientes (de un alumno o de todos): las ve quien cobra o revisa pagos.
    [HttpGet("deudas"), Permiso(P.CobrosCrear, P.VentasVer, P.AlumnosVer)]
    public Task<IReadOnlyList<DeudaDto>> Deudas([FromQuery] Guid? alumnoId, CancellationToken ct) => cobros.DeudasAsync(alumnoId, ct);

    [HttpPut("{id:guid}/pagara-el"), Permiso(P.CobrosDeuda, P.CobrosCrear)]
    public async Task<IActionResult> FijarFechaDePago(Guid id, FechaDePagoDto dto, CancellationToken ct)
    {
        await cobros.FijarFechaDePagoAsync(id, dto, ct);
        return NoContent();
    }

    // Borrar una deuda sin pagar (avisó y no volvió): la puede borrar quien deja deudas o quien anula cobros.
    [HttpPut("{id:guid}/borrar-deuda"), Permiso(P.CobrosDeuda, P.CobrosAnular)]
    public Task<TicketDto> BorrarDeuda(Guid id, AnularCobroDto dto, CancellationToken ct) => cobros.BorrarDeudaAsync(id, dto, ct);

    [HttpGet("historial"), Permiso(P.VentasVer)]
    public Task<HistorialVentasDto> Historial([FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta, [FromQuery] MedioDePago? medio,
        [FromQuery] string? estado, [FromQuery] string? q, CancellationToken ct)
        => cobros.HistorialAsync(new FiltroVentasDto(desde, hasta, medio, estado, q), ct);

    // Anular: solo cobros del turno abierto (lo controla el dominio).
    [HttpPut("{id:guid}/anular"), Permiso(P.CobrosAnular)]
    public Task<TicketDto> Anular(Guid id, AnularCobroDto dto, CancellationToken ct) => cobros.AnularAsync(id, dto, ct);

    [HttpGet("pendientes-factura"), Permiso(P.FacturasGestionar)]
    public Task<IReadOnlyList<PendienteFacturaDto>> PendientesDeFactura(CancellationToken ct) => cobros.PendientesDeFacturaAsync(ct);

    [HttpPut("{id:guid}/factura"), Permiso(P.FacturasGestionar)]
    public async Task<IActionResult> RegistrarFactura(Guid id, RegistrarFacturaDto dto, CancellationToken ct)
    {
        await cobros.RegistrarFacturaAsync(id, dto, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/negocio")]
public sealed class NegocioController(IAjustesNegocioService negocio) : ControllerBase
{
    // Logo, color y tema: los necesita cualquier usuario del gimnasio para pintar la app.
    [HttpGet("apariencia"), Authorize(Policy = Politicas.Gimnasio)]
    public Task<AparienciaDto> Apariencia(CancellationToken ct) => negocio.AparienciaAsync(ct);

    [HttpGet, Permiso(P.AjustesNegocio)]
    public Task<AjustesNegocioDto> Obtener(CancellationToken ct) => negocio.ObtenerAsync(ct);

    [HttpPut("datos"), Permiso(P.AjustesNegocio)]
    public Task<AjustesNegocioDto> Datos(DatosNegocioDto dto, CancellationToken ct) => negocio.GuardarDatosAsync(dto, ct);

    [HttpPut("apariencia"), Permiso(P.AjustesNegocio), RequestSizeLimit(400_000)]
    public Task<AjustesNegocioDto> GuardarApariencia(AparienciaDto dto, CancellationToken ct) => negocio.GuardarAparienciaAsync(dto, ct);

    [HttpPut("comprobante"), Permiso(P.AjustesNegocio)]
    public Task<AjustesNegocioDto> Comprobante(ComprobanteDto dto, CancellationToken ct) => negocio.GuardarComprobanteAsync(dto, ct);
}

[ApiController]
[Route("api/usuarios")]
[Permiso(P.UsuariosGestionar)]
public sealed class UsuariosController(IUsuariosService usuarios) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<UsuarioDto>> Listar(CancellationToken ct) => usuarios.ListarAsync(ct);

    [HttpPost]
    public Task<UsuarioDto> Crear(CrearUsuarioDto dto, CancellationToken ct) => usuarios.CrearAsync(dto, ct);

    [HttpPut("{id:guid}")]
    public Task<UsuarioDto> Actualizar(Guid id, ActualizarUsuarioDto dto, CancellationToken ct) => usuarios.ActualizarAsync(id, dto, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Eliminar(Guid id, CancellationToken ct)
    {
        await usuarios.EliminarAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/sucursales")]
[Permiso(P.SucursalesGestionar)]
public sealed class SucursalesController(ISucursalesService sucursales) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<SucursalDto>> Listar(CancellationToken ct) => sucursales.ListarAsync(ct);

    [HttpPost]
    public Task<SucursalDto> Crear(GuardarSucursalDto dto, CancellationToken ct) => sucursales.CrearAsync(dto, ct);

    [HttpPut("{id:guid}")]
    public Task<SucursalDto> Actualizar(Guid id, GuardarSucursalDto dto, CancellationToken ct) => sucursales.ActualizarAsync(id, dto, ct);

    [HttpPut("{id:guid}/estado")]
    public Task<SucursalDto> CambiarEstado(Guid id, CambiarEstadoDto dto, CancellationToken ct) => sucursales.CambiarEstadoAsync(id, dto.Activo, ct);
}

[ApiController]
[Route("api/roles")]
[Permiso(P.UsuariosGestionar)]
public sealed class RolesController(IRolesService roles) : ControllerBase
{
    [HttpGet("permisos")]
    public IReadOnlyList<PermisoInfo> Permisos() => roles.CatalogoDePermisos();

    [HttpGet]
    public Task<IReadOnlyList<RolDto>> Listar(CancellationToken ct) => roles.ListarAsync(ct);

    [HttpPost]
    public Task<RolDto> Crear(GuardarRolDto dto, CancellationToken ct) => roles.CrearAsync(dto, ct);

    [HttpPut("{id:guid}")]
    public Task<RolDto> Actualizar(Guid id, GuardarRolDto dto, CancellationToken ct) => roles.ActualizarAsync(id, dto, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Eliminar(Guid id, CancellationToken ct)
    {
        await roles.EliminarAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/plataforma")]
[Authorize(Policy = Politicas.SuperAdmin)]
public sealed class PlataformaController(IPlataformaService plataforma) : ControllerBase
{
    [HttpGet("gimnasios")]
    public Task<IReadOnlyList<GimnasioResumenDto>> Gimnasios(CancellationToken ct) => plataforma.GimnasiosAsync(ct);

    [HttpPost("gimnasios")]
    public Task<GimnasioResumenDto> Alta(AltaGimnasioDto dto, CancellationToken ct) => plataforma.AltaAsync(dto, ct);

    [HttpPut("gimnasios/{id:guid}/estado")]
    public async Task<IActionResult> CambiarEstado(Guid id, CambiarEstadoDto dto, CancellationToken ct)
    {
        await plataforma.CambiarEstadoAsync(id, dto.Activo, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/ofertas")]
public sealed class OfertasController(IOfertasService ofertas) : ControllerBase
{
    // La caja necesita ver las vigentes para proponer el descuento; editar es del catálogo.
    [HttpGet, Permiso(P.CobrosCrear, P.CatalogoEditar, P.CajaOperar)]
    public Task<IReadOnlyList<OfertaDto>> Listar([FromQuery] bool soloVigentes, CancellationToken ct) => ofertas.ListarAsync(soloVigentes, ct);

    [HttpPost, Permiso(P.CatalogoEditar)]
    public Task<OfertaDto> Crear(GuardarOfertaDto dto, CancellationToken ct) => ofertas.CrearAsync(dto, ct);

    [HttpPut("{id:guid}"), Permiso(P.CatalogoEditar)]
    public Task<OfertaDto> Actualizar(Guid id, GuardarOfertaDto dto, CancellationToken ct) => ofertas.ActualizarAsync(id, dto, ct);

    [HttpPut("{id:guid}/estado"), Permiso(P.CatalogoEditar)]
    public Task<OfertaDto> CambiarEstado(Guid id, CambiarEstadoDto dto, CancellationToken ct) => ofertas.CambiarEstadoAsync(id, dto.Activo, ct);

    [HttpDelete("{id:guid}"), Permiso(P.CatalogoEditar)]
    public async Task<IActionResult> Eliminar(Guid id, CancellationToken ct)
    {
        await ofertas.EliminarAsync(id, ct);
        return NoContent();
    }
}

// Lo que ve el público al escanear el QR (sin iniciar sesión).
[ApiController]
[Route("api/publico")]
public sealed class PublicoController(IPublicoService publico) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("{sucursalId:guid}")]
    public Task<PaginaPublicaDto> Pagina(Guid sucursalId, CancellationToken ct) => publico.ObtenerAsync(sucursalId, ct);
}

[ApiController]
[Route("api/banners")]
public sealed class BannersController(IBannersService banners) : ControllerBase
{
    [HttpGet, Permiso(P.CatalogoEditar)]
    public Task<IReadOnlyList<BannerDto>> Listar(CancellationToken ct) => banners.ListarAsync(ct);

    [HttpPost, Permiso(P.CatalogoEditar), RequestSizeLimit(1_500_000)]
    public Task<BannerDto> Crear(GuardarBannerDto dto, CancellationToken ct) => banners.CrearAsync(dto, ct);

    [HttpPut("{id:guid}"), Permiso(P.CatalogoEditar), RequestSizeLimit(1_500_000)]
    public Task<BannerDto> Actualizar(Guid id, GuardarBannerDto dto, CancellationToken ct) => banners.ActualizarAsync(id, dto, ct);

    [HttpPut("{id:guid}/estado"), Permiso(P.CatalogoEditar)]
    public Task<BannerDto> CambiarEstado(Guid id, CambiarEstadoDto dto, CancellationToken ct) => banners.CambiarEstadoAsync(id, dto.Activo, ct);

    [HttpPut("orden"), Permiso(P.CatalogoEditar)]
    public async Task<IActionResult> Ordenar(OrdenarBannersDto dto, CancellationToken ct)
    {
        await banners.OrdenarAsync(dto.Ids ?? [], ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}"), Permiso(P.CatalogoEditar)]
    public async Task<IActionResult> Eliminar(Guid id, CancellationToken ct)
    {
        await banners.EliminarAsync(id, ct);
        return NoContent();
    }
}
