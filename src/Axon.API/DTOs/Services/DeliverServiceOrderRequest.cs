using Axon.Domain.Entities.Sales;

namespace Axon.API.DTOs.Services;

public record DeliverPaymentRequest(PaymentMethod Method, decimal Amount, decimal? AmountTendered);

public record DeliverServiceOrderRequest(List<DeliverPaymentRequest> Payments, string? Note);

public record RegisterServiceOrderPaymentRequest(PaymentMethod Method, decimal Amount, string? Note);
