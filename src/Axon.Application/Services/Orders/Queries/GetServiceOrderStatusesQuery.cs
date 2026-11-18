using Axon.Domain.Entities.Services;
using MediatR;

namespace Axon.Application.Services.Orders.Queries;

public record ServiceOrderStatusCatalogDto(string Status, IReadOnlyList<string> AllowedTransitions);

public record GetServiceOrderStatusesQuery : IRequest<List<ServiceOrderStatusCatalogDto>>;

public class GetServiceOrderStatusesQueryHandler
    : IRequestHandler<GetServiceOrderStatusesQuery, List<ServiceOrderStatusCatalogDto>>
{
    public Task<List<ServiceOrderStatusCatalogDto>> Handle(GetServiceOrderStatusesQuery request, CancellationToken cancellationToken)
    {
        var catalog = ServiceOrder.TransitionCatalog()
            .Select(kv => new ServiceOrderStatusCatalogDto(
                kv.Key.ToString(),
                kv.Value.Select(s => s.ToString()).ToList()))
            .ToList();

        return Task.FromResult(catalog);
    }
}
