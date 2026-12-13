using System.Text.Json;
using AegisSupply.Domain.Entities;
using AegisSupply.Domain.Services;

namespace AegisSupply.Domain.Tests;

public sealed class ProposalStrategySelectorTests
{
    [Fact]
    public void Select_uses_fixture_data_to_choose_each_strategy_winner()
    {
        var scenario = LoadScenario();
        var offers = scenario.Offers
            .Select(offer => new ProposalStrategySelector.SupplierOffer(
                Guid.Parse(offer.SupplierId),
                offer.Name,
                offer.AvailableQuantity,
                offer.UnitPrice,
                offer.TransportCost,
                offer.SurchargeRate,
                offer.LeadTimeDays,
                offer.ReliabilityScore))
            .ToArray();

        Assert.Equal(
            Math.Max(
                scenario.CriticalStockLevel - scenario.RemainingQuantity,
                scenario.MinimumOrderQuantity),
            scenario.RequiredQuantity);

        var selections = ProposalStrategySelector.Select(offers, scenario.RequiredQuantity);

        Assert.Equal(3, selections.Count);
        Assert.Equal(
            scenario.ExpectedStrategySuppliers.Fastest,
            selections.Single(selection => selection.Strategy == StrategyType.Fastest).Offer.Name);
        Assert.Equal(
            scenario.ExpectedStrategySuppliers.Cheapest,
            selections.Single(selection => selection.Strategy == StrategyType.Cheapest).Offer.Name);
        Assert.Equal(
            scenario.ExpectedStrategySuppliers.Balanced,
            selections.Single(selection => selection.Strategy == StrategyType.Balanced).Offer.Name);

        Assert.Equal(
            137.20m,
            selections.Single(selection => selection.Strategy == StrategyType.Fastest).EstimatedLandedCost);
        Assert.Equal(
            85.00m,
            selections.Single(selection => selection.Strategy == StrategyType.Cheapest).EstimatedLandedCost);
        Assert.Equal(
            100.00m,
            selections.Single(selection => selection.Strategy == StrategyType.Balanced).EstimatedLandedCost);
        Assert.All(
            selections,
            selection => Assert.DoesNotContain("Insufficient-Capacity", selection.Offer.Name));
    }

    [Fact]
    public void Select_throws_when_no_offer_can_cover_the_required_quantity()
    {
        var insufficientOffer = new ProposalStrategySelector.SupplierOffer(
            Guid.NewGuid(),
            "Insufficient supplier",
            AvailableQuantity: 9,
            UnitPrice: 1m,
            TransportCost: 0m,
            SurchargeRate: 0m,
            LeadTimeDays: 1,
            ReliabilityScore: 1m);

        var exception = Assert.Throws<InvalidOperationException>(
            () => ProposalStrategySelector.Select([insufficientOffer], requiredQuantity: 10));

        Assert.Contains("No supplier has enough available quantity", exception.Message);
    }

    private static ProposalScenario LoadScenario()
    {
        var fixturePath = Path.Combine(
            AppContext.BaseDirectory,
            "Fixtures",
            "proposal-strategy-scenario.json");
        var json = File.ReadAllText(fixturePath);
        return JsonSerializer.Deserialize<ProposalScenario>(
                   json,
                   new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
               ?? throw new InvalidOperationException($"Could not deserialize fixture at {fixturePath}.");
    }

    private sealed class ProposalScenario
    {
        public int CriticalStockLevel { get; init; }
        public int RemainingQuantity { get; init; }
        public int MinimumOrderQuantity { get; init; }
        public int RequiredQuantity { get; init; }
        public List<OfferFixture> Offers { get; init; } = [];
        public ExpectedStrategySuppliers ExpectedStrategySuppliers { get; init; } = new();
    }

    private sealed class OfferFixture
    {
        public string SupplierId { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public int AvailableQuantity { get; init; }
        public decimal UnitPrice { get; init; }
        public decimal TransportCost { get; init; }
        public decimal SurchargeRate { get; init; }
        public int LeadTimeDays { get; init; }
        public decimal ReliabilityScore { get; init; }
    }

    private sealed class ExpectedStrategySuppliers
    {
        public string Fastest { get; init; } = string.Empty;
        public string Cheapest { get; init; } = string.Empty;
        public string Balanced { get; init; } = string.Empty;
    }
}
