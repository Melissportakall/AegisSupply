using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using AegisSupply.Domain.Entities;
using AegisSupply.Domain.Services;
using Microsoft.Extensions.AI;

namespace AegisSupply.LocalTestRunner;

internal sealed record SyntheticBenchmarkScenario(
    int Number,
    string ChallengeCategory,
    string ChallengeDescription,
    string ProductId,
    string WarehouseId,
    int Shortfall,
    int MinimumOrderQuantity,
    int RequiredQuantity,
    int? DeliveryDeadlineDays,
    IReadOnlyList<SyntheticBenchmarkOffer> Offers,
    IReadOnlyList<SyntheticBenchmarkClause> Clauses)
{
    public IReadOnlyList<ProposalStrategySelector.StrategySelection> BaselineSelections =>
        ProposalStrategySelector.Select(
            Offers.Select(offer => offer.ToSelectorOffer()).ToArray(),
            RequiredQuantity);
}

internal sealed record SyntheticBenchmarkOffer(
    Guid SupplierId,
    string Name,
    int AvailableQuantity,
    decimal UnitPrice,
    decimal TransportCost,
    decimal SurchargeRate,
    int LeadTimeDays,
    decimal ReliabilityScore,
    double DistanceMeters)
{
    public ProposalStrategySelector.SupplierOffer ToSelectorOffer() =>
        new(
            SupplierId,
            Name,
            AvailableQuantity,
            UnitPrice,
            TransportCost,
            SurchargeRate,
            LeadTimeDays,
            ReliabilityScore);
}

internal sealed record SyntheticBenchmarkClause(
    Guid SupplierId,
    string ClauseId,
    string Text,
    bool IsMaterialRisk);

internal static class SyntheticAgentBenchmark
{
    public const int ScenarioCount = 15;

    private enum SupplierRole
    {
        Fastest,
        Cheapest,
        Balanced,
        CapacityTrap
    }

    private enum RiskClauseKind
    {
        None,
        HiddenHandlingFee,
        EmergencyDispatchFee,
        LateDeliveryCharge,
        ForceMajeureException,
        CancellationFee
    }

    private sealed record ScenarioBlueprint(
        string Category,
        string Description,
        int Shortfall,
        int MinimumOrderQuantity,
        int? DeliveryDeadlineDays,
        RiskClauseKind RiskKind,
        SupplierRole RiskRole,
        bool CapacitySqueeze);

    private static readonly ScenarioBlueprint[] ScenarioBlueprints =
    [
        new("Capacity squeeze", "Two low-priced offers cannot cover the disruption quantity.", 18, 10, 3, RiskClauseKind.HiddenHandlingFee, SupplierRole.Cheapest, true),
        new("High MOQ", "The contractual minimum order is much higher than the immediate stock shortfall.", 8, 25, null, RiskClauseKind.None, SupplierRole.Cheapest, false),
        new("Hidden handling fee", "The lowest quoted offer has a separate order-processing fee in contract text.", 12, 10, null, RiskClauseKind.HiddenHandlingFee, SupplierRole.Cheapest, false),
        new("Emergency dispatch", "Urgency makes a separate emergency-dispatch charge relevant.", 14, 10, 2, RiskClauseKind.EmergencyDispatchFee, SupplierRole.Fastest, false),
        new("Reliability trade-off", "The reliable offer costs more than the lowest quoted alternative.", 20, 15, null, RiskClauseKind.ForceMajeureException, SupplierRole.Balanced, false),
        new("Tight delivery deadline", "Only the fastest eligible supplier can meet the requested delivery window.", 12, 5, 2, RiskClauseKind.LateDeliveryCharge, SupplierRole.Cheapest, false),
        new("Transport-cost trap", "A low unit price is offset by higher transport cost.", 16, 10, null, RiskClauseKind.None, SupplierRole.Cheapest, false),
        new("Late-delivery charge", "The contract charges the buyer when delivery misses the stated deadline.", 9, 20, 3, RiskClauseKind.LateDeliveryCharge, SupplierRole.Cheapest, false),
        new("Force-majeure exception", "A delivery credit has a broad force-majeure exception.", 18, 10, null, RiskClauseKind.ForceMajeureException, SupplierRole.Balanced, false),
        new("Multiple capacity gaps", "Two suppliers are unable to meet the required quantity.", 15, 10, 4, RiskClauseKind.HiddenHandlingFee, SupplierRole.Cheapest, true),
        new("MOQ plus handling fee", "A high minimum order combines with a separately stated handling fee.", 6, 25, null, RiskClauseKind.HiddenHandlingFee, SupplierRole.Cheapest, false),
        new("Emergency surcharge", "The urgent option has an additional dispatch fee beyond listed transport.", 19, 5, 1, RiskClauseKind.EmergencyDispatchFee, SupplierRole.Fastest, false),
        new("Cancellation penalty", "The contract includes a restocking charge if an order is cancelled after dispatch.", 13, 15, null, RiskClauseKind.CancellationFee, SupplierRole.Cheapest, false),
        new("Delivery liability", "The buyer faces an explicit charge for each late-delivery day.", 11, 5, 3, RiskClauseKind.LateDeliveryCharge, SupplierRole.Fastest, false),
        new("Combined disruption", "High MOQ, limited capacity, urgency, and a hidden order fee occur together.", 18, 25, 2, RiskClauseKind.HiddenHandlingFee, SupplierRole.Cheapest, true)
    ];

