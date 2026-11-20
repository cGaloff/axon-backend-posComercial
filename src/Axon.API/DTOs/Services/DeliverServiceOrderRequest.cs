using Axon.Domain.Entities.Sales;

namespace Axon.API.DTOs.Services;

public record DeliverPaymentRequest(PaymentMethod Method, decimal Amount, decimal? AmountTendered);

public record DeliverServiceOrderRequest(List<DeliverPaymentRequest> Payments, string? Note, int? WarrantyDays);

public record RegisterServiceOrderPaymentRequest(PaymentMethod Method, decimal Amount, string? Note);

public record RefundRequest(PaymentMethod Method, decimal Amount, string? Note);

public record CancelServiceOrderRequest(string Reason, List<RefundRequest>? Refunds);

public record CreateWarrantyReentryRequest(string ReportedProblem);

public record LinkPurchaseOrderRequest(Guid PurchaseOrderId);
