using Axon.Application.Common.Models;
using Axon.Application.Interfaces;
using Axon.Application.Inventory.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Inventory.Queries;

public class GetProductsQueryHandler : IRequestHandler<GetProductsQuery, PagedResult<ProductDto>>
{
    private readonly IApplicationDbContext _dbContext;

    public GetProductsQueryHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<ProductDto>> Handle(GetProductsQuery request, CancellationToken cancellationToken)
    {
        var query = _dbContext.Products.Where(p => p.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var pattern = $"%{request.Search}%";
            query = query.Where(p => EF.Functions.ILike(p.Name, pattern) || EF.Functions.ILike(p.Sku, pattern));
        }

        if (request.CategoryId.HasValue)
        {
            query = query.Where(p => p.CategoryId == request.CategoryId.Value);
        }

        if (request.UnitId.HasValue)
        {
            query = query.Where(p => p.UnitId == request.UnitId.Value);
        }

        if (request.OnlyInStock == true)
        {
            query = query.Where(p => p.Stock > 0 || p.IsInfiniteStock);
        }
        else if (request.OnlyInStock == false)
        {
            query = query.Where(p => p.Stock <= 0);
        }

        if (request.MinPrice.HasValue)
        {
            query = query.Where(p => p.Price >= request.MinPrice.Value);
        }

        if (request.MaxPrice.HasValue)
        {
            query = query.Where(p => p.Price <= request.MaxPrice.Value);
        }

        if (request.AttributeFilters is { Count: > 0 })
        {
            foreach (var (key, value) in request.AttributeFilters)
            {
                var filter = new Dictionary<string, string> { [key] = value };
                query = query.Where(p => EF.Functions.JsonContains(p.Attributes, filter));
            }
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await (
            from p in query
            join c in _dbContext.Categories on p.CategoryId equals c.Id
            join u in _dbContext.Units on p.UnitId equals u.Id
            orderby p.Name
            select new ProductDto(
                p.Id,
                p.Sku,
                p.Name,
                p.Description,
                p.Price,
                p.Price,
                p.Cost,
                p.Stock,
                p.MinStock,
                c.Name,
                u.Name,
                u.Abbreviation,
                p.Attributes,
                p.Stock <= p.MinStock && !p.IsInfiniteStock,
                p.IsActive,
                p.Taxes.Select(t => new ProductTaxDto(t.TaxTypeId, default, string.Empty, t.Percentage)).ToList(),
                p.Reference,
                p.Custom1,
                p.Custom2,
                p.IsPackaged,
                p.IsInternal,
                p.CommissionPercentage,
                p.Shelf,
                p.ShelfRow,
                p.SupplierId,
                p.DiscountPrice,
                p.DiscountPercentage,
                p.DiscountPrice2,
                p.IsInfiniteStock,
                p.ExpirationDate,
                p.VolumeInMl,
                p.SugarGramsPerHundredMl))
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var itemsWithTaxNames = await ResolveTaxTypeNamesAsync(items, cancellationToken);

        return new PagedResult<ProductDto>(totalCount, request.Page, request.PageSize, itemsWithTaxNames);
    }

    private async Task<List<ProductDto>> ResolveTaxTypeNamesAsync(List<ProductDto> products, CancellationToken cancellationToken)
    {
        var taxTypeIds = products.SelectMany(p => p.Taxes).Select(t => t.TaxTypeId).Distinct().ToList();

        if (taxTypeIds.Count == 0)
        {
            return products;
        }

        var taxTypesById = await _dbContext.TaxTypes
            .Where(t => taxTypeIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, cancellationToken);

        return products
            .Select(p =>
            {
                var resolvedTaxes = p.Taxes
                    .Select(t => taxTypesById.TryGetValue(t.TaxTypeId, out var taxType)
                        ? t with { Code = taxType.Code, TaxTypeName = taxType.Name }
                        : t)
                    .ToList();
                var totalTaxRate = resolvedTaxes.Sum(t => t.Percentage);
                return p with
                {
                    Taxes = resolvedTaxes,
                    PriceWithTax = Math.Round(p.Price * (1 + totalTaxRate / 100m), 2)
                };
            })
            .ToList();
    }
}
