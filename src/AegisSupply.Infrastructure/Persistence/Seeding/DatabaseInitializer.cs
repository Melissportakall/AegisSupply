using AegisSupply.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;

namespace AegisSupply.Infrastructure.Persistence.Seeding;

public sealed class DatabaseInitializer(
    AegisSupplyDbContext dbContext,
    ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await dbContext.Database.EnsureCreatedAsync(cancellationToken);

        if (await dbContext.Warehouses.AnyAsync(cancellationToken))
        {
            logger.LogInformation("Database already contains seed data; skipping initialization.");
            return;
        }

        var warehouses = CreateWarehouses();
        var products = CreateProducts();
        var suppliers = CreateSuppliers();

        dbContext.Warehouses.AddRange(warehouses);
        dbContext.Products.AddRange(products);
        dbContext.Suppliers.AddRange(suppliers);
        var stocks = warehouses.SelectMany((warehouse, warehouseIndex) =>
            products.Select((product, productIndex) => new WarehouseStock(
                SeedId(10_000 + warehouseIndex * products.Count + productIndex + 1),
                warehouse.Id,
                product.Id,
                100,
                product)));
        dbContext.WarehouseStocks.AddRange(stocks);

        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "Seeded {WarehouseCount} warehouses, {ProductCount} products, and {SupplierCount} suppliers.",
            warehouses.Count,
            products.Count,
            suppliers.Count);
    }

    private static List<Warehouse> CreateWarehouses()
    {
        string[] names =
        [
            "Istanbul Central",
            "Ankara Hub",
            "Izmir Port",
            "Bursa Distribution",
            "Antalya Logistics",
            "Adana Regional",
            "Trabzon Depot",
            "Gaziantep Hub"
        ];
        (double Longitude, double Latitude)[] locations =
        [
            (28.9784, 41.0082),
            (32.8597, 39.9334),
            (27.1428, 38.4237),
            (29.0609, 40.1885),
            (30.7133, 36.8969),
            (35.3213, 37.0000),
            (39.7168, 41.0027),
            (37.3833, 37.0662)
        ];

        return names.Select((name, index) =>
        {
            var (longitude, latitude) = locations[index];
            return new Warehouse(
                SeedId(index + 1),
                name,
                CreatePoint(longitude, latitude),
                10_000);
        }).ToList();
    }

    private static List<Product> CreateProducts() =>
        Enumerable.Range(1, 50)
            .Select(index => new Product(
                SeedId(1_000 + index),
                $"SKU-{index:D4}",
                $"Supply Product {index:D2}",
                5m + index * 1.25m,
                20))
            .ToList();

    private static List<Supplier> CreateSuppliers()
    {
        (string Name, double Longitude, double Latitude)[] suppliers =
        [
            ("Marmara Components", 29.0, 40.9),
            ("Anatolia Packaging", 32.8, 39.9),
            ("Aegean Industrial", 27.1, 38.4),
            ("Bursa Materials", 29.1, 40.2),
            ("Mediterranean Goods", 30.7, 36.9),
            ("Cukurova Supply", 35.3, 37.0),
            ("Black Sea Freight", 39.7, 41.0),
            ("Southeast Manufacturing", 37.4, 37.1),
            ("Thrace Wholesale", 26.6, 41.0),
            ("Central Anatolia Parts", 34.0, 38.7),
            ("Konya Logistics", 32.5, 37.9),
            ("Kayseri Industrial", 35.5, 38.7)
        ];

        return suppliers.Select((supplier, index) => new Supplier(
            SeedId(2_000 + index + 1),
            supplier.Name,
            CreatePoint(supplier.Longitude, supplier.Latitude),
            0.80m + (index % 5) * 0.04m,
            2 + index % 10)).ToList();
    }

    private static Point CreatePoint(double longitude, double latitude) =>
        new(longitude, latitude) { SRID = 4326 };

    private static Guid SeedId(int value) =>
        Guid.Parse($"00000000-0000-0000-0000-{value:D12}");
}
