using AegisSupply.Domain.Events;

namespace AegisSupply.Application.Disruptions;

public interface IResolutionProposalService
{
    Task<int> GenerateAndSaveAsync(
        SupplyDisruptionDetectedEvent disruption,
        IReadOnlyList<SpatialCandidate> candidates,
        CancellationToken cancellationToken);
}
