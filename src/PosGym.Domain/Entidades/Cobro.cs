using PosGym.Domain.Comun;

namespace PosGym.Domain.Entidades;

public enum MedioDePago
{
    Efectivo,
    Qr,
    Tarjeta,
}

public enum TipoDescuento
{
    Porcentaje,
    Monto,
}

public enum TipoLinea
{
    Plan,
    Producto,
    // Pago de una deuda anterior: la plata entra en la caja del día en que se paga.
    Deuda,
}

// Un cobro: una o más líneas (membresías y productos), un descuento opcional y uno o más pagos
// (efectivo, QR, tarjeta o mixto). Es lo que se imprime en el ticket.
public class Cobro : IPerteneceASucursal
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid GimnasioId { get; set; }
    public Guid SucursalId { get; set; }
    public int Numero { get; private set; }
    public DateTimeOffset Fecha { get; private set; }

    public Guid TurnoCajaId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public string UsuarioNombre { get; private set; } = string.Empty;

    public Guid? AlumnoId { get; private set; }
    public string? AlumnoNombre { get; private set; }

    public decimal Subtotal { get; private set; }
    public TipoDescuento? DescuentoTipo { get; private set; }
    public decimal DescuentoValor { get; private set; }
    public decimal DescuentoMonto { get; private set; }
    public string? DescuentoMotivo { get; private set; }
    public decimal Total { get; private set; }

    // Puente con la facturación externa (fase 1): quién pidió factura y con qué número se emitió afuera.
    public bool RequiereFactura { get; private set; }
    public string? FacturaRazonSocial { get; private set; }
    public string? FacturaNit { get; private set; }
    public string? NumeroFactura { get; private set; }
    public DateTimeOffset? FacturadoEn { get; private set; }

    // Deuda: el plan se activó sin pagar. No entra plata a la caja; queda Saldo por cobrar hasta que otro cobro la paga.
    public bool EsDeuda { get; private set; }
    public decimal Saldo { get; private set; }
    public DateTimeOffset? PagadoEn { get; private set; }
    public Guid? PagadoConCobroId { get; private set; }
    // Cuándo dijo que va a pagar: ese día el sistema avisa que hay que cobrarle.
    public DateOnly? PagaraEl { get; private set; }
    public bool DeudaPendiente => EsDeuda && !Anulado && Saldo > 0;

    public bool Anulado { get; private set; }
    public DateTimeOffset? AnuladoEn { get; private set; }
    public string? AnuladoPorNombre { get; private set; }
    public string? MotivoAnulacion { get; private set; }

    private readonly List<CobroLinea> _lineas = [];
    private readonly List<CobroPago> _pagos = [];
    public IReadOnlyList<CobroLinea> Lineas => _lineas;
    public IReadOnlyList<CobroPago> Pagos => _pagos;

    private Cobro() { }

    public static Cobro Crear(
        int numero,
        TurnoCaja turno,
        Guid usuarioId,
        string usuarioNombre,
        Alumno? alumno,
        IReadOnlyCollection<CobroLinea> lineas,
        Descuento? descuento,
        IReadOnlyCollection<(MedioDePago Medio, decimal Monto)> pagos,
        DatosFactura? factura,
        DateTimeOffset ahora,
        bool dejarDeuda = false,
        DateOnly? pagaraEl = null,
        DateOnly? hoy = null)
    {
        if (!turno.EstaAbierto) throw ExcepcionDeNegocio.Conflicto("La caja está cerrada. Ábrela para poder cobrar.");
        if (lineas.Count == 0) throw new ExcepcionDeNegocio("Agrega al menos un plan o producto.");
        if (lineas.Any(l => l.Tipo == TipoLinea.Plan && l.VigenciaDesde is not null) && alumno is null)
            throw new ExcepcionDeNegocio("Para cobrar un plan hay que elegir al alumno.");

        var cobro = new Cobro
        {
            Numero = numero,
            Fecha = ahora,
            TurnoCajaId = turno.Id,
            UsuarioId = usuarioId,
            UsuarioNombre = usuarioNombre,
            AlumnoId = alumno?.Id,
            AlumnoNombre = alumno?.Nombre,
        };
        cobro._lineas.AddRange(lineas);
        // El orden en que se cargaron (así salen en el ticket).
        for (var i = 0; i < cobro._lineas.Count; i++) cobro._lineas[i].Orden = i;
        cobro.Subtotal = Dinero.Redondear(lineas.Sum(l => l.Subtotal));
        cobro.AplicarDescuento(descuento);
        if (dejarDeuda)
        {
            cobro.DejarComoDeuda(alumno, pagos, factura);
            if (pagaraEl is { } dia) cobro.FijarFechaDePago(dia, hoy ?? DateOnly.FromDateTime(ahora.Date));
        }
        else cobro.RegistrarPagos(pagos);
        cobro.AplicarDatosFactura(factura, alumno);
        return cobro;
    }

    private void AplicarDescuento(Descuento? descuento)
    {
        if (descuento is null || descuento.Valor == 0)
        {
            Total = Subtotal;
            return;
        }

        var monto = descuento.Tipo switch
        {
            TipoDescuento.Porcentaje when descuento.Valor is <= 0 or > 100
                => throw new ExcepcionDeNegocio("El descuento en porcentaje debe estar entre 0 y 100."),
            TipoDescuento.Porcentaje => Dinero.Redondear(Subtotal * descuento.Valor / 100m),
            _ when descuento.Valor < 0 => throw new ExcepcionDeNegocio("El descuento no puede ser negativo."),
            _ => Dinero.Redondear(descuento.Valor),
        };
        if (monto > Subtotal) throw new ExcepcionDeNegocio("El descuento no puede ser mayor que el total.");

        DescuentoTipo = descuento.Tipo;
        DescuentoValor = descuento.Valor;
        DescuentoMonto = monto;
        DescuentoMotivo = Texto.Opcional(descuento.Motivo, "El motivo del descuento", 80);
        Total = Subtotal - monto;
    }

    // Solo planes, de un alumno, sin pagos ni factura (la factura se pide cuando paga).
    private void DejarComoDeuda(Alumno? alumno, IReadOnlyCollection<(MedioDePago Medio, decimal Monto)> pagos, DatosFactura? factura)
    {
        if (alumno is null) throw new ExcepcionDeNegocio("Para dejar una deuda hay que elegir al alumno.");
        if (_lineas.Any(l => l.Tipo != TipoLinea.Plan)) throw new ExcepcionDeNegocio("Solo los planes pueden quedar como deuda. Los productos se pagan en el momento.");
        if (pagos.Any(p => p.Monto != 0)) throw new ExcepcionDeNegocio("Una deuda no lleva pagos: se paga completa después.");
        if (factura is not null) throw new ExcepcionDeNegocio("La factura se pide cuando se paga la deuda.");
        if (Total <= 0) throw new ExcepcionDeNegocio("No hay nada que deber: el total es cero.");
        EsDeuda = true;
        Saldo = Total;
    }

    public const int MaximoDiasParaPagar = 92;

    public void FijarFechaDePago(DateOnly dia, DateOnly hoy)
    {
        if (!DeudaPendiente) throw ExcepcionDeNegocio.Conflicto($"El cobro N° {Numero} no tiene deuda pendiente.");
        if (dia < hoy) throw new ExcepcionDeNegocio("La fecha en que va a pagar no puede ser anterior a hoy.");
        if (dia.DayNumber > hoy.DayNumber + MaximoDiasParaPagar) throw new ExcepcionDeNegocio($"La fecha de pago debe ser dentro de los próximos {MaximoDiasParaPagar} días.");
        PagaraEl = dia;
    }

    // Otro cobro pagó la deuda completa.
    public void MarcarDeudaPagada(Guid cobroId, DateTimeOffset ahora)
    {
        if (!EsDeuda) throw new ExcepcionDeNegocio($"El cobro N° {Numero} no es una deuda.");
        if (Anulado) throw ExcepcionDeNegocio.Conflicto($"La deuda N° {Numero} está anulada.");
        if (Saldo <= 0) throw ExcepcionDeNegocio.Conflicto($"La deuda N° {Numero} ya está pagada.");
        Saldo = 0;
        PagadoEn = ahora;
        PagadoConCobroId = cobroId;
    }

    // Se anuló el cobro que la pagó: vuelve a quedar pendiente.
    public void ReabrirDeuda()
    {
        if (!EsDeuda || Anulado) return;
        Saldo = Total;
        PagadoEn = null;
        PagadoConCobroId = null;
    }

    private void RegistrarPagos(IReadOnlyCollection<(MedioDePago Medio, decimal Monto)> pagos)
    {
        var validos = pagos.Where(p => p.Monto != 0).ToList();
        if (validos.Any(p => p.Monto < 0)) throw new ExcepcionDeNegocio("Un pago no puede ser negativo.");
        if (validos.GroupBy(p => p.Medio).Any(g => g.Count() > 1)) throw new ExcepcionDeNegocio("Cada medio de pago va una sola vez.");
        if (Total > 0 && validos.Count == 0) throw new ExcepcionDeNegocio("Indica cómo pagó (efectivo, QR o tarjeta).");

        var suma = validos.Sum(p => p.Monto);
        if (!Dinero.Iguales(suma, Total))
            throw new ExcepcionDeNegocio($"Los pagos suman Bs {suma:0.00} y el total es Bs {Total:0.00}.");

        _pagos.AddRange(validos.Select(p => new CobroPago(p.Medio, Dinero.Redondear(p.Monto))));
    }

    private void AplicarDatosFactura(DatosFactura? factura, Alumno? alumno)
    {
        if (factura is null) return;
        RequiereFactura = true;
        FacturaRazonSocial = Texto.Opcional(factura.RazonSocial, "La razón social", 120) ?? alumno?.RazonSocial ?? alumno?.Nombre
            ?? throw new ExcepcionDeNegocio("Indica la razón social para la factura.");
        FacturaNit = Texto.Opcional(factura.Nit, "El NIT", 20) ?? alumno?.Nit ?? alumno?.Ci
            ?? throw new ExcepcionDeNegocio("Indica el NIT o CI para la factura.");
    }

    // Solo se anula dentro del mismo turno y con la caja abierta: un cierre ya impreso nunca cambia.
    // (Después del cierre, una devolución sería otro movimiento: pendiente.)
    // Una deuda sin pagar no movió plata: se puede anular (borrar) en cualquier momento, aun con la caja cerrada.
    // Una deuda ya pagada, no (primero se anula el cobro que la pagó).
    public bool SePuedeAnular(TurnoCaja? turnoAbierto)
        => !Anulado && (EsDeuda ? Saldo > 0 : turnoAbierto is { EstaAbierto: true } t && t.Id == TurnoCajaId);

    public void Anular(TurnoCaja? turnoAbierto, string motivo, string usuarioNombre, DateTimeOffset ahora)
    {
        if (Anulado) throw ExcepcionDeNegocio.Conflicto("Este cobro ya estaba anulado.");
        if (EsDeuda && Saldo <= 0)
            throw ExcepcionDeNegocio.Conflicto("Esta deuda ya se pagó. Para anularla, primero anula el cobro con que se pagó.");
        if (!SePuedeAnular(turnoAbierto))
            throw ExcepcionDeNegocio.Conflicto("Solo se puede anular un cobro del turno de caja abierto. Este turno ya se cerró.");
        MotivoAnulacion = Texto.Requerido(motivo, "El motivo de la anulación", 200);
        Anulado = true;
        AnuladoEn = ahora;
        AnuladoPorNombre = usuarioNombre;
    }

    public void RegistrarFacturaExterna(string numeroFactura, DateTimeOffset ahora)
    {
        if (Anulado) throw ExcepcionDeNegocio.Conflicto("Este cobro está anulado.");
        if (!RequiereFactura) throw ExcepcionDeNegocio.Conflicto("Este cobro no pidió factura.");
        NumeroFactura = Texto.Requerido(numeroFactura, "El número de factura", 30);
        FacturadoEn = ahora;
    }
}

