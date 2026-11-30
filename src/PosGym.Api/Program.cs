using System.Text;
using System.Text.Json.Serialization;
using PosGym.Api.Errores;
using PosGym.Api.Seguridad;
using PosGym.Application;
using PosGym.Application.Abstracciones;
using PosGym.Infrastructure;
using PosGym.Infrastructure.Persistencia;
using PosGym.Infrastructure.Servicios;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});
builder.Services.AddOpenApi();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ISesionActual, SesionDesdeToken>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddExceptionHandler<ManejadorDeErrores>();
builder.Services.AddProblemDetails();

var jwt = builder.Configuration.GetSection(JwtOpciones.Seccion).Get<JwtOpciones>() ?? new JwtOpciones();
if (jwt.SecretKey.Length < 32)
    throw new InvalidOperationException("Falta 'Jwt:SecretKey' (mínimo 32 caracteres). En desarrollo: dotnet user-secrets set \"Jwt:SecretKey\" \"...\" --project src/PosGym.Api");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        // Sin renombrar claims: "sub", "name", "rol" y "gimnasio" llegan tal cual los emite EmisorJwt.
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SecretKey)),
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = "name",
        };
        // Un token bien firmado no alcanza: el usuario y su gimnasio tienen que seguir existiendo y activos.
        // Así, suspender un gimnasio o desactivar a alguien corta el acceso al instante (no a las 12 h), y una
        // sesión de una base anterior no queda "viva" apuntando a datos que ya no existen.
        o.Events = new JwtBearerEvents
        {
            OnTokenValidated = async contexto =>
            {
                var principal = contexto.Principal!;
                if (!Guid.TryParse(principal.FindFirst("sub")?.Value, out var usuarioId))
                {
                    contexto.Fail("Token sin usuario.");
                    return;
                }
                var gimnasioId = Guid.TryParse(principal.FindFirst(ClaimsPosGym.Gimnasio)?.Value, out var g) ? g : (Guid?)null;
                var acceso = await contexto.HttpContext.RequestServices.GetRequiredService<PosGym.Application.Auth.IAuthService>()
                    .AccesoVigenteAsync(usuarioId, gimnasioId, contexto.HttpContext.RequestAborted);
                if (acceso is null)
                {
                    contexto.Fail("La sesión ya no es válida.");
                    return;
                }
                // Los permisos y las sucursales no viajan en el token: se leen de la base en cada pedido. Si se los cambian, aplica al instante.
                var claims = acceso.Permisos.Select(p => new System.Security.Claims.Claim(ClaimsPosGym.Permiso, p))
                    .Concat(acceso.Sucursales.Select(s => new System.Security.Claims.Claim(ClaimsPosGym.Sucursal, s.ToString())))
                    .ToList();
                if (acceso.VeTodasLasSucursales) claims.Add(new System.Security.Claims.Claim(ClaimsPosGym.TodasLasSucursales, "true"));
                principal.AddIdentity(new System.Security.Claims.ClaimsIdentity(claims));
            },
        };
    });
builder.Services.AddAuthorization(Politicas.Agregar);
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider, ProveedorPoliticasPermiso>();

// Orígenes de la web permitidos (la web y la API están en dominios distintos). Varios, separados por coma.
var origenes = (builder.Configuration["Cors:Origenes"] ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
{
    if (origenes.Length > 0) p.WithOrigins(origenes).AllowAnyHeader().AllowAnyMethod();
}));

var app = builder.Build();

// Migra la base al arrancar: siempre en desarrollo y en producción solo si Despliegue:MigrarAlArrancar = true.
// Los datos demo se cargan únicamente si DatosDemo:Activar = true (en una base vacía).
if (app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Despliegue:MigrarAlArrancar"))
{
    await using var ambito = app.Services.CreateAsyncScope();
    var db = ambito.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await ambito.ServiceProvider.GetRequiredService<DatosDemo>().CargarSiHaceFaltaAsync(CancellationToken.None);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(o => o.Title = "POS Gym API");
}

app.UseExceptionHandler(_ => { });
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/api/salud", () => Results.Ok(new { estado = "ok" })).AllowAnonymous();

app.Run();
