using Axon.Application.Interfaces;
using Axon.Domain.Entities.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Reports.Queries;

public record ServiceApprovalRateDto(
    int TotalQuoted,
    int Approved,
    int Rejected,
    int Pending,
    decimal ApprovalRate);

public record GetServiceApprovalRateQuery(DateTime From, DateTime To) : IRequest<ServiceApprovalRateDto>;

public class GetServiceApprovalRateQueryHandler : IRequestHandler<GetServiceApprovalRateQuery, ServiceApprovalRateDto>
{
    private readonly IApplicationDbContext _dbContext;

    public GetServiceApprovalRateQueryHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ServiceApprovalRateDto> Handle(GetServiceApprovalRateQuery request, CancellationToken cancellationToken)
    {
        var history = await _dbContext.ServiceOrders
            .AsNoTracking()
            .Where(o => o.CreatedAt >= request.From && o.CreatedAt <= request.To)
            .Include(o => o.History)
            .SelectMany(o => o.History)
            .Where(h => h.ToStatus == ServiceOrderStatus.Cotizado
                || h.ToStatus == ServiceOrderStatus.Aprobado
                || h.ToStatus == ServiceOrderStatus.Rechazado)
            .ToListAsync(cancellationToken);

        var quoted = history.Count(h => h.ToStatus == ServiceOrderStatus.Cotizado);
        var approved = history.Count(h => h.ToStatus == ServiceOrderStatus.Aprobado);
        var rejected = history.Count(h => h.ToStatus == ServiceOrderStatus.Rechazado);
        var decided = approved + rejected;
        var pending = quoted - decided;
        if (pending < 0) pending = 0;

        var rate = decided > 0 ? Math.Round((decimal)approved / decided * 100, 1) : 0;

        return new ServiceApprovalRateDto(quoted, approved, rejected, pending, rate);
    }
}
