using Axon.Application.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Reports.Queries;

public class GetLowStockProductsQueryHandler : IRequestHandler<GetLowStockProductsQuery, List<LowStockProductDto>>
{
    private readonly IApplicationDbContext _dbContext;

    public GetLowStockProductsQueryHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<LowStockProductDto>> Handle(GetLowStockProductsQuery request, CancellationToken cancellationToken)
    {
        return await _dbContext.Products
            .Where(p => p.IsActive && !p.IsInfiniteStock && p.Stock <= p.MinStock)
            .OrderBy(p => p.Stock)
            .Select(p => new LowStockProductDto(p.Id, p.Name, p.Sku, p.Stock, p.MinStock, p.Cost))
            .ToListAsync(cancellationToken);
    }
}
