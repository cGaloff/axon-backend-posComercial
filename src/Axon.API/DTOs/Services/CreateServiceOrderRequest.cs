namespace Axon.API.DTOs.Services;

public record ServiceOrderEquipmentRequest(
    string? Type,
    string? Brand,
    string? Model,
    string? Serial,
    string? ReceivedAccessories,
    string? UnlockCode);

public record CreateServiceOrderRequest(
    Guid? CustomerId,
    string? CustomerName,
    string? CustomerEmail,
    string? CustomerPhone,
    string? CustomerDocumentNumber,
    string ReportedProblem,
    ServiceOrderEquipmentRequest? Equipment,
    string? ServiceAddress,
    string? Notes,
    DateTime? PromisedAt,
    Guid? AssignedUserId);

public record UpdateServiceOrderRequest(
    string? CustomerName,
    string? CustomerEmail,
    string? CustomerPhone,
    ServiceOrderEquipmentRequest? Equipment,
    string? ServiceAddress,
    string? Notes,
    DateTime? PromisedAt,
    string? ReportedProblem);
