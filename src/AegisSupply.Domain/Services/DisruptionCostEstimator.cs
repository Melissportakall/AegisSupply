namespace AegisSupply.Domain.Services;

public static class DisruptionCostEstimator
{
    private const decimal MaximumPersistedCost = 9_999_999_999_999_999.99m;

    public static decimal EstimateReplenishmentCost(
        decimal unitPrice,
        int criticalStockLevel,
        int remainingQuantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(unitPrice);
        ArgumentOutOfRangeException.ThrowIfNegative(criticalStockLevel);
        ArgumentOutOfRangeException.ThrowIfNegative(remainingQuantity);

        var unitsToReplenish = Math.Max(0, criticalStockLevel - remainingQuantity);
        var estimate = Math.Round(
            unitsToReplenish * unitPrice,
            2,
            MidpointRounding.AwayFromZero);
        if (estimate > MaximumPersistedCost)
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "Estimated cost exceeds the persisted numeric range.");

        return estimate;
    }
}
