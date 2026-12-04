using MediatR;

namespace Axon.Application.Platform.Queries;

public record GetPlatformDashboardQuery() : IRequest<PlatformDashboardDto>;

public record PlatformDashboardDto(
    int TotalTenants,
    int ActiveTenants,
    int InactiveTenants,
    int TrialTenants,
    int TrialExpiringSoon,
    int ExpiredTenants,
    int ExpiringSoon,
    int NewThisMonth,
    decimal RevenueThisMonth,
    decimal RevenueTotal);
