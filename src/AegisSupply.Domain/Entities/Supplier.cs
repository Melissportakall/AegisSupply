using NetTopologySuite.Geometries;

namespace AegisSupply.Domain.Entities;

public sealed class Supplier
{
    private Supplier()
    {
    }

    public Supplier(Guid id, string name, Point location, decimal reliabilityScore, int leadTimeDays)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Supplier name is required.", nameof(name));
        if (reliabilityScore is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(reliabilityScore));
        if (leadTimeDays < 0)
            throw new ArgumentOutOfRangeException(nameof(leadTimeDays));

        Id = id;
        Name = name;
        Location = location ?? throw new ArgumentNullException(nameof(location));
        ReliabilityScore = reliabilityScore;
        LeadTimeDays = leadTimeDays;
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public Point Location { get; private set; } = null!;
    public decimal ReliabilityScore { get; private set; }
    public int LeadTimeDays { get; private set; }
}
