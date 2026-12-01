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
    decimal Discount,
    decimal? DiscountPercentage,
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
    string ChangedByUserName,
    string? Note,
    DateTime CreatedAt);

public record ServiceOrderPaymentDto(
    Guid Id,
    string Method,
    decimal Amount,
    string? Note,
    DateTime CreatedAt);

public record ServiceOrderRefundDto(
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
    IReadOnlyList<ServiceOrderRefundDto> Refunds,
    decimal TotalRefunded,
    IReadOnlyList<ServiceOrderInspectionDto> Inspection,
    Guid? SaleId,
    Guid? PurchaseOrderId,
    string? RejectionReason,
    string? CancelReason,
    string? TechnicianNotes,
    int? WarrantyDays,
    DateTime? WarrantyExpiresAt,
    Guid? LinkedOrderId,
    string? LinkedOrderNumber,
    IReadOnlyList<string> AllowedTransitions,
    DateTime CreatedAt);
