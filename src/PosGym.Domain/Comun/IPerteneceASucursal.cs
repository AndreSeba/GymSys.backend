namespace PosGym.Domain.Comun;

// Lo que es de UNA sucursal: su catálogo (disciplinas, planes, productos con su stock), su caja, sus cobros y egresos.
// Además del gimnasio, el DbContext le aplica un filtro por la sucursal de la sesión y la completa al insertar.
// Los alumnos NO son de una sucursal: se comparten en todo el gimnasio.
public interface IPerteneceASucursal : IPerteneceAGimnasio
{
    Guid SucursalId { get; set; }
}
