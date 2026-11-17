using NetTopologySuite.Geometries;

namespace AegisSupply.Domain.Entities;

public sealed class Warehouse
{
    private Warehouse()
    {
    }

    public Warehouse(Guid id, string name, Point location, int capacity)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Warehouse name is required.", nameof(name));
        if (capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity));

        Id = id;
        Name = name;
        Location = location ?? throw new ArgumentNullException(nameof(location));
        Capacity = capacity;
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public Point Location { get; private set; } = null!;
    public int Capacity { get; private set; }
}
