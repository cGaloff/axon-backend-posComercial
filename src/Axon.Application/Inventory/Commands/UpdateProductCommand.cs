using MediatR;
using MediatRUnit = MediatR.Unit;

namespace Axon.Application.Inventory.Commands;

public record UpdateProductCommand(
    Guid Id,
    string Name,
    string Description,
    decimal Price,
    decimal Cost,
    int MinStock,
    Guid CategoryId,
    Guid UnitId,
    Dictionary<string, string>? Attributes,
    List<ProductTaxRequest>? Taxes = null,
    string? Reference = null,
    Guid? SupplierId = null,
    string? Custom1 = null,
    string? Custom2 = null,
    bool IsPackaged = false,
    bool IsInternal = false,
    decimal? CommissionPercentage = null,
    string? Shelf = null,
    string? ShelfRow = null,
    decimal? DiscountPrice = null,
    decimal? DiscountPercentage = null,
    decimal? DiscountPrice2 = null,
    bool IsInfiniteStock = false,
    DateOnly? ExpirationDate = null,
    decimal? VolumeInMl = null,
    decimal? SugarGramsPerHundredMl = null) : IRequest<MediatRUnit>;
