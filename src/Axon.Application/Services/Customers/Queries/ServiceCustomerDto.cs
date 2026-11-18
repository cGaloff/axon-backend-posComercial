namespace Axon.Application.Services.Customers.Queries;

public record ServiceCustomerDto(
    Guid Id,
    string Name,
    string? DocumentNumber,
    string? Email,
    string? Phone,
    bool IsActive,
    DateTime CreatedAt);

public record ServiceCustomerDetailDto(
    Guid Id,
    string Name,
    string? DocumentNumber,
    string? Email,
    string? Phone,
    bool IsActive,
    DateTime CreatedAt,
    IReadOnlyList<ServiceCustomerOrderSummaryDto> Orders);

// Resumen de una orden del cliente, para mostrar su historial en la ficha.
public record ServiceCustomerOrderSummaryDto(
    Guid Id,
    string OrderNumber,
    string Status,
    decimal Total,
    DateTime ReceivedAt);
