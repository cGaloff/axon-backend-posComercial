using System.Text.Json;
using Axon.Application.Inventory.Queries;
using Axon.Application.Tests.TestSupport;
using Axon.Domain.Entities.Inventory;

namespace Axon.Application.Tests.Inventory;

public class GetProductAttributeValuesQueryHandlerTests
{
    private static Product ProductWithBrand(string sku, string? brand)
    {
        var product = Product.Create(sku, $"Repuesto {sku}", 1000, 500, 1, Guid.NewGuid(), Guid.NewGuid());
        if (brand is not null)
        {
            product.SetAttributes(new Dictionary<string, JsonElement>
            {
                ["marca"] = JsonSerializer.SerializeToElement(brand)
            });
        }

        return product;
    }

    [Fact]
    public async Task Devuelve_MarcasNormalizadasSinDuplicados()
    {
        await using var db = TestDbContextFactory.Create();
        db.Products.Add(ProductWithBrand("A", "Samsung"));
        db.Products.Add(ProductWithBrand("B", "samsung"));
        db.Products.Add(ProductWithBrand("C", "LG"));
        db.Products.Add(ProductWithBrand("D", null));
        await db.SaveChangesAsync();

        var handler = new GetProductAttributeValuesQueryHandler(db);
        var result = await handler.Handle(new GetProductAttributeValuesQuery("marca"), CancellationToken.None);

        Assert.Equal(new[] { "LG", "SAMSUNG" }, result);
    }

    [Fact]
    public async Task ClaveVacia_DevuelveListaVacia()
    {
        await using var db = TestDbContextFactory.Create();
        var handler = new GetProductAttributeValuesQueryHandler(db);

        var result = await handler.Handle(new GetProductAttributeValuesQuery(""), CancellationToken.None);

        Assert.Empty(result);
    }
}
