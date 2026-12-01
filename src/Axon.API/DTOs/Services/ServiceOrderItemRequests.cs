using Axon.Domain.Entities.Services;

namespace Axon.API.DTOs.Services;

public record SetDiagnosisRequest(string Diagnosis);

public record SetTechnicianNotesRequest(string? TechnicianNotes);

public record AssignTechnicianRequest(Guid AssignedUserId);

public record AddServiceOrderItemRequest(
    ServiceOrderItemType ItemType,
    Guid? ProductId,
    string Description,
    int Quantity,
    decimal UnitPrice,
    decimal TaxRate,
    bool ShowOnReport = true,
    decimal Discount = 0,
    decimal? DiscountPercentage = null);

public record UpdateServiceOrderItemRequest(
    string Description,
    int Quantity,
    decimal UnitPrice,
    decimal TaxRate,
    bool ShowOnReport,
    decimal Discount = 0,
    decimal? DiscountPercentage = null);

public record InspectionPointRequest(string Key, InspectionResult Result, string? Observation);

public record RecordInspectionRequest(string Phase, List<InspectionPointRequest> Points);

public record AddInspectionPointRequest(string Label);
