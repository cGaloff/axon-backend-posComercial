namespace Axon.API.DTOs.Inventory;

public record CreateProductRequest(
    string Sku,
    string Name,
    string Description,
    decimal Price,
    decimal Cost,
    int MinStock,
    Guid CategoryId,
    Guid UnitId,
    Dictionary<string, string>? Attributes,
    List<ProductTaxRequestDto>? Taxes = null,
    int InitialStock = 0,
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
    decimal? SugarGramsPerHundredMl = null);

public record ProductTaxRequestDto(Guid TaxTypeId, decimal Percentage);
