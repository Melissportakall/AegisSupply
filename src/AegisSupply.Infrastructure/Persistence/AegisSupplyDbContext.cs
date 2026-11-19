using AegisSupply.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AegisSupply.Infrastructure.Persistence;

public sealed class AegisSupplyDbContext(DbContextOptions<AegisSupplyDbContext> options)
    : DbContext(options)
{
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<WarehouseStock> WarehouseStocks => Set<WarehouseStock>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<SupplierContractChunk> SupplierContractChunks => Set<SupplierContractChunk>();
    public DbSet<DisruptionEvent> DisruptionEvents => Set<DisruptionEvent>();
    public DbSet<ResolutionProposal> ResolutionProposals => Set<ResolutionProposal>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("postgis");
        modelBuilder.HasPostgresExtension("vector");

        modelBuilder.Entity<Warehouse>(entity =>
        {
            entity.ToTable("Warehouses");
            entity.HasKey(warehouse => warehouse.Id);
            entity.Property(warehouse => warehouse.Name).HasMaxLength(200).IsRequired();
            entity.Property(warehouse => warehouse.Location).HasColumnType("geography (point, 4326)");
            entity.HasIndex(warehouse => warehouse.Location).HasMethod("gist");
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products");
            entity.HasKey(product => product.Id);
            entity.Property(product => product.SKU).HasMaxLength(64).IsRequired();
            entity.HasIndex(product => product.SKU).IsUnique();
            entity.Property(product => product.Name).HasMaxLength(200).IsRequired();
            entity.Property(product => product.UnitPrice).HasPrecision(18, 2);
        });

        modelBuilder.Entity<WarehouseStock>(entity =>
        {
            entity.ToTable("WarehouseStocks");
            entity.HasKey(stock => stock.Id);
            entity.HasIndex(stock => new { stock.WarehouseId, stock.ProductId }).IsUnique();
            entity.Property(stock => stock.RowVersion).IsConcurrencyToken();
            entity.HasOne(stock => stock.Product)
                .WithMany()
                .HasForeignKey(stock => stock.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>()
                .WithMany()
                .HasForeignKey(stock => stock.WarehouseId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Supplier>(entity =>
        {
            entity.ToTable("Suppliers");
            entity.HasKey(supplier => supplier.Id);
            entity.Property(supplier => supplier.Name).HasMaxLength(200).IsRequired();
            entity.Property(supplier => supplier.Location).HasColumnType("geography (point, 4326)");
            entity.HasIndex(supplier => supplier.Location).HasMethod("gist");
            entity.Property(supplier => supplier.ReliabilityScore).HasPrecision(4, 3);
        });

        modelBuilder.Entity<SupplierContractChunk>(entity =>
        {
            entity.ToTable("SupplierContractChunks");
            entity.HasKey(chunk => chunk.Id);
            entity.Property(chunk => chunk.ClauseText).HasMaxLength(8000).IsRequired();
            entity.Property(chunk => chunk.Embedding).HasColumnType("vector(768)");
            entity.HasOne<Supplier>()
                .WithMany()
                .HasForeignKey(chunk => chunk.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DisruptionEvent>(entity =>
        {
            entity.ToTable("DisruptionEvents");
            entity.HasKey(disruption => disruption.Id);
            entity.Property(disruption => disruption.DisruptionType).HasMaxLength(100).IsRequired();
            entity.Property(disruption => disruption.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(disruption => disruption.CreatedAt).HasColumnType("timestamp with time zone");
        });

        modelBuilder.Entity<ResolutionProposal>(entity =>
        {
            entity.ToTable("ResolutionProposals");
            entity.HasKey(proposal => proposal.Id);
            entity.Property(proposal => proposal.StrategyType).HasConversion<string>().HasMaxLength(32);
            entity.Property(proposal => proposal.EstimatedCost).HasPrecision(18, 2);
            entity.Property(proposal => proposal.EstimatedHours).HasPrecision(10, 2);
            entity.Property(proposal => proposal.Reasoning).HasMaxLength(8000).IsRequired();
            entity.HasOne<DisruptionEvent>()
                .WithMany()
                .HasForeignKey(proposal => proposal.DisruptionEventId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("Orders");
            entity.HasKey(order => order.Id);
            entity.Property(order => order.CreatedAt).HasColumnType("timestamp with time zone");
            entity.HasIndex(order => order.WarehouseId);
            entity.HasOne<Warehouse>()
                .WithMany()
                .HasForeignKey(order => order.WarehouseId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(order => order.Lines)
                .WithOne()
                .HasForeignKey(line => line.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OrderLine>(entity =>
        {
            entity.ToTable("OrderLines");
            entity.HasKey(line => line.Id);
            entity.Property(line => line.UnitPrice).HasPrecision(18, 2);
            entity.HasOne<Product>()
                .WithMany()
                .HasForeignKey(line => line.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable("OutboxMessages");
            entity.HasKey(message => message.Id);
            entity.Property(message => message.Type).HasMaxLength(512).IsRequired();
            entity.Property(message => message.Payload).HasColumnType("jsonb").IsRequired();
            entity.Property(message => message.OccurredAt).HasColumnType("timestamp with time zone");
            entity.Property(message => message.ProcessedAt).HasColumnType("timestamp with time zone");
            entity.Property(message => message.LockedUntil).HasColumnType("timestamp with time zone");
            entity.Property(message => message.LastError).HasMaxLength(4000);
            entity.HasIndex(message => new { message.ProcessedAt, message.LockedUntil, message.OccurredAt })
                .HasFilter("\"ProcessedAt\" IS NULL");
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs");
            entity.HasKey(log => log.Id);
            entity.Property(log => log.EntityName).HasMaxLength(256).IsRequired();
            entity.Property(log => log.EntityId).HasMaxLength(256).IsRequired();
            entity.Property(log => log.Action).HasMaxLength(16).IsRequired();
            entity.Property(log => log.Changes).HasColumnType("jsonb").IsRequired();
            entity.Property(log => log.OccurredAt).HasColumnType("timestamp with time zone");
            entity.HasIndex(log => new { log.EntityName, log.EntityId, log.OccurredAt });
        });
    }
}
