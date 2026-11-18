using Axon.Application.Interfaces;
using Axon.Domain.Entities.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Orders.Queries;

public record ServiceOrderStatusCountDto(string Status, int Count);

// Resumen para el tablero: cuántas órdenes hay en cada estado, cuántas están
// vencidas (fecha prometida pasada y aún sin entregar) y el total abierto.
public record ServiceOrdersSummaryDto(
    IReadOnlyList<ServiceOrderStatusCountDto> ByStatus,
    int Overdue,
    int OpenTotal);

public record GetServiceOrdersSummaryQuery : IRequest<ServiceOrdersSummaryDto>;

public class GetServiceOrdersSummaryQueryHandler
    : IRequestHandler<GetServiceOrdersSummaryQuery, ServiceOrdersSummaryDto>
{
    // Estados "cerrados": no cuentan como trabajo abierto ni pueden estar vencidos.
    private static readonly ServiceOrderStatus[] ClosedStatuses =
    {
        ServiceOrderStatus.Entregado, ServiceOrderStatus.Cerrado, ServiceOrderStatus.Cancelado
    };

    private readonly IApplicationDbContext _dbContext;

    public GetServiceOrdersSummaryQueryHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ServiceOrdersSummaryDto> Handle(GetServiceOrdersSummaryQuery request, CancellationToken cancellationToken)
    {
        var counts = await _dbContext.ServiceOrders
            .AsNoTracking()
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
        var overdue = await _dbContext.ServiceOrders
            .AsNoTracking()
            .CountAsync(o => o.PromisedAt != null
                && o.PromisedAt < now
                && !ClosedStatuses.Contains(o.Status), cancellationToken);

        return new ServiceOrdersSummaryDto(byStatus, overdue, openTotal);
    }
}
