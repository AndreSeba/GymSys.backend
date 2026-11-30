using PosGym.Application.Abstracciones;
using PosGym.Application.Gimnasios;
using PosGym.Infrastructure.Persistencia;
using PosGym.Infrastructure.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace PosGym.Infrastructure;

public static class DependencyInjection
{
    public const string NombreConexion = "PosGymDb";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuracion)
    {
        var cadena = configuracion.GetConnectionString(NombreConexion);
        if (string.IsNullOrWhiteSpace(cadena))
            throw new InvalidOperationException(
                $"Falta la cadena de conexión '{NombreConexion}'. En desarrollo: dotnet user-secrets set \"ConnectionStrings:{NombreConexion}\" \"Host=localhost;Port=5432;Database=posgym_dev;Username=postgres;Password=...\" --project src/PosGym.Api");

        services.AddDbContext<AppDbContext>(o => AppDbContext.Configurar(o, cadena));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<INumeradorCobros, NumeradorCobros>();
        services.AddSingleton<PosGym.Application.Importacion.ILectorPlanillas, Servicios.LectorPlanillas>();
        services.AddScoped<IConsultasPlataforma, ConsultasPlataforma>();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IFechaLocal, FechaLocalBolivia>();
        services.AddSingleton<IHasherContrasenas, HasherBCrypt>();
        services.AddSingleton<IEmisorTokens, EmisorJwt>();
        services.Configure<JwtOpciones>(configuracion.GetSection(JwtOpciones.Seccion));
        services.Configure<DatosDemoOpciones>(configuracion.GetSection(DatosDemoOpciones.Seccion));
        services.AddScoped<DatosDemo>();
        return services;
    }
}
