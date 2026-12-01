using PosGym.Domain.Comun;

namespace PosGym.Domain.Entidades;

// Una oferta configurable: "2x1 en Black Week", "20% a quien renueva". Se muestra en la página pública
// y, al cobrar, la caja propone el descuento solo cuando el cobro incluye alguno de sus planes.
public class Oferta : IPerteneceASucursal
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid GimnasioId { get; set; }
    public Guid SucursalId { get; set; }
    public string Nombre { get; private set; } = string.Empty;
    public string? Descripcion { get; private set; }
    public TipoDescuento Tipo { get; private set; }
    public decimal Valor { get; private set; }
    // Fechas inclusive; null = sin límite por ese lado.
    public DateOnly? Desde { get; private set; }
    public DateOnly? Hasta { get; private set; }
    public bool Activa { get; private set; } = true;
    // Planes a los que aplica; vacío = a todos los planes.
    public List<Guid> PlanIds { get; private set; } = [];

    private Oferta() { }

    public static Oferta Crear(string nombre, string? descripcion, TipoDescuento tipo, decimal valor, DateOnly? desde, DateOnly? hasta, IEnumerable<Guid>? planIds)
    {
        var o = new Oferta();
        o.Actualizar(nombre, descripcion, tipo, valor, desde, hasta, planIds);
        return o;
    }

    public void Actualizar(string nombre, string? descripcion, TipoDescuento tipo, decimal valor, DateOnly? desde, DateOnly? hasta, IEnumerable<Guid>? planIds)
    {
        Nombre = Texto.Requerido(nombre, "El nombre de la oferta", 80);
        Descripcion = Texto.Opcional(descripcion, "La descripción", 300);
        if (tipo == TipoDescuento.Porcentaje && valor is <= 0 or > 100) throw new ExcepcionDeNegocio("El porcentaje debe estar entre 1 y 100.");
        if (tipo != TipoDescuento.Porcentaje && valor <= 0) throw new ExcepcionDeNegocio("El monto del descuento debe ser mayor a cero.");
        if (desde is { } d && hasta is { } h && h < d) throw new ExcepcionDeNegocio("La oferta no puede terminar antes de empezar.");
        Tipo = tipo;
        Valor = Dinero.Redondear(valor);
        Desde = desde;
        Hasta = hasta;
        PlanIds = (planIds ?? []).Distinct().ToList();
    }

    public void CambiarEstado(bool activa) => Activa = activa;

    public bool VigenteEn(DateOnly dia) => Activa && (Desde is null || Desde <= dia) && (Hasta is null || dia <= Hasta);

    public bool AplicaA(Guid planId) => PlanIds.Count == 0 || PlanIds.Contains(planId);
}
