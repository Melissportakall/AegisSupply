namespace AegisSupply.Application.Disruptions;

public enum CandidateType
{
    Warehouse,
    Supplier
}

public sealed record SpatialCandidate(
    Guid Id,
    string Name,
    CandidateType Type,
    double DistanceMeters,
    int? AvailableQuantity,
    decimal? ReliabilityScore,
    int? LeadTimeDays);
