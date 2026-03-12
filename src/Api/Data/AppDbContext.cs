using Api.Domain.Entities;
using Api.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderLineItem> OrderLineItems => Set<OrderLineItem>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ── Customer ──────────────────────────────────────────────────────────
        modelBuilder.Entity<Customer>(e =>
        {
            e.HasKey(c => c.Id);
            e.Property(c => c.Name).HasMaxLength(200).IsRequired();
            e.Property(c => c.Email).HasMaxLength(320).IsRequired();
            e.Property(c => c.CountryCode).HasMaxLength(2).IsRequired();
            e.HasIndex(c => c.Email).IsUnique();
            e.HasIndex(c => c.CountryCode);
        });

        // ── Order ─────────────────────────────────────────────────────────────
        modelBuilder.Entity<Order>(e =>
        {
            e.HasKey(o => o.Id);
            e.Property(o => o.CurrencyCode).HasMaxLength(3).IsRequired();
            e.Property(o => o.TotalAmount).HasColumnType("decimal(18,2)");
            e.Property(o => o.Status)
             .HasConversion<string>()
             .HasMaxLength(20);

            // Optimistic concurrency via SQL Server rowversion
            e.Property(o => o.RowVersion)
             .IsRowVersion()
             .IsConcurrencyToken();

            // Composite index per spec + covering index for list queries
            e.HasIndex(o => new { o.CustomerId, o.Status, o.CreatedAt })
             .HasDatabaseName("IX_Orders_CustomerId_Status_CreatedAt");

            // Covering index for currency-based FX reporting
            e.HasIndex(o => new { o.CurrencyCode, o.Status })
             .HasDatabaseName("IX_Orders_CurrencyCode_Status");

            e.HasOne(o => o.Customer)
             .WithMany(c => c.Orders)
             .HasForeignKey(o => o.CustomerId)
             .OnDelete(DeleteBehavior.Restrict); // audit-friendly; no cascade

            e.HasMany(o => o.LineItems)
             .WithOne(li => li.Order)
             .HasForeignKey(li => li.OrderId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ── OrderLineItem ─────────────────────────────────────────────────────
        modelBuilder.Entity<OrderLineItem>(e =>
        {
            e.HasKey(li => li.Id);
            e.Property(li => li.ProductSku).HasMaxLength(100).IsRequired();
            e.Property(li => li.UnitPrice).HasColumnType("decimal(18,2)");
            e.HasIndex(li => li.OrderId)
             .HasDatabaseName("IX_OrderLineItems_OrderId");
        });

        // ── OutboxMessage ─────────────────────────────────────────────────────
        modelBuilder.Entity<OutboxMessage>(e =>
        {
            e.HasKey(o => o.Id);
            e.Property(o => o.AggregateType).HasMaxLength(100).IsRequired();
            e.Property(o => o.Type).HasMaxLength(100).IsRequired();
            e.Property(o => o.Payload).HasColumnType("nvarchar(max)").IsRequired();

            // Partial index for unpublished messages (SQL Server filtered index)
            e.HasIndex(o => o.OccurredAtUtc)
             .HasFilter("[ProcessedAtUtc] IS NULL AND [IsDead] = 0")
             .HasDatabaseName("IX_OutboxMessages_Unprocessed");
            // Index to speed up publisher batch scans
            e.HasIndex(o => new { o.ProcessedAtUtc, o.IsDead, o.OccurredAtUtc })
             .HasDatabaseName("IX_OutboxMessages_PublishBatch");
        });

        // ── IdempotencyRecord ─────────────────────────────────────────────────
        modelBuilder.Entity<IdempotencyRecord>(e =>
        {
            e.HasKey(ir => ir.Id);
            e.Property(ir => ir.IdempotencyKey).HasMaxLength(128).IsRequired();
            e.Property(ir => ir.OperationType).HasMaxLength(100).IsRequired();
            e.HasIndex(ir => new { ir.IdempotencyKey, ir.OperationType })
             .IsUnique()
             .HasDatabaseName("IX_IdempotencyRecords_Key_Operation");
        });
    }
}
