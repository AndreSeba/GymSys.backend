namespace PosGym.Domain.Comun;

// Toda entidad de negocio que implementa esta interfaz queda aislada por gimnasio:
// el DbContext le aplica un filtro global (solo ve las filas del gimnasio de la sesión)
// y completa GimnasioId al insertar. Nunca se asigna a mano en un servicio.
public interface IPerteneceAGimnasio
{
    Guid GimnasioId { get; set; }
}
