namespace Axon.Application.Services.Orders.Queries;

public record ServiceOrderListItemDto(
    Guid Id,
    string OrderNumber,
    string Status,
    string CustomerName,
    string? EquipmentLabel,
    string? AssignedUserName,
    decimal Total,
    DateTime ReceivedAt,
    DateTime? PromisedAt);

public record ServiceOrderCustomerDto(Guid? Id, string Name, string? Email, string? Phone);

public record ServiceOrderEquipmentDto(
    string? Type, string? Brand, string? Model, string? Serial,
    string? ReceivedAccessories, string? UnlockCode);

public record ServiceOrderAssignedUserDto(Guid Id, string FullName);

public record ServiceOrderItemDto(
    Guid Id,
    string ItemType,
    Guid? ProductId,
    string Description,
    int Quantity,
    decimal UnitPrice,
    decimal TaxRate,
    decimal LineSubtotal,
    decimal LineTax,
    decimal LineTotal,
    bool ShowOnReport);

public record ServiceOrderInspectionDto(
    string Key,
    string Label,
    string IngresoResult,
    string? IngresoObservation,
    string EntregaResult,
    string? EntregaObservation);

public record ServiceOrderHistoryDto(
    string? FromStatus,
    string ToStatus,
    Guid ChangedByUserId,
    string? Note,
    DateTime CreatedAt);

public record ServiceOrderPaymentDto(
    Guid Id,
    string Method,
    decimal Amount,
    string? Note,
    DateTime CreatedAt);

public record ServiceOrderDetailDto(
    Guid Id,
    string OrderNumber,
    string Status,
    ServiceOrderCustomerDto Customer,
    string ReportedProblem,
    string? Diagnosis,
    ServiceOrderEquipmentDto Equipment,
    string? ServiceAddress,
    string? Notes,
    ServiceOrderAssignedUserDto? AssignedUser,
    DateTime ReceivedAt,
    DateTime? PromisedAt,
    DateTime? DeliveredAt,
    IReadOnlyList<ServiceOrderItemDto> Items,
    decimal Subtotal,
    decimal TaxTotal,
    decimal Total,
    decimal TotalPaid,
    decimal BalanceDue,
    IReadOnlyList<ServiceOrderPaymentDto> Payments,
    IReadOnlyList<ServiceOrderInspectionDto> Inspection,
    Guid? SaleId,
    string? RejectionReason,
    string? CancelReason,
    IReadOnlyList<string> AllowedTransitions,
    DateTime CreatedAt);
