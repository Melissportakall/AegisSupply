using System.Text.Json;
using AegisSupply.Domain.Entities;
using AegisSupply.Domain.Services;

namespace AegisSupply.LocalTestRunner;

internal sealed record SyntheticStrategyScenario(
    int CriticalStockLevel,
    int RemainingQuantity,
    int MinimumOrderQuantity,
    int RequiredQuantity,
    IReadOnlyList<ProposalStrategySelector.SupplierOffer> Offers,
    IReadOnlyList<ProposalStrategySelector.StrategySelection> Selections)
{
    public static async Task<SyntheticStrategyScenario> LoadAsync(string fixturePath)
    {
        using var fixture = JsonDocument.Parse(await File.ReadAllTextAsync(fixturePath));
        var root = fixture.RootElement;
        var criticalStockLevel = root.GetProperty("criticalStockLevel").GetInt32();
        var remainingQuantity = root.GetProperty("remainingQuantity").GetInt32();
        var minimumOrderQuantity = root.GetProperty("minimumOrderQuantity").GetInt32();
        var requiredQuantity = root.GetProperty("requiredQuantity").GetInt32();
        var expectedQuantity = Math.Max(
            Math.Max(0, criticalStockLevel - remainingQuantity),
            minimumOrderQuantity);
        if (requiredQuantity != expectedQuantity)
            throw new InvalidDataException(
                $"Fixture requiredQuantity is {requiredQuantity}; expected {expectedQuantity} from stock shortfall and MOQ.");

        var offers = root.GetProperty("offers")
            .EnumerateArray()
            .Select(offer => new ProposalStrategySelector.SupplierOffer(
                Guid.Parse(offer.GetProperty("supplierId").GetString()!),
                offer.GetProperty("name").GetString()!,
                offer.GetProperty("availableQuantity").GetInt32(),
                offer.GetProperty("unitPrice").GetDecimal(),
                offer.GetProperty("transportCost").GetDecimal(),
                offer.GetProperty("surchargeRate").GetDecimal(),
                offer.GetProperty("leadTimeDays").GetInt32(),
                offer.GetProperty("reliabilityScore").GetDecimal()))
            .ToArray();
        var selections = ProposalStrategySelector.Select(offers, requiredQuantity);
        var expectedWinners = root.GetProperty("expectedStrategySuppliers");
        foreach (var selection in selections)
        {
            var expectedWinner = expectedWinners
                .GetProperty(selection.Strategy.ToString().ToLowerInvariant())
                .GetString();
            if (!string.Equals(selection.Offer.Name, expectedWinner, StringComparison.Ordinal))
                throw new InvalidDataException(
                    $"Fixture expected {expectedWinner} for {selection.Strategy}, but selector chose {selection.Offer.Name}.");
        }

        return new SyntheticStrategyScenario(
            criticalStockLevel,
            remainingQuantity,
            minimumOrderQuantity,
            requiredQuantity,
            offers,
            selections);
    }

    public int Shortfall => Math.Max(0, CriticalStockLevel - RemainingQuantity);

    public object CreateGeminiContext() => new
    {
        dataNotice = "All supplier offers and prices are synthetic test data, not verified commercial quotes.",
        scenario = new
        {
            CriticalStockLevel,
            RemainingQuantity,
            Shortfall,
            MinimumOrderQuantity,
            RequiredQuantity
        },
        preselectedOptions = Selections.Select(selection => new
        {
            Strategy = selection.Strategy.ToString(),
            Supplier = selection.Offer.Name,
            Quantity = RequiredQuantity,
            selection.Offer.AvailableQuantity,
            selection.Offer.UnitPrice,
            selection.Offer.TransportCost,
            selection.Offer.SurchargeRate,
            selection.EstimatedLandedCost,
            selection.EstimatedHours,
            selection.Offer.ReliabilityScore,
            selection.BalancedScore
        })
    };
}

internal sealed class SyntheticStrategyExplanationSet
{
    public List<SyntheticStrategyExplanation> Explanations { get; set; } = [];
}

internal sealed class SyntheticStrategyExplanation
{
    public string Strategy { get; set; } = string.Empty;
    public string Reasoning { get; set; } = string.Empty;
}
