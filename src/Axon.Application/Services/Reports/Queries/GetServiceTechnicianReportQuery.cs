using Axon.Application.Interfaces;
using Axon.Domain.Entities.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Reports.Queries;

public record TechnicianReportItemDto(
    Guid UserId,
    string FullName,
    int OrdersAssigned,
    int OrdersDelivered,
    decimal Revenue,
    double AvgRepairHours);

public record GetServiceTechnicianReportQuery(DateTime From, DateTime To) : IRequest<List<TechnicianReportItemDto>>;

public class GetServiceTechnicianReportQueryHandler : IRequestHandler<GetServiceTechnicianReportQuery, List<TechnicianReportItemDto>>
{
    private readonly IApplicationDbContext _dbContext;

    public GetServiceTechnicianReportQueryHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<TechnicianReportItemDto>> Handle(GetServiceTechnicianReportQuery request, CancellationToken cancellationToken)
    {
        var orders = await _dbContext.ServiceOrders
            .AsNoTracking()
            .Where(o => o.AssignedUserId != null)
            .Where(o => o.CreatedAt >= request.From && o.CreatedAt <= request.To)
            .Select(o => new
            {
                o.AssignedUserId,
                o.Status,
                o.Total,
                o.ReceivedAt,
                o.DeliveredAt
            })
            .ToListAsync(cancellationToken);

        var userIds = orders.Select(o => o.AssignedUserId!.Value).Distinct().ToList();
        var userNames = await _dbContext.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName })
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var deliveredStatuses = new[] { ServiceOrderStatus.Entregado, ServiceOrderStatus.Cerrado };

        return orders
            .GroupBy(o => o.AssignedUserId!.Value)
            .Select(g =>
            {
                var deliveredOrders = g.Where(o => deliveredStatuses.Contains(o.Status)).ToList();
                var avgHours = deliveredOrders.Count > 0
                    ? deliveredOrders
                        .Where(o => o.DeliveredAt.HasValue)
                        .Average(o => (o.DeliveredAt!.Value - o.ReceivedAt).TotalHours)
                    : 0;

                return new TechnicianReportItemDto(
                    g.Key,
                    userNames.GetValueOrDefault(g.Key, "Desconocido"),
                    g.Count(),
                    deliveredOrders.Count,
                    deliveredOrders.Sum(o => o.Total),
                    Math.Round(avgHours, 1));
            })
            .OrderByDescending(t => t.Revenue)
            .ToList();
    }
}
