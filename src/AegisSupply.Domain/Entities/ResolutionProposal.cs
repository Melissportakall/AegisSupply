namespace AegisSupply.Domain.Entities;

public enum StrategyType
{
    Fastest,
    Cheapest,
    Balanced
}

public sealed class ResolutionProposal
{
    private ResolutionProposal()
    {
    }

    public ResolutionProposal(
        Guid id,
        Guid disruptionEventId,
        StrategyType strategyType,
        decimal estimatedCost,
        decimal estimatedHours,
        string reasoning)
    {
        if (estimatedCost is < 0 or > 9_999_999_999_999_999.99m)
            throw new ArgumentOutOfRangeException(nameof(estimatedCost));
        if (estimatedHours is < 0 or > 99_999_999.99m)
            throw new ArgumentOutOfRangeException(nameof(estimatedHours));
        if (string.IsNullOrWhiteSpace(reasoning))
            throw new ArgumentException("Proposal reasoning is required.", nameof(reasoning));

        Id = id;
        DisruptionEventId = disruptionEventId;
        StrategyType = strategyType;
        EstimatedCost = estimatedCost;
        EstimatedHours = estimatedHours;
        Reasoning = reasoning;
    }

    public Guid Id { get; private set; }
    public Guid DisruptionEventId { get; private set; }
    public StrategyType StrategyType { get; private set; }
    public decimal EstimatedCost { get; private set; }
    public decimal EstimatedHours { get; private set; }
    public string Reasoning { get; private set; } = string.Empty;
    public bool IsApproved { get; private set; }
}
