namespace Axon.Domain.Entities.Services;

// Resultado de un punto de la ficha de inspección. "SinProbar" es distinto de
// "Correcto": registrar el resultado no ejecuta ninguna prueba, solo deja
// constancia (ver requerimiento RF-12). El matiz ("Manchas", "Distorsión", …)
// va en la observación libre, no en este enum.
public enum InspectionResult
{
    SinProbar,
    Correcto,
    ConFalla
}
