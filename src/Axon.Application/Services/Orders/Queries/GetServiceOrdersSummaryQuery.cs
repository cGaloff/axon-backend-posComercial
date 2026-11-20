using Axon.Application.Interfaces;
using Axon.Domain.Entities.Services;
using Axon.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Orders.Queries;

public record ServiceOrderStatusCountDto(string Status, int Count);

public record ServiceOrdersSummaryDto(
    IReadOnlyList<ServiceOrderStatusCountDto> ByStatus,
    int Overdue,
    int OpenTotal);

public record GetServiceOrdersSummaryQuery : IRequest<ServiceOrdersSummaryDto>;

public class GetServiceOrdersSummaryQueryHandler
    : IRequestHandler<GetServiceOrdersSummaryQuery, ServiceOrdersSummaryDto>
{
    private const string TechnicianRole = "Técnico";

    private static readonly ServiceOrderStatus[] ClosedStatuses =
    {
        ServiceOrderStatus.Entregado, ServiceOrderStatus.Cerrado, ServiceOrderStatus.Cancelado
    };

    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserContext _currentUser;

    public GetServiceOrdersSummaryQueryHandler(IApplicationDbContext dbContext, ICurrentUserContext currentUser)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
    }

    public async Task<ServiceOrdersSummaryDto> Handle(GetServiceOrdersSummaryQuery request, CancellationToken cancellationToken)
    {
        var baseQuery = _dbContext.ServiceOrders.AsNoTracking();

        if (_currentUser.IsInRole(TechnicianRole))
            baseQuery = baseQuery.Where(o => o.AssignedUserId == _currentUser.UserId);

        var counts = await baseQuery
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var countsByStatus = counts.ToDictionary(c => c.Status, c => c.Count);

        // Todos los estados, con 0 donde no haya, para que el frontend no tenga
        // que adivinar cuáles faltan.
        var byStatus = Enum.GetValues<ServiceOrderStatus>()
            .Select(s => new ServiceOrderStatusCountDto(s.ToString(), countsByStatus.GetValueOrDefault(s, 0)))
            .ToList();

        var openTotal = counts
            .Where(c => !ClosedStatuses.Contains(c.Status))
            .Sum(c => c.Count);

        var now = DateTime.UtcNow;
        var overdue = await baseQuery
            .CountAsync(o => o.PromisedAt != null
                && o.PromisedAt < now
                && !ClosedStatuses.Contains(o.Status), cancellationToken);

        return new ServiceOrdersSummaryDto(byStatus, overdue, openTotal);
    }
}
