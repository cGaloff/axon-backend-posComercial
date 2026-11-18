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

        return order.History
            .OrderBy(h => h.CreatedAt)
            .Select(h => new ServiceOrderHistoryDto(
                h.FromStatus?.ToString(), h.ToStatus.ToString(), h.ChangedByUserId, h.Note, h.CreatedAt))
            .ToList();
    }
}
