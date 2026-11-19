using AegisSupply.Domain.Entities;

namespace AegisSupply.Domain.Tests;

public sealed class ResolutionProposalTests
{
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(0, 100_000_000)]
    public void Constructor_rejects_values_outside_persisted_numeric_precision(decimal estimatedCost, decimal estimatedHours)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ResolutionProposal(
            Guid.NewGuid(),
            Guid.NewGuid(),
            StrategyType.Fastest,
            estimatedCost,
            estimatedHours,
            "Test reasoning"));
    }
}
