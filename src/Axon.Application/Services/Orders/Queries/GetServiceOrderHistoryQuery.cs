using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Orders.Queries;

public record GetServiceOrderHistoryQuery(Guid OrderId) : IRequest<List<ServiceOrderHistoryDto>>;

public class GetServiceOrderHistoryQueryHandler : IRequestHandler<GetServiceOrderHistoryQuery, List<ServiceOrderHistoryDto>>
{
    private readonly IApplicationDbContext _dbContext;

    public GetServiceOrderHistoryQueryHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<ServiceOrderHistoryDto>> Handle(GetServiceOrderHistoryQuery request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .AsNoTracking()
            .Include(o => o.History)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        var userIds = order.History.Select(h => h.ChangedByUserId).Distinct().ToList();
        var userNames = await _dbContext.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName })
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        return order.History
            .OrderBy(h => h.CreatedAt)
            .Select(h => new ServiceOrderHistoryDto(
                h.FromStatus?.ToString(),
                h.ToStatus.ToString(),
                h.ChangedByUserId,
                userNames.GetValueOrDefault(h.ChangedByUserId, "Usuario"),
                h.Note,
                h.CreatedAt))
            .ToList();
    }
}