public class CobroLinea
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid CobroId { get; private set; }
    public TipoLinea Tipo { get; private set; }
    public int Orden { get; internal set; }
    public Guid? PlanId { get; private set; }
    public Guid? ProductoId { get; private set; }
    // Solo en líneas de pago de deuda: el cobro que quedó debiendo.
    public Guid? DeudaCobroId { get; private set; }
    public string Descripcion { get; private set; } = string.Empty;
    public int Cantidad { get; private set; }
    public decimal PrecioUnitario { get; private set; }
    public decimal Subtotal { get; private set; }

    // Solo en líneas de plan: el periodo que cubre, de qué disciplina y en qué horario (el texto queda como estaba al cobrar).
    public DateOnly? VigenciaDesde { get; private set; }
    public DateOnly? VigenciaHasta { get; private set; }
    public Guid? DisciplinaId { get; private set; }
    public Guid? HorarioId { get; private set; }
    public string? HorarioTexto { get; private set; }

    private CobroLinea() { }

    public static CobroLinea DePlan(Plan plan, DateOnly desde, DateOnly hasta) => DePlan(plan, null, desde, hasta);

    // Nota corta que acompaña al plan en el ticket y la ficha ("pagó medio mes", "2 semanas").
    public const int MaximoNota = 60;

    private static string DescripcionConNota(Plan plan, string? nota)
    {
        var n = Texto.Opcional(nota, "La nota", MaximoNota);
        if (n is null) return plan.Nombre;
        var texto = $"{plan.Nombre} · {n}";
        return texto.Length <= 120 ? texto : texto[..120];
    }

    public static CobroLinea DePlan(Plan plan, Horario? horario, DateOnly desde, DateOnly hasta, string? nota = null)
    {
        if (!plan.Activo) throw new ExcepcionDeNegocio($"El plan {plan.Nombre} está desactivado.");
        return new CobroLinea
        {
            Tipo = TipoLinea.Plan,
            PlanId = plan.Id,
            DisciplinaId = plan.DisciplinaId,
            HorarioId = horario?.Id,
            HorarioTexto = horario?.Texto,
            Descripcion = DescripcionConNota(plan, nota),
            Cantidad = 1,
            PrecioUnitario = plan.Precio,
            Subtotal = plan.Precio,
            VigenciaDesde = desde,
            VigenciaHasta = hasta,
        };
    }

    // Un plan sin duración (clase suelta, pase por día): se cobra como un plan pero no cubre ningún periodo.
    public static CobroLinea DePlanSinVigencia(Plan plan, Horario? horario)
    {
        if (!plan.Activo) throw new ExcepcionDeNegocio($"El plan {plan.Nombre} está desactivado.");
        return new CobroLinea
        {
            Tipo = TipoLinea.Plan,
            PlanId = plan.Id,
            DisciplinaId = plan.DisciplinaId,
            HorarioId = horario?.Id,
            HorarioTexto = horario?.Texto,
            Descripcion = plan.Nombre,
            Cantidad = 1,
            PrecioUnitario = plan.Precio,
            Subtotal = plan.Precio,
        };
    }

    // Plan con el monto que realmente pagó la persona (p. ej. 3 meses por 1100): el periodo lo fija el que cobra.
    public static CobroLinea DePlanLibre(Plan plan, Horario? horario, DateOnly desde, DateOnly hasta, decimal monto, string? nota = null)
    {
        if (!plan.Activo) throw new ExcepcionDeNegocio($"El plan {plan.Nombre} está desactivado.");
        if (monto <= 0 || monto > 100_000) throw new ExcepcionDeNegocio("El monto cobrado debe ser mayor a cero.");
        var precio = Dinero.Redondear(monto);
        return new CobroLinea
        {
            Tipo = TipoLinea.Plan,
            PlanId = plan.Id,
            DisciplinaId = plan.DisciplinaId,
            HorarioId = horario?.Id,
            HorarioTexto = horario?.Texto,
            Descripcion = DescripcionConNota(plan, nota),
            Cantidad = 1,
            PrecioUnitario = precio,
            Subtotal = precio,
            VigenciaDesde = desde,
            VigenciaHasta = hasta,
        };
    }

    // Clases cobradas a un monto libre ("3 clases × Bs 60"): para quien paga por clase o no completa el plan
    // (embarazo avanzado, viaje, etc.). Como la clase suelta, no cubre ningún periodo ni mueve la vigencia.
    public const int MaximoClasesPorLinea = 99;

    public static CobroLinea DePlanPorClases(Plan plan, Horario? horario, int clases, decimal precioPorClase)
    {
        if (!plan.Activo) throw new ExcepcionDeNegocio($"El plan {plan.Nombre} está desactivado.");
        if (clases is < 1 or > MaximoClasesPorLinea) throw new ExcepcionDeNegocio($"Las clases deben estar entre 1 y {MaximoClasesPorLinea}.");
        if (precioPorClase <= 0 || precioPorClase > 100_000) throw new ExcepcionDeNegocio("El monto por clase debe ser mayor a cero.");
        var precio = Dinero.Redondear(precioPorClase);
        return new CobroLinea
        {
            Tipo = TipoLinea.Plan,
            PlanId = plan.Id,
            DisciplinaId = plan.DisciplinaId,
            HorarioId = horario?.Id,
            HorarioTexto = horario?.Texto,
            Descripcion = $"{plan.Nombre} (por clase)",
            Cantidad = clases,
            PrecioUnitario = precio,
            Subtotal = Dinero.Redondear(precio * clases),
        };
    }

    public static CobroLinea DePagoDeDeuda(Cobro deuda)
    {
        if (!deuda.DeudaPendiente) throw ExcepcionDeNegocio.Conflicto($"El cobro N° {deuda.Numero} no tiene deuda pendiente.");
        var planes = string.Join(", ", deuda.Lineas.Select(l => l.Descripcion));
        var texto = $"Pago de deuda N° {deuda.Numero}: {planes}";
        return new CobroLinea
        {
            Tipo = TipoLinea.Deuda,
            DeudaCobroId = deuda.Id,
            Descripcion = texto.Length <= 120 ? texto : texto[..120],
            Cantidad = 1,
            PrecioUnitario = deuda.Saldo,
            Subtotal = deuda.Saldo,
        };
    }

    public static CobroLinea DeProducto(Producto producto, int cantidad)
    {
        if (!producto.Activo) throw new ExcepcionDeNegocio($"El producto {producto.Nombre} está desactivado.");
        if (cantidad is <= 0 or > 999) throw new ExcepcionDeNegocio("La cantidad debe estar entre 1 y 999.");
        return new CobroLinea
        {
            Tipo = TipoLinea.Producto,
            ProductoId = producto.Id,
            Descripcion = producto.Nombre,
            Cantidad = cantidad,
            PrecioUnitario = producto.Precio,
            Subtotal = Dinero.Redondear(producto.Precio * cantidad),
        };
    }
}

public class CobroPago
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid CobroId { get; private set; }
    public MedioDePago Medio { get; private set; }
    public decimal Monto { get; private set; }

    private CobroPago() { }

    public CobroPago(MedioDePago medio, decimal monto)
    {
        Medio = medio;
        Monto = monto;
    }
}

public sealed record Descuento(TipoDescuento Tipo, decimal Valor, string? Motivo);

public sealed record DatosFactura(string? RazonSocial, string? Nit);
