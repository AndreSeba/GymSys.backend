namespace PosGym.Domain.Comun;

// Reglas de montos en un solo lugar: siempre 2 decimales, redondeo comercial.
public static class Dinero
{
    // Diferencia que se tolera al comparar montos (medio centavo).
    public const decimal Tolerancia = 0.005m;

    public static decimal Redondear(decimal monto) => Math.Round(monto, 2, MidpointRounding.AwayFromZero);

    public static bool Iguales(decimal a, decimal b) => Math.Abs(a - b) < Tolerancia;

    public static void ExigirPositivo(decimal monto, string campo)
    {
        if (monto <= 0) throw new ExcepcionDeNegocio($"{campo} debe ser mayor a cero.");
    }

    public static void ExigirNoNegativo(decimal monto, string campo)
    {
        if (monto < 0) throw new ExcepcionDeNegocio($"{campo} no puede ser negativo.");
    }
}

public static class Texto
{
    public static string Requerido(string? valor, string campo, int maximo = 120)
    {
        var limpio = valor?.Trim();
        if (string.IsNullOrEmpty(limpio)) throw new ExcepcionDeNegocio($"{campo} es obligatorio.");
        if (limpio.Length > maximo) throw new ExcepcionDeNegocio($"{campo} no puede tener más de {maximo} caracteres.");
        return limpio;
    }

    public static string? Opcional(string? valor, string campo, int maximo = 120)
    {
        var limpio = valor?.Trim();
        if (string.IsNullOrEmpty(limpio)) return null;
        if (limpio.Length > maximo) throw new ExcepcionDeNegocio($"{campo} no puede tener más de {maximo} caracteres.");
        return limpio;
    }
}
