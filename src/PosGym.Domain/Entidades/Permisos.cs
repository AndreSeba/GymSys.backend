namespace PosGym.Domain.Entidades;

public sealed record PermisoInfo(string Codigo, string Grupo, string Nombre, string Descripcion);

// Catálogo fijo de permisos. Los roles de cada gimnasio son combinaciones de estos códigos.
// Los códigos se guardan en la base: no se renombran (se agregan nuevos si hace falta).
public static class Permisos
{
    public const string InicioVer = "inicio.ver";
    public const string CobrosCrear = "cobros.crear";
    public const string CobrosDescuento = "cobros.descuento";
    public const string CobrosAnular = "cobros.anular";
    public const string CobrosDeuda = "cobros.deuda";
    public const string CajaOperar = "caja.operar";
    public const string CajaEgresos = "caja.egresos";
    public const string AlumnosVer = "alumnos.ver";
    public const string AlumnosEditar = "alumnos.editar";
    public const string AlumnosEliminar = "alumnos.eliminar";
    public const string AlumnosImportar = "alumnos.importar";
    public const string CatalogoEditar = "catalogo.editar";
    public const string StockReponer = "stock.reponer";
    public const string VentasVer = "ventas.ver";
    public const string FacturasGestionar = "facturas.gestionar";
    public const string AjustesNegocio = "ajustes.negocio";
    public const string UsuariosGestionar = "usuarios.gestionar";
    public const string SucursalesGestionar = "sucursales.gestionar";

    public static readonly IReadOnlyList<PermisoInfo> Catalogo =
    [
        new(InicioVer, "Inicio", "Ver el inicio", "Ingresos del día y del mes, vencimientos y avisos."),
        new(CobrosCrear, "Cobros", "Cobrar", "Cobrar planes y productos (con la caja abierta)."),
        new(CobrosDescuento, "Cobros", "Aplicar descuentos", "Hacer descuentos en porcentaje o monto al cobrar."),
        new(CobrosAnular, "Cobros", "Anular cobros", "Anular un cobro del turno de caja abierto."),
        new(CobrosDeuda, "Cobros", "Dejar deuda", "Activar un plan para pagarlo después: queda como deuda y entra a la caja el día que se paga."),
        new(CajaOperar, "Caja", "Abrir y cerrar caja", "Abrir el turno, ver sus totales e imprimir el cierre."),
        new(CajaEgresos, "Caja", "Registrar egresos", "Sacar efectivo de la caja para un gasto o un retiro, y anularlo en el mismo turno."),
        new(AlumnosVer, "Alumnos", "Ver alumnos", "Buscar alumnos y ver su ficha e historial."),
        new(AlumnosEditar, "Alumnos", "Registrar y editar alumnos", "Crear alumnos, editar sus datos y darlos de baja."),
        new(AlumnosEliminar, "Alumnos", "Eliminar alumnos", "Borrar alumnos sin pagos (registros por error)."),
        new(AlumnosImportar, "Alumnos", "Importar alumnos", "Cargar alumnos y sus vigencias desde un Excel o CSV."),
        new(CatalogoEditar, "Catálogo", "Editar planes y productos", "Crear, editar, activar y eliminar planes y productos."),
        new(StockReponer, "Catálogo", "Reponer stock", "Sumar unidades cuando llega mercadería."),
        new(VentasVer, "Ventas", "Ver ventas", "Historial de cobros con filtros y totales."),
        new(FacturasGestionar, "Ventas", "Gestionar facturas", "Ver los cobros que pidieron factura y anotar el número emitido."),
        new(AjustesNegocio, "Ajustes", "Ajustes del negocio", "Datos del negocio, logo, apariencia y comprobante."),
        new(UsuariosGestionar, "Ajustes", "Usuarios y roles", "Crear usuarios, asignar roles y definir permisos."),
        new(SucursalesGestionar, "Ajustes", "Sucursales", "Crear y editar sucursales, y elegir en cuáles trabaja cada usuario."),
    ];

    public static readonly IReadOnlyList<string> Todos = Catalogo.Select(p => p.Codigo).ToList();

    // Lo que arranca teniendo el rol "Caja" de cada gimnasio nuevo (se puede cambiar).
    public static readonly IReadOnlyList<string> CajaPredeterminado =
        [InicioVer, CobrosCrear, CobrosDescuento, CobrosDeuda, CajaOperar, CajaEgresos, AlumnosVer, AlumnosEditar];

    public static bool Existe(string codigo) => Todos.Contains(codigo);
}
