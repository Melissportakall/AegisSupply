namespace AegisSupply.Application.Disruptions;

public interface ISpatialAnalysisService
{
    Task<IReadOnlyList<SpatialCandidate>> FindNearestCandidatesAsync(
        Guid warehouseId,
        Guid productId,
        int limit,
        CancellationToken cancellationToken);
}
