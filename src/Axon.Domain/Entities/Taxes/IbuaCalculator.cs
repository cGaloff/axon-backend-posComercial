namespace Axon.Domain.Entities.Taxes;

/// <summary>
/// Ley 2277 de 2022, Art. 513-6 ET — tarifas plenamente vigentes desde 2025.
/// </summary>
public static class IbuaCalculator
{
    public static decimal RatePerHundredMl(decimal sugarGramsPerHundredMl) => sugarGramsPerHundredMl switch
    {
        < 4m => 0m,
        < 8m => 28m,
        _ => 55m
    };

    public static decimal Calculate(int quantity, decimal volumeInMl, decimal sugarGramsPerHundredMl)
    {
        var rate = RatePerHundredMl(sugarGramsPerHundredMl);
        return quantity * (volumeInMl / 100m) * rate;
    }

    public static decimal PerUnit(decimal volumeInMl, decimal sugarGramsPerHundredMl)
    {
        var rate = RatePerHundredMl(sugarGramsPerHundredMl);
        return (volumeInMl / 100m) * rate;
    }
}