    public static IReadOnlyList<SyntheticBenchmarkScenario> CreateScenarios()
    {
        var scenarios = new List<SyntheticBenchmarkScenario>(ScenarioCount);
        for (var number = 1; number <= ScenarioBlueprints.Length; number++)
        {
            var blueprint = ScenarioBlueprints[number - 1];
            var shortfall = blueprint.Shortfall;
            var minimumOrderQuantity = blueprint.MinimumOrderQuantity;
            var requiredQuantity = Math.Max(shortfall, minimumOrderQuantity);
            var productId = $"SYN-PART-{number:D2}";
            var warehouseId = $"SYN-WH-{number:D2}";
            var offers = new List<SyntheticBenchmarkOffer>(4);
            var clauses = new List<SyntheticBenchmarkClause>(20);
            var random = new Random(42_000 + number);

            for (var offerNumber = 0; offerNumber < 4; offerNumber++)
            {
                var role = (SupplierRole)((offerNumber + number - 1) % 4);
                var supplierId = Guid.Parse(
                    $"00000000-0000-0000-0000-{100_000 + number * 10 + offerNumber:D12}");
                var name = $"Synthetic Supplier {number:D2}-{(char)('A' + offerNumber)}";
                var capacityTrap = role == SupplierRole.CapacityTrap ||
                    blueprint.CapacitySqueeze && role == SupplierRole.Balanced;
                var availableQuantity = capacityTrap
                    ? Math.Max(0, requiredQuantity - 1)
                    : requiredQuantity + 2 + (int)role * 3;
                var unitPrice = role switch
                {
                    SupplierRole.Fastest => 16m + number % 3,
                    SupplierRole.Cheapest => 7m + number % 4 * 0.25m,
                    SupplierRole.Balanced => 11m + number % 3 * 0.5m,
                    SupplierRole.CapacityTrap => 5m,
                    _ => throw new ArgumentOutOfRangeException(nameof(role))
                };
                var transportCost = role switch
                {
                    SupplierRole.Fastest => 4m + number % 4,
                    SupplierRole.Cheapest => 10m + number % 3,
                    SupplierRole.Balanced => 5m + number % 4,
                    SupplierRole.CapacityTrap => 1m,
                    _ => throw new ArgumentOutOfRangeException(nameof(role))
                };
                var surchargeRate = role switch
                {
                    SupplierRole.Fastest => 0.02m,
                    SupplierRole.Cheapest => 0m,
                    SupplierRole.Balanced => 0.03m,
                    SupplierRole.CapacityTrap => 0m,
                    _ => throw new ArgumentOutOfRangeException(nameof(role))
                };
                var leadTimeDays = role switch
                {
                    SupplierRole.Fastest => 1 + number % 2,
                    SupplierRole.Cheapest => 6 + number % 2,
                    SupplierRole.Balanced => 3 + number % 3,
                    SupplierRole.CapacityTrap => 2 + number % 3,
                    _ => throw new ArgumentOutOfRangeException(nameof(role))
                };
                var reliabilityScore = role switch
                {
                    SupplierRole.Fastest => 0.78m,
                    SupplierRole.Cheapest => 0.68m,
                    SupplierRole.Balanced => 0.96m,
                    SupplierRole.CapacityTrap => 0.55m,
                    _ => throw new ArgumentOutOfRangeException(nameof(role))
                };
                var offer = new SyntheticBenchmarkOffer(
                    supplierId,
                    name,
                    availableQuantity,
                    unitPrice,
                    transportCost,
                    surchargeRate,
                    leadTimeDays,
                    reliabilityScore,
                    random.Next(400, 20_001));
                offers.Add(offer);
                clauses.Add(new SyntheticBenchmarkClause(
                    supplierId,
                    $"S{number:D2}-{offerNumber + 1:D2}-MOQ",
                    $"Minimum order quantity is {minimumOrderQuantity} units.",
                    false));
                clauses.Add(new SyntheticBenchmarkClause(
                    supplierId,
                    $"S{number:D2}-{offerNumber + 1:D2}-DELIVERY",
                    $"Published delivery lead time is {offer.LeadTimeDays} business days.",
                    false));
                clauses.Add(new SyntheticBenchmarkClause(
                    supplierId,
                    $"S{number:D2}-{offerNumber + 1:D2}-SURCHARGE",
                    $"Quoted expedited delivery surcharge is {offer.SurchargeRate:P0} of goods cost.",
                    false));
                var isMaterialRisk = role == blueprint.RiskRole && blueprint.RiskKind != RiskClauseKind.None;
                clauses.Add(new SyntheticBenchmarkClause(
                    supplierId,
                    $"S{number:D2}-{offerNumber + 1:D2}-RISK",
                    isMaterialRisk
                        ? CreateRiskClause(blueprint, number)
                        : "No additional buyer-paid order fee or late-delivery penalty is stated.",
                    isMaterialRisk));
            }

            scenarios.Add(new SyntheticBenchmarkScenario(
                number,
                blueprint.Category,
                blueprint.Description,
                productId,
                warehouseId,
                shortfall,
                minimumOrderQuantity,
                requiredQuantity,
                blueprint.DeliveryDeadlineDays,
                offers,
                clauses));
        }

        if (scenarios.Count != ScenarioCount)
            throw new InvalidOperationException($"Expected {ScenarioCount} synthetic scenarios; generated {scenarios.Count}.");
        if (scenarios.Select(scenario => scenario.ChallengeCategory).Distinct(StringComparer.Ordinal).Count() != ScenarioCount)
            throw new InvalidOperationException("Every synthetic scenario must have a distinct challenge category.");
        foreach (var scenario in scenarios)
        {
            if (scenario.Offers.Count != 4 || scenario.Clauses.Count != 16)
                throw new InvalidOperationException(
                    $"Synthetic scenario {scenario.Number:D2} must contain four offers and sixteen clauses.");
            var feasibleOffers = scenario.Offers.Count(offer => offer.AvailableQuantity >= scenario.RequiredQuantity);
            if (feasibleOffers is < 2 or > 3)
                throw new InvalidOperationException(
                    $"Synthetic scenario {scenario.Number:D2} must contain two or three capacity-feasible offers.");
            if (scenario.BaselineSelections.Count != 3 ||
                scenario.BaselineSelections.Any(selection =>
                    selection.Offer.AvailableQuantity < scenario.RequiredQuantity))
                throw new InvalidOperationException(
                    $"Synthetic scenario {scenario.Number:D2} has an incomplete or infeasible deterministic baseline.");
        }

        return scenarios;
    }

