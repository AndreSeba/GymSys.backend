namespace PosGym.Domain.Comun;

// Qué tipo de error es, sin hablar de HTTP: la API lo traduce a un código de estado.
public enum TipoError
{
    Validacion,
    NoEncontrado,
    Conflicto,
    NoAutorizado,
    Prohibido,
}

// Errores de negocio esperables. Su mensaje está pensado para mostrarse al usuario tal cual.
// Cualquier otra excepción es un fallo del sistema y nunca expone su mensaje.
public class ExcepcionDeNegocio : Exception
{
    public TipoError Tipo { get; }

    public ExcepcionDeNegocio(string mensaje, TipoError tipo = TipoError.Validacion) : base(mensaje)
    {
        Tipo = tipo;
    }

    public static ExcepcionDeNegocio NoEncontrado(string que) => new($"No se encontró {que}.", TipoError.NoEncontrado);
    public static ExcepcionDeNegocio Conflicto(string mensaje) => new(mensaje, TipoError.Conflicto);
}
