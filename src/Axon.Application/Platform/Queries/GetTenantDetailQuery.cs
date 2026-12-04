using MediatR;

namespace Axon.Application.Platform.Queries;

public record GetTenantDetailQuery(string Slug) : IRequest<TenantDetailDto?>;

public record TenantDetailDto(
    Guid Id,
    string Slug,
    string BusinessName,
    string? OwnerEmail,
    string Plan,
    bool IsActive,
    bool IsTrial,
    DateTime CreatedAt,
    DateTime? SubscriptionExpiresAt,
    int? DaysRemaining,
    string Status,
    string? BillingCycle,
    string SchemaName,
    decimal TotalPaid,
    int UsersCount,
    int ProductsCount,
    int SalesCount,
    List<PaymentHistoryDto> RecentPayments);

public record PaymentHistoryDto(
    Guid Id,
    string? BillingCycle,
    int ExtensionDays,
    decimal Amount,
    string? TransactionReference,
    DateTime? PreviousExpiresAt,
    DateTime NewExpiresAt,
    DateTime CreatedAt);
