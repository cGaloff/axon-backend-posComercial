using Axon.Application.Interfaces;
using Axon.Domain.Entities.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Reports.Queries;

public record ServiceRevenueReportDto(
    decimal TotalRevenue,
    decimal TotalCost,
    decimal TotalProfit,
    int OrdersDelivered,
    int OrdersCancelled,
    decimal TotalRevenueFromParts,
    decimal TotalRevenueFromLabor,
    IReadOnlyList<ServiceRevenueByPeriodDto> ByPeriod);

public record ServiceRevenueByPeriodDto(
    string Period,
    decimal Revenue,
    decimal Cost,
    decimal Profit,
    int Orders,
    decimal RevenueFromParts,
    decimal RevenueFromLabor);

public record GetServiceRevenueReportQuery(DateTime From, DateTime To, string GroupBy = "month") : IRequest<ServiceRevenueReportDto>;

public class GetServiceRevenueReportQueryHandler : IRequestHandler<GetServiceRevenueReportQuery, ServiceRevenueReportDto>
{
    private readonly IApplicationDbContext _dbContext;

    public GetServiceRevenueReportQueryHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ServiceRevenueReportDto> Handle(GetServiceRevenueReportQuery request, CancellationToken cancellationToken)
    {
        var delivered = await _dbContext.ServiceOrders
            .AsNoTracking()
            .Where(o => o.Status == ServiceOrderStatus.Entregado || o.Status == ServiceOrderStatus.Cerrado)
            .Where(o => o.DeliveredAt >= request.From && o.DeliveredAt <= request.To)
            .Select(o => new
            {
                o.Id,
                o.SaleId,
                o.DeliveredAt,
                RevenueFromParts = o.Items
                    .Where(i => i.ItemType == ServiceOrderItemType.Part)
                    .Sum(i => (decimal?)i.LineTotal) ?? 0m,
                RevenueFromLabor = o.Items
                    .Where(i => i.ItemType == ServiceOrderItemType.Labor)
                    .Sum(i => (decimal?)i.LineTotal) ?? 0m
            })
            .ToListAsync(cancellationToken);

        var saleIds = delivered.Where(d => d.SaleId.HasValue).Select(d => d.SaleId!.Value).ToList();

        var saleSummaries = await _dbContext.Sales
            .AsNoTracking()
            .Where(s => saleIds.Contains(s.Id))
            .Include(s => s.Items)
            .Select(s => new
            {
                s.Id,
                s.Total,
                Cost = s.Items.Sum(i => i.UnitCost * i.Quantity)
            })
            .ToListAsync(cancellationToken);

        var salesById = saleSummaries.ToDictionary(s => s.Id);

        var totalRevenue = saleSummaries.Sum(s => s.Total);
        var totalCost = saleSummaries.Sum(s => s.Cost);
        var totalRevenueFromParts = delivered.Sum(d => d.RevenueFromParts);
        var totalRevenueFromLabor = delivered.Sum(d => d.RevenueFromLabor);

        var cancelled = await _dbContext.ServiceOrders
            .AsNoTracking()
            .CountAsync(o => o.Status == ServiceOrderStatus.Cancelado
                && o.CreatedAt >= request.From && o.CreatedAt <= request.To, cancellationToken);

        var byPeriod = delivered
            .GroupBy(d => request.GroupBy == "day"
                ? d.DeliveredAt!.Value.ToString("yyyy-MM-dd")
                : d.DeliveredAt!.Value.ToString("yyyy-MM"))
            .Select(g =>
            {
                var revenue = 0m;
                var cost = 0m;
                foreach (var d in g)
                {
                    if (d.SaleId.HasValue && salesById.TryGetValue(d.SaleId.Value, out var s))
                    {
                        revenue += s.Total;
                        cost += s.Cost;
                    }
                }

                var revenueFromParts = g.Sum(d => d.RevenueFromParts);
                var revenueFromLabor = g.Sum(d => d.RevenueFromLabor);
                return new ServiceRevenueByPeriodDto(g.Key, revenue, cost, revenue - cost, g.Count(), revenueFromParts, revenueFromLabor);
            })
            .OrderBy(p => p.Period)
            .ToList();

        return new ServiceRevenueReportDto(
            totalRevenue, totalCost, totalRevenue - totalCost,
            delivered.Count, cancelled,
            totalRevenueFromParts, totalRevenueFromLabor,
            byPeriod);
    }
}
