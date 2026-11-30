using System.Text.RegularExpressions;
using PosGym.Domain.Comun;

namespace PosGym.Domain.Entidades;

public enum TemaApariencia
{
    Automatico,
    Claro,
    Oscuro,
}

// El cliente del producto (el "tenant"). Sus datos salen en el ticket; su logo y color, en toda la app.
public partial class Gimnasio
{
    public const string ColorPredeterminado = "#F5C400";
    public const int MaximoBytesLogo = 150_000;

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public string Nombre { get; private set; } = string.Empty;
    public string? Nit { get; private set; }
    public string? Direccion { get; private set; }
    public string? Telefono { get; private set; }
    public bool Activo { get; private set; } = true;
    public DateTimeOffset CreadoEn { get; private set; }

    // Apariencia
    public string? Logo { get; private set; }
    public string ColorMarca { get; private set; } = ColorPredeterminado;
    public TemaApariencia Tema { get; private set; } = TemaApariencia.Automatico;

    // Comprobante (ticket)
    public string? EncabezadoTicket { get; private set; }
    public string? PieTicket { get; private set; }
    public int AnchoTicketMm { get; private set; } = 80;
    public bool MostrarVigenciaEnTicket { get; private set; } = true;

    private Gimnasio() { }

    public static Gimnasio Crear(string nombre, DateTimeOffset ahora)
    {
        var gimnasio = new Gimnasio { CreadoEn = ahora, PieTicket = "¡Gracias por entrenar con nosotros!" };
        gimnasio.ActualizarDatos(nombre, null, null, null);
        return gimnasio;
    }

    public void ActualizarDatos(string nombre, string? nit, string? direccion, string? telefono)
    {
        Nombre = Texto.Requerido(nombre, "El nombre del gimnasio");
        Nit = Texto.Opcional(nit, "El NIT", 20);
        Direccion = Texto.Opcional(direccion, "La dirección", 200);
        Telefono = Texto.Opcional(telefono, "El teléfono", 30);
    }

    public void ActualizarApariencia(string? logo, string colorMarca, TemaApariencia tema)
    {
        Logo = Imagen.Validar(logo, "El logo", MaximoBytesLogo);
        var color = (colorMarca ?? string.Empty).Trim().ToUpperInvariant();
        if (!ColorHex().IsMatch(color)) throw new ExcepcionDeNegocio("El color debe tener el formato #RRGGBB.");
        ColorMarca = color;
        Tema = tema;
    }

    public void ActualizarComprobante(string? encabezado, string? pie, int anchoMm, bool mostrarVigencia)
    {
        if (anchoMm is not (58 or 80)) throw new ExcepcionDeNegocio("El ancho del ticket es de 58 u 80 mm.");
        EncabezadoTicket = Texto.Opcional(encabezado, "El encabezado del ticket", 200);
        PieTicket = Texto.Opcional(pie, "El pie del ticket", 200);
        AnchoTicketMm = anchoMm;
        MostrarVigenciaEnTicket = mostrarVigencia;
    }

    public void CambiarEstado(bool activo) => Activo = activo;

    [GeneratedRegex("^#[0-9A-F]{6}$")]
    private static partial Regex ColorHex();
}
