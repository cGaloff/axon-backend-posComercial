using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Platform.Commands;

public class ToggleTenantCommandHandler : IRequestHandler<ToggleTenantCommand, ToggleTenantResult>
{
    private readonly IMasterDbContext _masterDb;

    public ToggleTenantCommandHandler(IMasterDbContext masterDb)
    {
        _masterDb = masterDb;
    }

    public async Task<ToggleTenantResult> Handle(ToggleTenantCommand request, CancellationToken cancellationToken)
    {
        var tenant = await _masterDb.Tenants
            .FirstOrDefaultAsync(t => t.Slug == request.Slug, cancellationToken)
            ?? throw new DomainException("Tenant no encontrado");

        if (request.Active)
        {
            if (tenant.IsSubscriptionExpired(DateTime.UtcNow))
            {
                tenant.ExtendSubscription(DateTime.UtcNow.AddDays(30));
            }
            else
            {
                tenant.UpdateSubscription(tenant.SubscriptionExpiresAt);
            }
        }
        else
        {
            tenant.Suspend();
        }

        await _masterDb.SaveChangesAsync(cancellationToken);

        return new ToggleTenantResult(tenant.Slug, tenant.IsActive);
    }
}