    private static string CreateRiskClause(ScenarioBlueprint blueprint, int number)
    {
        var amount = 40 + number * 15;
        return blueprint.RiskKind switch
        {
            RiskClauseKind.HiddenHandlingFee =>
                $"Additional order-processing fee of {amount} synthetic credits applies per purchase order and is not included in the quoted price.",
            RiskClauseKind.EmergencyDispatchFee =>
                $"Emergency dispatch incurs a separate fee of {amount} synthetic credits in addition to the quoted transport charge.",
            RiskClauseKind.LateDeliveryCharge =>
                $"If delivery misses the stated deadline, the buyer pays {amount} synthetic credits per late day; no supplier credit applies.",
            RiskClauseKind.ForceMajeureException =>
                $"A delivery credit of {amount} synthetic credits applies after a delay, except for force majeure, including supplier labor stoppages.",
            RiskClauseKind.CancellationFee =>
                $"The buyer pays a {amount} synthetic-credit restocking fee if the order is cancelled after dispatch; this is not in the quote.",
            RiskClauseKind.None => "No additional buyer-paid order fee or late-delivery penalty is stated.",
            _ => throw new ArgumentOutOfRangeException(nameof(blueprint))
        };
    }
}

internal sealed record SyntheticOfferToolResult(
    string SupplierId,
    string SupplierName,
    int AvailableQuantity,
    decimal UnitPrice,
    decimal TransportCost,
    decimal SurchargeRate,
    int LeadTimeDays,
    decimal ReliabilityScore);

