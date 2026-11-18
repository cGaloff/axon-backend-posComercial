namespace Axon.Domain.Entities.Services;

// Estados de una orden de servicio. El flujo válido entre ellos lo gobierna
// ServiceOrder (no este enum): ver ServiceOrder.AllowedTransitions.
public enum ServiceOrderStatus
{
    Recibido,
    EnDiagnostico,
    Cotizado,
    Aprobado,
    Rechazado,
    EnReparacion,
    EsperaRepuesto,
    Listo,
    Entregado,
    Cerrado,
    Cancelado
}
