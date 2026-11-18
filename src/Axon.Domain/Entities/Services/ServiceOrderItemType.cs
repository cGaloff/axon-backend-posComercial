namespace Axon.Domain.Entities.Services;

public enum ServiceOrderItemType
{
    // Repuesto/accesorio tomado del inventario: descuenta stock al entregar.
    Part,

    // Mano de obra / servicio con precio, sin inventario.
    Labor
}
