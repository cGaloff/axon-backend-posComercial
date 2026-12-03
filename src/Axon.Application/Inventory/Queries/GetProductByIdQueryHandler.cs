using Axon.Application.Interfaces;
using Axon.Application.Inventory.DTOs;
using Axon.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Inventory.Queries;

public class GetProductByIdQueryHandler : IRequestHandler<GetProductByIdQuery, ProductDto>
{
    private readonly IApplicationDbContext _dbContext;

    public GetProductByIdQueryHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ProductDto> Handle(GetProductByIdQuery request, CancellationToken cancellationToken)
    {
        var product = await (
            from p in _dbContext.Products
            join c in _dbContext.Categories on p.CategoryId equals c.Id
            join u in _dbContext.Units on p.UnitId equals u.Id
            where p.Id == request.Id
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
            .SingleOrDefaultAsync(cancellationToken);

        if (product is null)
        {
            throw new DomainException("Producto no encontrado");
        }

        if (!product.IsActive)
        {
            throw new DomainException("Producto inactivo");
        }

        if (product.Taxes.Count > 0)
        {
            var taxTypeIds = product.Taxes.Select(t => t.TaxTypeId).ToList();

            var taxTypesById = await _dbContext.TaxTypes
                .Where(t => taxTypeIds.Contains(t.Id))
                .ToDictionaryAsync(t => t.Id, cancellationToken);

            var resolvedTaxes = product.Taxes
                .Select(t => taxTypesById.TryGetValue(t.TaxTypeId, out var taxType)
                    ? t with { Code = taxType.Code, TaxTypeName = taxType.Name }
                    : t)
                .ToList();

            var totalTaxRate = resolvedTaxes.Sum(t => t.Percentage);

            product = product with
            {
                Taxes = resolvedTaxes,
                PriceWithTax = Math.Round(product.Price * (1 + totalTaxRate / 100m), 2)
            };
        }

        return product;
    }
}