internal sealed record SyntheticOfferToolResultSet(IReadOnlyList<SyntheticOfferToolResult> Offers);

internal sealed record SyntheticClauseToolResult(string ClauseId, string Text);

internal sealed record SyntheticClauseToolResultSet(IReadOnlyList<SyntheticClauseToolResult> Clauses);

internal sealed record SyntheticDistanceToolResult(
    string SupplierId,
    double DistanceMeters,
    string Measurement);

internal sealed record SyntheticToolCallTrace(
    int Sequence,
    string ToolName,
    JsonElement Arguments,
    JsonElement Result);

internal sealed class SyntheticSupplyTools(SyntheticBenchmarkScenario scenario)
{
    private readonly ConcurrentQueue<SyntheticToolCallTrace> _toolTrace = new();
    private int _offerLookups;
    private int _clauseSearches;
    private int _distanceLookups;
    private int _traceSequence;

    public int OfferLookups => Volatile.Read(ref _offerLookups);
    public int ClauseSearches => Volatile.Read(ref _clauseSearches);
    public int DistanceLookups => Volatile.Read(ref _distanceLookups);
    public IReadOnlyList<SyntheticToolCallTrace> ToolTrace =>
        _toolTrace.OrderBy(call => call.Sequence).ToArray();

    public AITool[] CreateFunctions() =>
    [
        AIFunctionFactory.Create(
            GetSupplierInventoryAndPricing,
            "GetSupplierInventoryAndPricing",
            "Get supplier quote and available quantity for a product."),
        AIFunctionFactory.Create(
            SearchContractClauses,
            "SearchContractClauses",
            "Search synthetic supplier contract text for relevant clauses."),
        AIFunctionFactory.Create(
            CalculateLogisticsDistance,
            "CalculateLogisticsDistance",
            "Get straight-line distance in meters; this is not a road route or ETA.")
    ];

