using AegisSupply.Application.Disruptions;
using AegisSupply.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace AegisSupply.Infrastructure.Services;

public sealed class ContractClauseSearchService(
    AegisSupplyDbContext dbContext,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator) : IContractClauseSearch
{
    private const int VectorDimensions = 768;

    public async Task<IReadOnlyList<RelevantContractClause>> SearchRelevantChunksAsync(
        string query,
        IReadOnlyCollection<Guid> supplierIds,
        int limit,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        ArgumentNullException.ThrowIfNull(supplierIds);
        if (limit is < 1 or > 50)
            throw new ArgumentOutOfRangeException(nameof(limit), "Clause limit must be between 1 and 50.");
        if (supplierIds.Count == 0)
            return [];

        var generated = await embeddingGenerator.GenerateAsync(
            [query],
            new EmbeddingGenerationOptions
            {
                Dimensions = VectorDimensions,
                AdditionalProperties = new AdditionalPropertiesDictionary
                {
                    ["TaskType"] = "RETRIEVAL_QUERY"
                }
            },
            cancellationToken);
        if (generated.Count != 1 || generated[0].Dimensions != VectorDimensions)
            throw new InvalidOperationException("Gemini did not return a valid query embedding.");

        var queryVector = new Vector(generated[0].Vector.ToArray());
        return await dbContext.SupplierContractChunks
            .AsNoTracking()
            .Where(chunk => supplierIds.Contains(chunk.SupplierId) && chunk.Embedding != null)
            .OrderBy(chunk => chunk.Embedding!.CosineDistance(queryVector))
            .Take(limit)
            .Select(chunk => new RelevantContractClause(
                chunk.SupplierId,
                chunk.ClauseText,
                chunk.Embedding!.CosineDistance(queryVector)))
            .ToListAsync(cancellationToken);
    }
}
