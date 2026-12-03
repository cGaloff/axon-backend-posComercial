using Axon.Domain.Entities.Taxes;

namespace Axon.Domain.Tests.Taxes;

public class IbuaCalculatorTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(3.9, 0)]
    [InlineData(4, 28)]
    [InlineData(7.9, 28)]
    [InlineData(8, 55)]
    [InlineData(15, 55)]
    public void RatePerHundredMl_ReturnsCorrectTier(decimal sugar, decimal expectedRate)
    {
        Assert.Equal(expectedRate, IbuaCalculator.RatePerHundredMl(sugar));
    }

    [Fact]
    public void Calculate_350ml_10gSugar_Returns192_5()
    {
        // 350ml, 10g/100ml → tier ≥8g → $55/100ml
        // 2 units × (350/100) × 55 = 2 × 3.5 × 55 = 385
        var result = IbuaCalculator.Calculate(2, 350m, 10m);
        Assert.Equal(385m, result);
    }

    [Fact]
    public void Calculate_500ml_5gSugar_Returns140()
    {
        // 500ml, 5g/100ml → tier 4-8g → $28/100ml
        // 1 unit × (500/100) × 28 = 5 × 28 = 140
        var result = IbuaCalculator.Calculate(1, 500m, 5m);
        Assert.Equal(140m, result);
    }

    [Fact]
    public void Calculate_ExemptProduct_ReturnsZero()
    {
        var result = IbuaCalculator.Calculate(3, 350m, 2m);
        Assert.Equal(0m, result);
    }

    [Fact]
    public void SaleItem_WithIbuaFixedTax_ComputesCorrectly()
    {
        var ivaId = Guid.NewGuid();
        var ibuaId = Guid.NewGuid();

        // Producto: gaseosa 350ml, 10g azúcar/100ml, precio $2500 (IVA + IBUA incluidos)
        // IBUA per unit = (350/100) × 55 = 192.5
        var ibuaPerUnit = IbuaCalculator.PerUnit(350m, 10m);
        Assert.Equal(192.5m, ibuaPerUnit);

        var item = Axon.Domain.Entities.Sales.SaleItem.Create(
            Guid.NewGuid(), Guid.NewGuid(), "Gaseosa 350ml", "BEB-001",
            unitPrice: 2500m, quantity: 2,
            appliedTaxes: new[]
            {
                (ivaId, "IVA", 19m, (decimal?)null),
                (ibuaId, "IBUA", 0m, (decimal?)ibuaPerUnit)
            });

        // subtotal = 2 × 2500 = 5000
        Assert.Equal(5000m, item.Subtotal);

        // totalFixedTax = 192.5 × 2 = 385
        // subtotalBase = (5000 - 385) / (1 + 19/100) = 4615 / 1.19 = 3878.151...
        var expectedBase = Math.Round((5000m - 385m) / 1.19m, 10);
        Assert.Equal(expectedBase, Math.Round(item.SubtotalBase, 10));

        var ivaTax = item.Taxes.Single(t => t.TaxTypeId == ivaId);
        var ibuaTax = item.Taxes.Single(t => t.TaxTypeId == ibuaId);

        Assert.Equal(19m, ivaTax.Percentage);
        Assert.Equal(0m, ibuaTax.Percentage);
        Assert.Equal(385m, ibuaTax.Amount);

        // IVA amount = base × 19%
        var expectedIva = Math.Round(item.SubtotalBase * 19m / 100m, 10);
        Assert.Equal(expectedIva, Math.Round(ivaTax.Amount, 10));

        // Total tax = IVA + IBUA should roughly equal subtotal - base
        var totalTax = ivaTax.Amount + ibuaTax.Amount;
        Assert.Equal(Math.Round(5000m - item.SubtotalBase, 2), Math.Round(totalTax, 2));
    }
}
