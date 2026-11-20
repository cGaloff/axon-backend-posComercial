using Axon.Application.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Catalog.Queries;

public record ServiceCatalogItemDto(
    Guid Id,
    string Name,
    string? Description,
    decimal DefaultPrice,
    decimal TaxRate,
    string? Category,
    bool IsActive);

public record GetServiceCatalogQuery(bool IncludeInactive = false) : IRequest<List<ServiceCatalogItemDto>>;

public class GetServiceCatalogQueryHandler : IRequestHandler<GetServiceCatalogQuery, List<ServiceCatalogItemDto>>
{
    private readonly IApplicationDbContext _dbContext;

    public GetServiceCatalogQueryHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<ServiceCatalogItemDto>> Handle(GetServiceCatalogQuery request, CancellationToken cancellationToken)
    {
        var query = _dbContext.ServiceCatalogItems.AsNoTracking();

        if (!request.IncludeInactive)
        {
            query = query.Where(c => c.IsActive);
        }

        return await query
            .OrderBy(c => c.Category).ThenBy(c => c.Name)
            .Select(c => new ServiceCatalogItemDto(
                c.Id, c.Name, c.Description, c.DefaultPrice, c.TaxRate, c.Category, c.IsActive))
            .ToListAsync(cancellationToken);
    }
}
