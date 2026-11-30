using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using PosGym.Application.Abstracciones;
using PosGym.Domain.Entidades;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace PosGym.Infrastructure.Servicios;

internal sealed class HasherBCrypt : IHasherContrasenas
{
    private const int Costo = 11;

    public string Hashear(string contrasena) => BCrypt.Net.BCrypt.HashPassword(contrasena, Costo);

    public bool Verificar(string contrasena, string hash)
    {
        try { return BCrypt.Net.BCrypt.Verify(contrasena, hash); }
        catch (BCrypt.Net.SaltParseException) { return false; }
    }
}

// Bolivia no tiene horario de verano: UTC-4 todo el año. Se usa la zona IANA para no depender de eso.
internal sealed class FechaLocalBolivia(TimeProvider reloj) : IFechaLocal
{
    private static readonly TimeZoneInfo Zona = TimeZoneInfo.FindSystemTimeZoneById("America/La_Paz");

    public DateTimeOffset Ahora => reloj.GetUtcNow();

    public DateOnly Hoy => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), Zona).DateTime);

    public (DateTimeOffset Desde, DateTimeOffset Hasta) RangoDelDia(DateOnly dia)
    {
        var inicioLocal = dia.ToDateTime(TimeOnly.MinValue);
        var desde = new DateTimeOffset(inicioLocal, Zona.GetUtcOffset(inicioLocal)).ToUniversalTime();
        return (desde, desde.AddDays(1));
    }
}

public sealed class JwtOpciones
{
    public const string Seccion = "Jwt";
    public string Issuer { get; set; } = "PosGym";
    public string Audience { get; set; } = "PosGym";
    public string SecretKey { get; set; } = string.Empty;
    // Dura un turno largo de trabajo. (Renovación con refresh token: pendiente.)
    public int ExpiracionHoras { get; set; } = 12;
}

public static class ClaimsPosGym
{
    public const string Gimnasio = "gimnasio";
    // Solo en el token del dueño de la plataforma.
    public const string SuperAdmin = "superadmin";
    // No van en el token: se agregan en cada pedido con los permisos y sucursales vigentes (ver Program.cs).
    public const string Permiso = "permiso";
    // Una por cada sucursal activa que puede usar, la primera es la predeterminada.
    public const string Sucursal = "sucursal";
    // "true" si puede usar todas las sucursales (rol Administración): habilita el modo "todas".
    public const string TodasLasSucursales = "todas_sucursales";
}

internal sealed class EmisorJwt(IOptions<JwtOpciones> opciones, TimeProvider reloj) : IEmisorTokens
{
    public (string Token, DateTimeOffset ExpiraEn) Emitir(Usuario usuario)
    {
        var o = opciones.Value;
        var ahora = reloj.GetUtcNow();
        var expira = ahora.AddHours(o.ExpiracionHoras);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
            new(JwtRegisteredClaimNames.Name, usuario.Nombre),
            new(JwtRegisteredClaimNames.Email, usuario.Email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };
        if (usuario.GimnasioId is { } gimnasioId) claims.Add(new Claim(ClaimsPosGym.Gimnasio, gimnasioId.ToString()));
        else claims.Add(new Claim(ClaimsPosGym.SuperAdmin, "true"));

        var credenciales = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(o.SecretKey)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(o.Issuer, o.Audience, claims, ahora.UtcDateTime, expira.UtcDateTime, credenciales);
        return (new JwtSecurityTokenHandler().WriteToken(token), expira);
    }
}
