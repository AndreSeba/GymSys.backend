using PosGym.Domain.Comun;

namespace PosGym.Domain.Entidades;

// Lo que se vende aparte de las membresías: agua, snacks, suplementos, ropa...
public class Producto : IPerteneceASucursal
{
    // Foto ya achicada en el navegador (webp o jpeg, ~300 px). Tope para no inflar la base.
    public const int MaximoBytesImagen = 150_000;
    // Desde cuántas unidades se avisa que se está acabando.
    public const int StockBajo = 3;

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid GimnasioId { get; set; }
    public Guid SucursalId { get; set; }
    public string Nombre { get; private set; } = string.Empty;
    public string? Categoria { get; private set; }
    public decimal Precio { get; private set; }
    public bool Activo { get; private set; } = true;

    // Stock opcional: si no se controla, se vende sin límite (por ejemplo, un servicio).
    public bool ControlaStock { get; private set; }
    public int Stock { get; private set; }

    // Foto como data URL ("data:image/webp;base64,..."). Pendiente: servirla aparte si el catálogo crece.
    public string? Imagen { get; private set; }

    // Preparado para la facturación (fase 2).
    public string? CodigoProductoSin { get; private set; }

    private Producto() { }

    public static Producto Crear(string nombre, decimal precio, string? categoria = null)
    {
        var producto = new Producto();
        producto.Actualizar(nombre, precio, categoria);
        return producto;
    }

    public void Actualizar(string nombre, decimal precio, string? categoria)
    {
        Nombre = Texto.Requerido(nombre, "El nombre del producto", 80);
        Categoria = Texto.Opcional(categoria, "La categoría", 40);
        Dinero.ExigirPositivo(precio, "El precio");
        Precio = Dinero.Redondear(precio);
    }

    public void CambiarEstado(bool activo) => Activo = activo;

    public bool Agotado => ControlaStock && Stock <= 0;

    // Fijar el stock contado (inventario). Con controlar = false se deja de controlar.
    public void AjustarStock(bool controlar, int stock)
    {
        if (stock is < 0 or > 100_000) throw new ExcepcionDeNegocio("El stock debe estar entre 0 y 100.000.");
        ControlaStock = controlar;
        Stock = controlar ? stock : 0;
    }

    // Llegó mercadería: suma al stock (y empieza a controlarlo si no se controlaba).
    public void ReponerStock(int cantidad)
    {
        if (cantidad is <= 0 or > 10_000) throw new ExcepcionDeNegocio("La cantidad a reponer debe estar entre 1 y 10.000.");
        ControlaStock = true;
        Stock += cantidad;
    }

    // Vuelve al stock lo de un cobro anulado (solo si se controla el stock).
    public void DevolverStock(int cantidad)
    {
        if (ControlaStock && cantidad > 0) Stock += cantidad;
    }

    public void DescontarStock(int cantidad)
    {
        if (!ControlaStock) return;
        if (cantidad > Stock)
            throw ExcepcionDeNegocio.Conflicto(Stock == 0
                ? $"{Nombre} está agotado."
                : $"No alcanza el stock de {Nombre}: quedan {Stock}.");
        Stock -= cantidad;
    }

    // Una copia para otra sucursal: mismo producto y precio, pero con el stock en cero (cada local lleva el suyo).
    public Producto Copiar()
    {
        var copia = Crear(Nombre, Precio, Categoria);
        copia.Activo = Activo;
        copia.ControlaStock = ControlaStock;
        copia.Imagen = Imagen;
        copia.CodigoProductoSin = CodigoProductoSin;
        return copia;
    }

    public void CambiarImagen(string? dataUrl) => Imagen = Comun.Imagen.Validar(dataUrl, "La foto", MaximoBytesImagen);
}
