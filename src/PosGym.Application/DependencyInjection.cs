using PosGym.Application.Alumnos;
using PosGym.Application.Auth;
using PosGym.Application.Caja;
using PosGym.Application.Catalogo;
using PosGym.Application.Cobros;
using PosGym.Application.Gimnasios;
using PosGym.Application.Importacion;
using PosGym.Application.Reportes;
using PosGym.Application.Sucursales;
using Microsoft.Extensions.DependencyInjection;

namespace PosGym.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAlumnosService, AlumnosService>();
        services.AddScoped<IPlanesService, PlanesService>();
        services.AddScoped<IDisciplinasService, DisciplinasService>();
        services.AddScoped<IProductosService, ProductosService>();
        services.AddScoped<IOfertasService, OfertasService>();
        services.AddScoped<IBannersService, BannersService>();
        services.AddScoped<IPublicoService, PublicoService>();
        services.AddScoped<ICajaService, CajaService>();
        services.AddScoped<ICobrosService, CobrosService>();
        services.AddScoped<IInicioService, InicioService>();
        services.AddScoped<INotificacionesService, NotificacionesService>();
        services.AddScoped<IAjustesNegocioService, AjustesNegocioService>();
        services.AddScoped<IUsuariosService, UsuariosService>();
        services.AddScoped<IRolesService, RolesService>();
        services.AddScoped<IPlataformaService, PlataformaService>();
        services.AddScoped<IImportacionService, ImportacionService>();
        services.AddScoped<ISucursalesService, SucursalesService>();
        return services;
    }
}
