using AegisSupply.Domain.Entities;

namespace AegisSupply.Domain.Services;

public static class ProposalStrategySelector
{
    public sealed record SupplierOffer(
        Guid SupplierId,
        string Name,
        int AvailableQuantity,
        decimal UnitPrice,
        decimal TransportCost,
        decimal SurchargeRate,
        int LeadTimeDays,
        decimal ReliabilityScore);

    public sealed record StrategySelection(
        StrategyType Strategy,
        SupplierOffer Offer,
        decimal EstimatedLandedCost,
        decimal EstimatedHours,
        decimal? BalancedScore);

    private sealed record RankedOffer(
        SupplierOffer Offer,
        decimal LandedCost,
        decimal BalancedScore);

    public static IReadOnlyList<StrategySelection> Select(
        IReadOnlyCollection<SupplierOffer> offers,
        int requiredQuantity)
    {
        ArgumentNullException.ThrowIfNull(offers);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(requiredQuantity);
        if (offers.Count == 0)
            throw new ArgumentException("At least one supplier offer is required.", nameof(offers));
        if (offers.Any(offer => offer is null))
            throw new ArgumentException("Supplier offers cannot contain null values.", nameof(offers));

        ValidateOffers(offers);

        var eligible = offers
            .Where(offer => offer.AvailableQuantity >= requiredQuantity)
            .Select(offer => new RankedOffer(
                offer,
                EstimateLandedCost(offer, requiredQuantity),
                BalancedScore: 0))
            .ToArray();
        if (eligible.Length == 0)
            throw new InvalidOperationException("No supplier has enough available quantity for this disruption.");

        var minCost = eligible.Min(offer => offer.LandedCost);
        var maxCost = eligible.Max(offer => offer.LandedCost);
        var minLeadTime = eligible.Min(offer => offer.Offer.LeadTimeDays);
        var maxLeadTime = eligible.Max(offer => offer.Offer.LeadTimeDays);
        var minReliability = eligible.Min(offer => offer.Offer.ReliabilityScore);
        var maxReliability = eligible.Max(offer => offer.Offer.ReliabilityScore);
        var scored = eligible
            .Select(offer => offer with
            {
                BalancedScore = (
                    NormalizeLowerIsBetter(offer.LandedCost, minCost, maxCost) +
                    NormalizeLowerIsBetter(offer.Offer.LeadTimeDays, minLeadTime, maxLeadTime) +
                    NormalizeHigherIsBetter(offer.Offer.ReliabilityScore, minReliability, maxReliability)) / 3m
            })
            .ToArray();

        var fastest = scored
            .OrderBy(offer => offer.Offer.LeadTimeDays)
            .ThenBy(offer => offer.LandedCost)
            .ThenByDescending(offer => offer.Offer.ReliabilityScore)
            .ThenBy(offer => offer.Offer.Name, StringComparer.Ordinal)
            .First();
        var cheapest = scored
            .OrderBy(offer => offer.LandedCost)
            .ThenBy(offer => offer.Offer.LeadTimeDays)
            .ThenByDescending(offer => offer.Offer.ReliabilityScore)
            .ThenBy(offer => offer.Offer.Name, StringComparer.Ordinal)
            .First();
        var balanced = scored
            .OrderBy(offer => offer.BalancedScore)
            .ThenBy(offer => offer.LandedCost)
            .ThenBy(offer => offer.Offer.LeadTimeDays)
            .ThenByDescending(offer => offer.Offer.ReliabilityScore)
            .ThenBy(offer => offer.Offer.Name, StringComparer.Ordinal)
            .First();

        return
        [
            ToSelection(StrategyType.Fastest, fastest),
            ToSelection(StrategyType.Cheapest, cheapest),
            ToSelection(StrategyType.Balanced, balanced)
        ];
    }

    private static void ValidateOffers(IReadOnlyCollection<SupplierOffer> offers)
    {
        foreach (var offer in offers)
        {
            if (offer.SupplierId == Guid.Empty)
                throw new ArgumentException("Supplier offer ID is required.", nameof(offers));
            if (string.IsNullOrWhiteSpace(offer.Name))
                throw new ArgumentException("Supplier offer name is required.", nameof(offers));
            ArgumentOutOfRangeException.ThrowIfNegative(offer.AvailableQuantity);
            ArgumentOutOfRangeException.ThrowIfNegative(offer.UnitPrice);
            ArgumentOutOfRangeException.ThrowIfNegative(offer.TransportCost);
            ArgumentOutOfRangeException.ThrowIfNegative(offer.SurchargeRate);
            ArgumentOutOfRangeException.ThrowIfNegative(offer.LeadTimeDays);
            if (offer.ReliabilityScore is < 0 or > 1)
                throw new ArgumentOutOfRangeException(nameof(offers), "Reliability scores must be between 0 and 1.");
        }

        if (offers.Select(offer => offer.SupplierId).Distinct().Count() != offers.Count)
            throw new ArgumentException("Supplier offer IDs must be unique.", nameof(offers));
    }

    public static decimal EstimateLandedCost(SupplierOffer offer, int requiredQuantity)
    {
        ArgumentNullException.ThrowIfNull(offer);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(requiredQuantity);

        var goodsCost = offer.UnitPrice * requiredQuantity;
        return Math.Round(
            goodsCost + offer.TransportCost + goodsCost * offer.SurchargeRate,
            2,
            MidpointRounding.AwayFromZero);
    }

    private static decimal NormalizeLowerIsBetter(decimal value, decimal minimum, decimal maximum) =>
        maximum == minimum ? 0 : (value - minimum) / (maximum - minimum);

    private static decimal NormalizeHigherIsBetter(decimal value, decimal minimum, decimal maximum) =>
        maximum == minimum ? 0 : (maximum - value) / (maximum - minimum);

    private static StrategySelection ToSelection(StrategyType strategy, RankedOffer offer) =>
        new(
            strategy,
            offer.Offer,
            offer.LandedCost,
            offer.Offer.LeadTimeDays * 24m,
            strategy == StrategyType.Balanced ? offer.BalancedScore : null);
}
