using Axon.Domain.Exceptions;

namespace Axon.Domain.Entities.Services;

// Un punto de la ficha de inspección, con su resultado al ingreso y a la
// entrega (dos columnas, RF-10/11). Arranca en SinProbar en ambos.
public class ServiceInspectionPoint
{
    public Guid Id { get; private set; }
    public Guid ServiceOrderId { get; private set; }
    public string Key { get; private set; } = string.Empty;
    public string Label { get; private set; } = string.Empty;
    public int SortOrder { get; private set; }

    public InspectionResult IngresoResult { get; private set; }
    public string? IngresoObservation { get; private set; }
    public InspectionResult EntregaResult { get; private set; }
    public string? EntregaObservation { get; private set; }

    private ServiceInspectionPoint()
    {
    }

    public static ServiceInspectionPoint Create(Guid serviceOrderId, string key, string label, int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(label))
        {
            throw new DomainException("El punto de inspección necesita clave y etiqueta.");
        }

        return new ServiceInspectionPoint
        {
            Id = Guid.NewGuid(),
            ServiceOrderId = serviceOrderId,
            Key = key.Trim(),
            Label = label.Trim(),
            SortOrder = sortOrder,
            IngresoResult = InspectionResult.SinProbar,
            EntregaResult = InspectionResult.SinProbar
        };
    }

    public void RecordIngreso(InspectionResult result, string? observation)
    {
        IngresoResult = result;
        IngresoObservation = Normalize(observation);
    }

    public void RecordEntrega(InspectionResult result, string? observation)
    {
        EntregaResult = result;
        EntregaObservation = Normalize(observation);
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
