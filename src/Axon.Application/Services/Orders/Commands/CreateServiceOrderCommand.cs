using MediatR;

namespace Axon.Application.Services.Orders.Commands;

public record ServiceOrderEquipmentInput(
    string? Type,
    string? Brand,
    string? Model,
    string? Serial,
    string? ReceivedAccessories,
    string? UnlockCode);

public record CreateServiceOrderCommand(
    Guid? CustomerId,
    string? CustomerName,
    string? CustomerEmail,
    string? CustomerPhone,
    string? CustomerDocumentNumber,
    string ReportedProblem,
    ServiceOrderEquipmentInput? Equipment,
    string? ServiceAddress,
    string? Notes,
    DateTime? PromisedAt,
    Guid? AssignedUserId) : IRequest<Guid>;
