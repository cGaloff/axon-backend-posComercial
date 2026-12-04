using Axon.Application.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Platform.Queries;

public class GetTenantDetailQueryHandler : IRequestHandler<GetTenantDetailQuery, TenantDetailDto?>
{
    private readonly IMasterDbContext _masterDb;

    public GetTenantDetailQueryHandler(IMasterDbContext masterDb)
    {
        _masterDb = masterDb;
    }

    public async Task<TenantDetailDto?> Handle(GetTenantDetailQuery request, CancellationToken cancellationToken)
    {
        var tenant = await _masterDb.Tenants
            .FirstOrDefaultAsync(t => t.Slug == request.Slug, cancellationToken);

        if (tenant is null) return null;

        var now = DateTime.UtcNow;

        var extensions = await _masterDb.SubscriptionExtensions
            .Where(e => e.TenantId == tenant.Id)
            .OrderByDescending(e => e.CreatedAt)
            .ToListAsync(cancellationToken);

        var totalPaid = extensions.Sum(e => e.Amount);

        var recentPayments = extensions.Take(20).Select(e => new PaymentHistoryDto(
            e.Id,
            e.BillingCycle,
            e.ExtensionDays,
            e.Amount,
            e.TransactionReference,
            e.PreviousExpiresAt,
            e.NewExpiresAt,
            e.CreatedAt)).ToList();

        int usersCount = 0, productsCount = 0, salesCount = 0;
        try
        {
            usersCount = await _masterDb.Database
                .SqlQueryRaw<int>($"SELECT COUNT(*)::int AS \"Value\" FROM \"{tenant.SchemaName}\".users WHERE is_active = true")
                .FirstOrDefaultAsync(cancellationToken);
            productsCount = await _masterDb.Database
                .SqlQueryRaw<int>($"SELECT COUNT(*)::int AS \"Value\" FROM \"{tenant.SchemaName}\".products WHERE is_active = true")
                .FirstOrDefaultAsync(cancellationToken);
            salesCount = await _masterDb.Database
                .SqlQueryRaw<int>($"SELECT COUNT(*)::int AS \"Value\" FROM \"{tenant.SchemaName}\".sales")
                .FirstOrDefaultAsync(cancellationToken);
        }
        catch { }

        var daysRemaining = tenant.SubscriptionExpiresAt.HasValue
            ? (int?)(tenant.SubscriptionExpiresAt.Value - now).Days
            : null;

        var status = ComputeStatus(tenant.IsActive, tenant.IsTrial, tenant.SubscriptionExpiresAt, now);

        return new TenantDetailDto(
            tenant.Id,
            tenant.Slug,
            tenant.BusinessName,
            tenant.OwnerEmail,
            tenant.Plan,
            tenant.IsActive,
            tenant.IsTrial,
            tenant.CreatedAt,
            tenant.SubscriptionExpiresAt,
            daysRemaining,
            status,
            tenant.BillingCycle,
            tenant.SchemaName,
            totalPaid,
            usersCount,
            productsCount,
            salesCount,
            recentPayments);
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
