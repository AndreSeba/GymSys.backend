using PosGym.Domain.Comun;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace PosGym.Api.Errores;

// La API nunca expone el detalle de un error inesperado: solo las ExcepcionDeNegocio devuelven su mensaje.
public sealed class ManejadorDeErrores(ILogger<ManejadorDeErrores> log) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception excepcion, CancellationToken ct)
    {
        var (status, detalle) = excepcion switch
        {
            ExcepcionDeNegocio negocio => (CodigoPara(negocio.Tipo), negocio.Message),
            BadHttpRequestException => (StatusCodes.Status400BadRequest, "La solicitud no tiene el formato esperado."),
            Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException
                => (StatusCodes.Status409Conflict, "Otra persona modificó lo mismo justo ahora. Actualiza e intenta de nuevo."),
            _ when ErrorDeBaseConocido(excepcion) is { } conocido => conocido,
            _ => (StatusCodes.Status500InternalServerError, "Ocurrió un error inesperado. Si sigue pasando, avísanos."),
        };

        if (status == StatusCodes.Status500InternalServerError)
            log.LogError(excepcion, "Error no controlado en {Ruta}", http.Request.Path);

        http.Response.StatusCode = status;
        await http.Response.WriteAsJsonAsync(new ProblemDetails { Status = status, Title = "No se pudo completar", Detail = detalle }, ct);
        return true;
    }

    private static int CodigoPara(TipoError tipo) => tipo switch
    {
        TipoError.NoEncontrado => StatusCodes.Status404NotFound,
        TipoError.Conflicto => StatusCodes.Status409Conflict,
        TipoError.NoAutorizado => StatusCodes.Status401Unauthorized,
        TipoError.Prohibido => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status400BadRequest,
    };

    // Red de seguridad: si una validación se escapó y Postgres rechazó el dato, es un problema del dato, no un fallo.
    private static (int, string)? ErrorDeBaseConocido(Exception excepcion)
    {
        if (excepcion.GetBaseException() is not Npgsql.PostgresException pg) return null;
        return pg.SqlState switch
        {
            "23505" when pg.ConstraintName == "ux_turnos_caja_una_abierta" => (StatusCodes.Status409Conflict, "Ya hay una caja abierta."),
            "23505" => (StatusCodes.Status409Conflict, "Ya existe un registro con esos datos."),
            "22001" => (StatusCodes.Status400BadRequest, "Algún texto supera el largo permitido."),
            "23503" or "23514" => (StatusCodes.Status400BadRequest, "Algún dato está fuera de rango o hace referencia a algo que no existe."),
            "40P01" or "40001" => (StatusCodes.Status409Conflict, "Otra persona estaba modificando lo mismo. Intenta de nuevo."),
            _ => null,
        };
    }
}
