using Axon.Application.Common.Models;
using MediatR;

namespace Axon.Application.Platform.Queries;

public record GetAllTenantsQuery(
    string? Search = null,
    string? Status = null,
    bool? IsTrial = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<PlatformTenantDto>>;

public record PlatformTenantDto(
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
    DateTime? LastPaymentDate,
    decimal? LastPaymentAmount,
    decimal TotalPaid,
    int UsersCount);
