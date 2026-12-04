using Axon.Application.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Platform.Queries;

public class GetPlatformDashboardQueryHandler : IRequestHandler<GetPlatformDashboardQuery, PlatformDashboardDto>
{
    private readonly IMasterDbContext _masterDb;

    public GetPlatformDashboardQueryHandler(IMasterDbContext masterDb)
    {
        _masterDb = masterDb;
    }

    public async Task<PlatformDashboardDto> Handle(GetPlatformDashboardQuery request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var startOfMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var sevenDaysFromNow = now.AddDays(7);
        var fiveDaysFromNow = now.AddDays(5);

        var tenants = await _masterDb.Tenants.ToListAsync(cancellationToken);

        var totalTenants = tenants.Count;
        var activeTenants = tenants.Count(t => t.IsActive && (t.SubscriptionExpiresAt == null || t.SubscriptionExpiresAt > now));
        var inactiveTenants = tenants.Count(t => !t.IsActive);
        var trialTenants = tenants.Count(t => t.IsTrial && t.IsActive);
        var trialExpiringSoon = tenants.Count(t => t.IsTrial && t.IsActive &&
            t.SubscriptionExpiresAt.HasValue && t.SubscriptionExpiresAt.Value > now && t.SubscriptionExpiresAt.Value <= fiveDaysFromNow);
        var expiredTenants = tenants.Count(t => t.SubscriptionExpiresAt.HasValue && t.SubscriptionExpiresAt.Value <= now);
        var expiringSoon = tenants.Count(t => t.IsActive && !t.IsTrial &&
            t.SubscriptionExpiresAt.HasValue && t.SubscriptionExpiresAt.Value > now && t.SubscriptionExpiresAt.Value <= sevenDaysFromNow);
        var newThisMonth = tenants.Count(t => t.CreatedAt >= startOfMonth);

        var revenueThisMonth = await _masterDb.SubscriptionExtensions
            .Where(e => e.CreatedAt >= startOfMonth)
            .SumAsync(e => e.Amount, cancellationToken);

        var revenueTotal = await _masterDb.SubscriptionExtensions
            .SumAsync(e => e.Amount, cancellationToken);

        return new PlatformDashboardDto(
            totalTenants,
            activeTenants,
            inactiveTenants,
            trialTenants,
            trialExpiringSoon,
            expiredTenants,
            expiringSoon,
            newThisMonth,
            revenueThisMonth,
            revenueTotal);
    }
}
