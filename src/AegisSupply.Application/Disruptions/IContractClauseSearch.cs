namespace AegisSupply.Application.Disruptions;

public sealed record RelevantContractClause(Guid SupplierId, string ClauseText, double CosineDistance);

public interface IContractClauseSearch
{
    Task<IReadOnlyList<RelevantContractClause>> SearchRelevantChunksAsync(
        string query,
        IReadOnlyCollection<Guid> supplierIds,
        int limit,
        CancellationToken cancellationToken);
}