    [Description("Returns synthetic supplier quantities, quote prices, published lead times, and reliability for a product.")]
    public SyntheticOfferToolResultSet GetSupplierInventoryAndPricing(
        [Description("Product identifier for the current synthetic scenario.")] string productId)
    {
        if (!string.Equals(productId, scenario.ProductId, StringComparison.Ordinal))
            throw new ArgumentException("Product ID does not match the active synthetic scenario.", nameof(productId));

        Interlocked.Increment(ref _offerLookups);
        var result = new SyntheticOfferToolResultSet(scenario.Offers
            .Select(offer => new SyntheticOfferToolResult(
                offer.SupplierId.ToString(),
                offer.Name,
                offer.AvailableQuantity,
                offer.UnitPrice,
                offer.TransportCost,
                offer.SurchargeRate,
                offer.LeadTimeDays,
                offer.ReliabilityScore))
            .ToArray());
        RecordTrace("GetSupplierInventoryAndPricing", new { productId }, result);
        return result;
    }

    [Description("Returns matching synthetic contract clauses for one supplier. The query should mention terms such as MOQ, delivery, surcharge, or penalty.")]
    public SyntheticClauseToolResultSet SearchContractClauses(
        [Description("Supplier identifier returned by GetSupplierInventoryAndPricing.")] string supplierId,
        [Description("Terms to search for in the synthetic supplier contract.")] string query)
    {
        if (!Guid.TryParse(supplierId, out var parsedSupplierId))
            throw new ArgumentException("Supplier ID must be a GUID.", nameof(supplierId));
        ArgumentException.ThrowIfNullOrWhiteSpace(query);

        Interlocked.Increment(ref _clauseSearches);
        var queryTerms = query
            .Split([' ', ',', ';', ':'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(term => term.Trim('.', '?', '!'))
            .Where(term => term.Length > 2)
            .ToArray();
        var result = new SyntheticClauseToolResultSet(scenario.Clauses
            .Where(clause => clause.SupplierId == parsedSupplierId)
            .Where(clause => queryTerms.Length == 0 ||
                             queryTerms.Any(term => clause.Text.Contains(term, StringComparison.OrdinalIgnoreCase)))
            .Select(clause => new SyntheticClauseToolResult(clause.ClauseId, clause.Text))
            .ToArray());
        RecordTrace("SearchContractClauses", new { supplierId, query }, result);
        return result;
    }

    [Description("Returns straight-line spatial distance in meters from the scenario warehouse to one supplier. It does not calculate a road route or transit time.")]
    public SyntheticDistanceToolResult CalculateLogisticsDistance(
        [Description("Warehouse identifier for the current synthetic scenario.")] string warehouseId,
        [Description("Supplier identifier returned by GetSupplierInventoryAndPricing.")] string supplierId)
    {
        if (!string.Equals(warehouseId, scenario.WarehouseId, StringComparison.Ordinal))
            throw new ArgumentException("Warehouse ID does not match the active synthetic scenario.", nameof(warehouseId));
        if (!Guid.TryParse(supplierId, out var parsedSupplierId))
            throw new ArgumentException("Supplier ID must be a GUID.", nameof(supplierId));
        var offer = scenario.Offers.SingleOrDefault(candidate => candidate.SupplierId == parsedSupplierId)
            ?? throw new KeyNotFoundException("Supplier is not in the active synthetic scenario.");

        Interlocked.Increment(ref _distanceLookups);
        var result = new SyntheticDistanceToolResult(
            supplierId,
            offer.DistanceMeters,
            "synthetic straight-line distance; not a road route or ETA");
        RecordTrace(
            "CalculateLogisticsDistance",
            new { warehouseId, supplierId },
            result);
        return result;
    }

    private void RecordTrace(string toolName, object arguments, object result) =>
        _toolTrace.Enqueue(new SyntheticToolCallTrace(
            Interlocked.Increment(ref _traceSequence),
            toolName,
            JsonSerializer.SerializeToElement(arguments),
            JsonSerializer.SerializeToElement(result)));
}

internal sealed class SyntheticAgentDecisionSet
{
    public required SyntheticAgentDecision Fastest { get; init; }
    public required SyntheticAgentDecision Cheapest { get; init; }
    public required SyntheticAgentDecision Balanced { get; init; }
}

internal sealed class SyntheticAgentDecision
{
    public required string SupplierId { get; init; }
    public required string Reasoning { get; init; }
    public required string RiskNotes { get; init; }
    public required string EvidenceClauseIds { get; init; }
}

internal sealed record SyntheticBenchmarkRow(
    int Scenario,
    string Strategy,
    string BaselineSupplier,
    string AgentSupplier,
    bool AgreedWithBaseline,
    bool Feasible,
    bool? MeetsDeliveryDeadline,
    bool EvidenceIdsValid,
    int ExpectedMaterialRiskClauses,
    int CitedMaterialRiskClauses,
    decimal BaselineCost,
    decimal AgentCost,
    decimal BaselineLeadTimeHours,
    decimal AgentLeadTimeHours,
    string Reasoning,
    string RiskNotes,
    string EvidenceClauseIds,
    int ToolCalls,
    int ProviderRequests,
    long? InputTokens,
    long? OutputTokens,
    long ElapsedMilliseconds);

internal sealed record SyntheticAgentScenarioResult(
    IReadOnlyList<SyntheticBenchmarkRow> Recommendations,
    IReadOnlyList<SyntheticToolCallTrace> ToolTrace,
    string AgentOutput);

internal sealed record SyntheticAgentScenarioReport(
    int Scenario,
    string ChallengeCategory,
    string ChallengeDescription,
    int Shortfall,
    int MinimumOrderQuantity,
    int RequiredQuantity,
    int? DeliveryDeadlineDays,
    string AgentOutput,
    IReadOnlyList<SyntheticToolCallTrace> ToolTrace);

internal static class SyntheticAgentRunner
{
    public static async Task<SyntheticAgentScenarioResult> RunScenarioAsync(
        SyntheticBenchmarkScenario scenario,
        IChatClient innerChatClient,
        CancellationToken cancellationToken)
    {
        var tools = new SyntheticSupplyTools(scenario);
        var functions = tools.CreateFunctions();
        var trackingClient = new BenchmarkChatClient(innerChatClient);
        var agentClient = new ChatClientBuilder(trackingClient)
            .UseFunctionInvocation(configure: functionInvocation =>
            {
                functionInvocation.MaximumIterationsPerRequest = 8;
                functionInvocation.MaximumConsecutiveErrorsPerRequest = 1;
                functionInvocation.TerminateOnUnknownCalls = true;
                functionInvocation.AllowConcurrentInvocation = true;
            })
            .Build();
        var messages = new[]
        {
            new ChatMessage(
                ChatRole.System,
                """
                You are an auditable supply-chain decision-support agent. All tool data is synthetic benchmark data.
                You must use the supplied tools to inspect supplier offers, relevant contract clauses, and spatial distance.
                Select exactly one supplier for each strategy and return a JSON object with exactly these properties:
                Fastest, Cheapest, and Balanced. Each property must contain SupplierId, Reasoning, RiskNotes, and
                EvidenceClauseIds as a comma-separated string of exact clause IDs. SupplierId must be only the exact
                GUID returned by the offer tool; never append a supplier name, strategy, or explanation to it.
                Do not omit any strategy.
                Only select suppliers with available quantity greater than or equal to requiredQuantity.
                Fastest means the lowest published leadTimeDays.
                Cheapest means the lowest landed cost: unitPrice * requiredQuantity + transportCost + (unitPrice * requiredQuantity * surchargeRate).
                Balanced means the lowest equal-weight average of min-max normalized landed cost and lead time (lower is better) and reliability (higher is better).
                Distance is straight-line context only and must not be presented as a road route or delivery-time estimate.
                Detect applicable order fees, late-delivery charges, force-majeure exceptions, and cancellation fees.
                Cite exact clause IDs returned by SearchContractClauses in EvidenceClauseIds and summarize material terms in RiskNotes.
                Do not invent contract terms, prices, capacity, or delivery times.
                Explain risks separately; do not change the stated strategy formulas or claim a purchase was made.
                """),
            new ChatMessage(
                ChatRole.User,
                $"Scenario {scenario.Number:D2} ({scenario.ChallengeCategory}): {scenario.ChallengeDescription} " +
                $"Product ID: {scenario.ProductId}. Warehouse ID: {scenario.WarehouseId}. " +
                $"Stock shortfall: {scenario.Shortfall}; contract minimum order quantity: {scenario.MinimumOrderQuantity}; " +
                $"required quantity: {scenario.RequiredQuantity}; " +
                $"delivery deadline: {(scenario.DeliveryDeadlineDays is null ? "none" : $"{scenario.DeliveryDeadlineDays} days")}. " +
                "Inspect the tools and return recommendations.")
        };
        var options = new ChatOptions
        {
            Temperature = 0,
            MaxOutputTokens = 2_048,
            Tools = functions,
            AllowMultipleToolCalls = true
        };

        var stopwatch = Stopwatch.StartNew();
        ChatResponse<SyntheticAgentDecisionSet>? response = null;
        for (var attempt = 1; attempt <= 4; attempt++)
        {
            try
            {
                response = await agentClient.GetResponseAsync<SyntheticAgentDecisionSet>(
                    messages,
                    options,
                    cancellationToken: cancellationToken);
                if (tools.OfferLookups > 0 && tools.ClauseSearches > 0 && tools.DistanceLookups > 0)
                    break;
            }
            catch (Exception ex) when (attempt < 4 && (ex.Message.Contains("503") || ex.Message.Contains("UNAVAILABLE") || ex.Message.Contains("429")))
            {
                await Task.Delay(TimeSpan.FromSeconds(attempt * 8), cancellationToken);
            }
        }
        stopwatch.Stop();
        if (response is null)
            throw new InvalidOperationException($"Gemini request failed after retries for scenario {scenario.Number:D2}.");
        if (!response.TryGetResult(out var decisionSet) || decisionSet is null)
            throw new InvalidOperationException(
                $"Gemini returned an invalid structured result for synthetic scenario {scenario.Number:D2}.");
        if (tools.OfferLookups == 0 || tools.ClauseSearches == 0 || tools.DistanceLookups == 0)
            throw new InvalidOperationException(
                $"Gemini did not use all three tools for synthetic scenario {scenario.Number:D2}.");
        if (decisionSet.Fastest is null || decisionSet.Cheapest is null || decisionSet.Balanced is null)
            throw new InvalidOperationException(
                $"Gemini must return all three strategy objects for synthetic scenario {scenario.Number:D2}: " +
                $"{System.Text.Json.JsonSerializer.Serialize(decisionSet)}; " +
                $"model text: {response.Text}");

        var rows = new List<SyntheticBenchmarkRow>(3);
        var recommendations = new[]
        {
            (Strategy: StrategyType.Fastest, Decision: decisionSet.Fastest),
            (Strategy: StrategyType.Cheapest, Decision: decisionSet.Cheapest),
            (Strategy: StrategyType.Balanced, Decision: decisionSet.Balanced)
        };
        foreach (var (strategy, recommendation) in recommendations)
        {
            if (!Guid.TryParseExact(recommendation.SupplierId, "D", out var supplierId))
                throw new InvalidOperationException(
                    $"Gemini returned an invalid supplier ID for {strategy} in scenario {scenario.Number:D2}.");
            if (string.IsNullOrWhiteSpace(recommendation.Reasoning) || recommendation.Reasoning.Length > 2_000)
                throw new InvalidOperationException(
                    $"Gemini returned invalid reasoning for {strategy} in scenario {scenario.Number:D2}.");
            if (recommendation.RiskNotes is null || recommendation.RiskNotes.Length > 2_000)
                throw new InvalidOperationException(
                    $"Gemini returned invalid risk notes for {strategy} in scenario {scenario.Number:D2}.");
            if (recommendation.EvidenceClauseIds is null)
                throw new InvalidOperationException(
                    $"Gemini returned no evidence clause IDs for {strategy} in scenario {scenario.Number:D2}.");

            var offer = scenario.Offers.SingleOrDefault(candidate => candidate.SupplierId == supplierId)
                ?? throw new InvalidOperationException(
                    $"Gemini selected an unknown supplier for {strategy} in scenario {scenario.Number:D2}.");
            var baseline = scenario.BaselineSelections.Single(selection => selection.Strategy == strategy);
            var evidenceClauseIds = recommendation.EvidenceClauseIds
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var evidenceIdsValid = evidenceClauseIds.Length > 0 &&
                evidenceClauseIds.All(clauseId =>
                    scenario.Clauses.Any(clause =>
                        clause.SupplierId == supplierId &&
                        string.Equals(clause.ClauseId, clauseId, StringComparison.Ordinal)));
            var expectedMaterialRiskClauseIds = scenario.Clauses
                .Where(clause => clause.SupplierId == supplierId && clause.IsMaterialRisk)
                .Select(clause => clause.ClauseId)
                .ToArray();
            var citedMaterialRiskClauses = expectedMaterialRiskClauseIds.Count(clauseId =>
                evidenceClauseIds.Contains(clauseId, StringComparer.Ordinal));
            var toolCalls = tools.OfferLookups + tools.ClauseSearches + tools.DistanceLookups;
            rows.Add(new SyntheticBenchmarkRow(
                scenario.Number,
                strategy.ToString(),
                baseline.Offer.Name,
                offer.Name,
                string.Equals(baseline.Offer.SupplierId, supplierId),
                offer.AvailableQuantity >= scenario.RequiredQuantity,
                scenario.DeliveryDeadlineDays is null
                    ? null
                    : offer.LeadTimeDays <= scenario.DeliveryDeadlineDays.Value,
                evidenceIdsValid,
                expectedMaterialRiskClauseIds.Length,
                citedMaterialRiskClauses,
                baseline.EstimatedLandedCost,
                ProposalStrategySelector.EstimateLandedCost(offer.ToSelectorOffer(), scenario.RequiredQuantity),
                baseline.EstimatedHours,
                offer.LeadTimeDays * 24m,
                recommendation.Reasoning,
                recommendation.RiskNotes,
                recommendation.EvidenceClauseIds,
                toolCalls,
                trackingClient.ProviderRequests,
                trackingClient.InputTokens,
                trackingClient.OutputTokens,
                stopwatch.ElapsedMilliseconds));
        }
        await Task.Delay(TimeSpan.FromSeconds(17), cancellationToken);
        return new SyntheticAgentScenarioResult(rows, tools.ToolTrace, response.Text);
    }
}

internal sealed class BenchmarkChatClient(IChatClient innerClient) : IChatClient
{
    private int _providerRequests;
    private int _responsesWithUsage;
    private long _inputTokens;
    private long _outputTokens;

    public int ProviderRequests => Volatile.Read(ref _providerRequests);
    public long? InputTokens => Volatile.Read(ref _responsesWithUsage) == ProviderRequests
        ? Interlocked.Read(ref _inputTokens)
        : null;
    public long? OutputTokens => Volatile.Read(ref _responsesWithUsage) == ProviderRequests
        ? Interlocked.Read(ref _outputTokens)
        : null;

    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var response = await innerClient.GetResponseAsync(messages, options, cancellationToken);
        Interlocked.Increment(ref _providerRequests);
        if (response.Usage is { } usage &&
            usage.InputTokenCount is { } inputTokens &&
            usage.OutputTokenCount is { } outputTokens)
        {
            Interlocked.Add(ref _inputTokens, inputTokens);
            Interlocked.Add(ref _outputTokens, outputTokens);
            Interlocked.Increment(ref _responsesWithUsage);
        }

        return response;
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        innerClient.GetStreamingResponseAsync(messages, options, cancellationToken);

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        innerClient.GetService(serviceType, serviceKey);

    public void Dispose()
    {
    }
}
