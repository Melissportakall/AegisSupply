using AegisSupply.Application.Disruptions;
using AegisSupply.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AegisSupply.Infrastructure.Services;

public sealed class SpatialAnalysisService(AegisSupplyDbContext dbContext) : ISpatialAnalysisService
{
    public async Task<IReadOnlyList<SpatialCandidate>> FindNearestCandidatesAsync(
        Guid warehouseId,
        Guid productId,
        int limit,
        CancellationToken cancellationToken)
    {
        if (limit is < 1 or > 50)
            throw new ArgumentOutOfRangeException(nameof(limit), "Candidate limit must be between 1 and 50.");

        var origin = await dbContext.Warehouses
            .AsNoTracking()
            .Where(warehouse => warehouse.Id == warehouseId)
            .Select(warehouse => new { warehouse.Id, warehouse.Location })
            .SingleOrDefaultAsync(cancellationToken);
        if (origin is null)
            throw new KeyNotFoundException("Disruption warehouse was not found.");

        var warehouseCandidates = await (
                from stock in dbContext.WarehouseStocks.AsNoTracking()
                join warehouse in dbContext.Warehouses.AsNoTracking()
                    on stock.WarehouseId equals warehouse.Id
                where stock.ProductId == productId &&
                      stock.Quantity > 0 &&
                      warehouse.Id != warehouseId
                orderby warehouse.Location.Distance(origin.Location)
                select new SpatialCandidate(
                    warehouse.Id,
                    warehouse.Name,
                    CandidateType.Warehouse,
                    warehouse.Location.Distance(origin.Location),
                    stock.Quantity,
                    null,
                    null))
            .Take(limit)
            .ToListAsync(cancellationToken);

        var supplierCandidates = await dbContext.Suppliers
            .AsNoTracking()
            .OrderBy(supplier => supplier.Location.Distance(origin.Location))
            .Take(limit)
            .Select(supplier => new SpatialCandidate(
                supplier.Id,
                supplier.Name,
                CandidateType.Supplier,
                supplier.Location.Distance(origin.Location),
                null,
                supplier.ReliabilityScore,
                supplier.LeadTimeDays))
            .ToListAsync(cancellationToken);

        return warehouseCandidates
            .Concat(supplierCandidates)
            .OrderBy(candidate => candidate.DistanceMeters)
            .Take(limit)
            .ToArray();
    }
}
