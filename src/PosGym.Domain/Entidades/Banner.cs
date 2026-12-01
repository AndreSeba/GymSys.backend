using PosGym.Domain.Comun;

namespace PosGym.Domain.Entidades;

// Un afiche o banner de la sucursal (como los flyers de Instagram): se muestra en la página pública del QR.
public class Banner : IPerteneceASucursal
{
    public const int MaximoBytesImagen = 700_000;
    public const int MaximoPorSucursal = 20;

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid GimnasioId { get; set; }
    public Guid SucursalId { get; set; }
    public string Titulo { get; private set; } = string.Empty;
    public string Imagen { get; private set; } = string.Empty;
    public int Orden { get; private set; }
    public bool Activo { get; private set; } = true;

    private Banner() { }

    public static Banner Crear(string titulo, string? imagen, int orden)
    {
        var b = new Banner { Orden = orden };
        b.Actualizar(titulo, imagen);
        return b;
    }

    public void Actualizar(string titulo, string? imagen)
    {
        Titulo = Texto.Requerido(titulo, "El título del banner", 80);
        var valida = Comun.Imagen.Validar(imagen, "La imagen", MaximoBytesImagen);
        if (valida is null && string.IsNullOrEmpty(Imagen)) throw new ExcepcionDeNegocio("Elige la imagen del banner.");
        if (valida is not null) Imagen = valida;
    }

    public void CambiarEstado(bool activo) => Activo = activo;
    public void CambiarOrden(int orden) => Orden = orden;
}
