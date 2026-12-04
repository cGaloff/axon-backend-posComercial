using Axon.Application.Common.Models;
using Axon.Application.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Platform.Queries;

public class GetAllTenantsQueryHandler : IRequestHandler<GetAllTenantsQuery, PagedResult<PlatformTenantDto>>
{
    private readonly IMasterDbContext _masterDb;

    public GetAllTenantsQueryHandler(IMasterDbContext masterDb)
    {
        _masterDb = masterDb;
    }

    public async Task<PagedResult<PlatformTenantDto>> Handle(GetAllTenantsQuery request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        var query = _masterDb.Tenants.AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(t =>
                EF.Functions.ILike(t.BusinessName, $"%{term}%") ||
                EF.Functions.ILike(t.Slug, $"%{term}%") ||
                (t.OwnerEmail != null && EF.Functions.ILike(t.OwnerEmail, $"%{term}%")));
        }

        if (request.IsTrial.HasValue)
        {
            query = query.Where(t => t.IsTrial == request.IsTrial.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            query = request.Status.ToLowerInvariant() switch
            {
                "active" => query.Where(t => t.IsActive && (t.SubscriptionExpiresAt == null || t.SubscriptionExpiresAt > now)),
                "expired" => query.Where(t => t.SubscriptionExpiresAt != null && t.SubscriptionExpiresAt <= now),
                "inactive" => query.Where(t => !t.IsActive),
                "expiring" => query.Where(t => t.IsActive && t.SubscriptionExpiresAt != null &&
                    t.SubscriptionExpiresAt > now && t.SubscriptionExpiresAt <= now.AddDays(7)),
                _ => query
            };
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var tenants = await query
            .OrderByDescending(t => t.CreatedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var tenantIds = tenants.Select(t => t.Id).ToList();

        var extensions = await _masterDb.SubscriptionExtensions
            .Where(e => tenantIds.Contains(e.TenantId))
            .GroupBy(e => e.TenantId)
            .Select(g => new
            {
                TenantId = g.Key,
                TotalPaid = g.Sum(e => e.Amount),
                LastPaymentDate = g.Max(e => e.CreatedAt),
                LastPaymentAmount = g.OrderByDescending(e => e.CreatedAt).First().Amount
            })
            .ToListAsync(cancellationToken);

        var extensionLookup = extensions.ToDictionary(e => e.TenantId);

        // Contar usuarios por tenant via SQL directo (cada tenant tiene su schema)
        var userCounts = new Dictionary<Guid, int>();
        foreach (var tenant in tenants)
        {
            try
            {
                var count = await _masterDb.Database
                    .SqlQueryRaw<int>($"SELECT COUNT(*)::int AS \"Value\" FROM \"{tenant.SchemaName}\".users WHERE is_active = true")
                    .FirstOrDefaultAsync(cancellationToken);
                userCounts[tenant.Id] = count;
            }
            catch
            {
                userCounts[tenant.Id] = 0;
            }
        }

        var items = tenants.Select(t =>
        {
            var daysRemaining = t.SubscriptionExpiresAt.HasValue
                ? (int?)(t.SubscriptionExpiresAt.Value - now).Days
                : null;

            var status = ComputeStatus(t.IsActive, t.IsTrial, t.SubscriptionExpiresAt, now);

            extensionLookup.TryGetValue(t.Id, out var ext);
            userCounts.TryGetValue(t.Id, out var users);

            return new PlatformTenantDto(
                t.Id,
                t.Slug,
                t.BusinessName,
                t.OwnerEmail,
                t.Plan,
                t.IsActive,
                t.IsTrial,
                t.CreatedAt,
                t.SubscriptionExpiresAt,
                daysRemaining,
                status,
                t.BillingCycle,
                ext?.LastPaymentDate,
                ext?.LastPaymentAmount,
                ext?.TotalPaid ?? 0,
                users);
        }).ToList();

        return new PagedResult<PlatformTenantDto>(totalCount, request.Page, request.PageSize, items);
    }

    private static string ComputeStatus(bool isActive, bool isTrial, DateTime? expiresAt, DateTime now)
    {
        if (!isActive) return "Suspendido";
        if (expiresAt.HasValue && expiresAt.Value <= now) return "Vencido";
        if (isTrial)
        {
            if (expiresAt.HasValue && (expiresAt.Value - now).Days <= 5) return "Trial por vencer";
            return "Trial";
        }
        if (expiresAt.HasValue && (expiresAt.Value - now).Days <= 7) return "Por vencer";
        return "Activo";
    }
}
