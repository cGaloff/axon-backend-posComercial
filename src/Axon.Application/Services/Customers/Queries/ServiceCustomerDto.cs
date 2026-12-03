using Axon.Domain.Entities.Sales;

namespace Axon.Application.Services.Customers.Queries;

public record ServiceCustomerDto(
    Guid Id,
    string Name,
    CustomerDocumentType? DocumentType,
    string? DocumentNumber,
    string? Email,
    string? Phone,
    bool IsActive,
    DateTime CreatedAt,
    int TotalSales,
    int TotalOrders,
    decimal TotalSpent,
    decimal AverageTicket,
    DateTime? LastPurchaseAt);

public record ServiceCustomerDetailDto(
    Guid Id,
    string Name,
    CustomerDocumentType? DocumentType,
    string? DocumentNumber,
    string? Email,
    string? Phone,
    bool IsActive,
    DateTime CreatedAt,
    int TotalSales,
    int TotalOrders,
    decimal TotalSpent,
    decimal AverageTicket,
    DateTime? LastPurchaseAt,
    IReadOnlyList<ServiceCustomerOrderSummaryDto> Orders,
    IReadOnlyList<ServiceCustomerSaleSummaryDto> Sales);

public record ServiceCustomerOrderSummaryDto(
    Guid Id,
    string OrderNumber,
    string Status,
    decimal Total,
    DateTime ReceivedAt);

public record ServiceCustomerSaleSummaryDto(
    Guid Id,
    string SaleNumber,
    string Status,
    decimal Total,
    DateTime CreatedAt);
