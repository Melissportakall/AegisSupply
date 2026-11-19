using AegisSupply.Domain.Services;

namespace AegisSupply.Domain.Tests;

public sealed class DisruptionCostEstimatorTests
{
    [Theory]
    [InlineData(12.35, 10, 5, 61.75)]
    [InlineData(12.35, 10, 10, 0)]
    [InlineData(12.35, 10, 12, 0)]
    public void EstimateReplenishmentCost_uses_only_the_positive_shortfall(
        decimal unitPrice,
        int criticalStockLevel,
        int remainingQuantity,
        decimal expected)
    {
        Assert.Equal(
            expected,
            DisruptionCostEstimator.EstimateReplenishmentCost(
                unitPrice,
                criticalStockLevel,
                remainingQuantity));
    }

    [Fact]
    public void EstimateReplenishmentCost_rejects_negative_inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DisruptionCostEstimator.EstimateReplenishmentCost(-1, 10, 5));
    }
}
