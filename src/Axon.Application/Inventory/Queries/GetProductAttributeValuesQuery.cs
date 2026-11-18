using System.Text.Json;
using Axon.Application.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Inventory.Queries;

// Valores ya registrados de un atributo (p. ej. "marca"), para que el frontend
// los sugiera y no se dupliquen ("Samsung" vs "samsung"). Se normalizan a
// MAYÚSCULAS y se devuelven sin repetir.
public record GetProductAttributeValuesQuery(string Key) : IRequest<List<string>>;

public class GetProductAttributeValuesQueryHandler : IRequestHandler<GetProductAttributeValuesQuery, List<string>>
{
    private readonly IApplicationDbContext _dbContext;

    public GetProductAttributeValuesQueryHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<string>> Handle(GetProductAttributeValuesQuery request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Key))
        {
            return new List<string>();
        }

        var key = request.Key.Trim();

        var attributeMaps = await _dbContext.Products
            .AsNoTracking()
            .Where(p => p.IsActive)
            .Select(p => p.Attributes)
            .ToListAsync(cancellationToken);

        return attributeMaps
            .Select(attrs => attrs.TryGetValue(key, out var value) ? ToText(value) : null)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!.Trim().ToUpperInvariant())
            .Distinct()
            .OrderBy(v => v)
            .ToList();
    }

    private static string? ToText(JsonElement element) =>
        element.ValueKind == JsonValueKind.String ? element.GetString() : element.ToString();
}
