using MediatR;

namespace Axon.Application.Reports.Queries;

public record GetLowStockProductsQuery : IRequest<List<LowStockProductDto>>;

public record LowStockProductDto(
    Guid ProductId,
    string Name,
    string? Sku,
    int Stock,
    int MinStock,
    decimal Cost);
