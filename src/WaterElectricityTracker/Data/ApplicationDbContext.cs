using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Data;

public class ApplicationDbContext : IdentityDbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options) { }

    public DbSet<Property> Properties => Set<Property>();
    public DbSet<MeterReading> MeterReadings => Set<MeterReading>();
    public DbSet<Tariff> Tariffs => Set<Tariff>();
    public DbSet<TariffSlab> TariffSlabs => Set<TariffSlab>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<UsageAlert> UsageAlerts => Set<UsageAlert>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);   // required for Identity tables

        builder.Entity<Property>(e =>
        {
            e.Property(p => p.Name).IsRequired().HasMaxLength(100);
            e.Property(p => p.Type).IsRequired().HasMaxLength(20);
            e.Property(p => p.OwnerId).IsRequired();
            e.HasIndex(p => p.OwnerId);

            e.HasOne<IdentityUser>()
             .WithMany()
             .HasForeignKey(p => p.OwnerId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<MeterReading>(e =>
        {
            e.Property(r => r.Consumption).HasPrecision(18, 4);
            e.Property(r => r.Resource).HasConversion<string>().HasMaxLength(20);
            e.Property(r => r.Notes).HasMaxLength(500);

            // Dashboard, anomaly detection and peak-hour queries all filter like this
            e.HasIndex(r => new { r.PropertyId, r.Resource, r.RecordedAt });

            e.HasOne(r => r.Property)
             .WithMany(p => p.Readings)
             .HasForeignKey(r => r.PropertyId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Tariff>(e =>
        {
            e.Property(t => t.OwnerId).IsRequired();
            e.Property(t => t.Resource).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(t => new { t.OwnerId, t.Resource, t.EffectiveFrom });

            e.HasOne<IdentityUser>()
             .WithMany()
             .HasForeignKey(t => t.OwnerId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TariffSlab>(e =>
        {
            e.Property(s => s.FromUnit).HasPrecision(18, 4);
            e.Property(s => s.ToUnit).HasPrecision(18, 4);
            e.Property(s => s.PricePerUnit).HasPrecision(18, 4);

            e.HasOne<Tariff>()
             .WithMany(t => t.Slabs)
             .HasForeignKey(s => s.TariffId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Budget>(e =>
        {
            e.Property(b => b.Resource).HasConversion<string>().HasMaxLength(20);
            e.Property(b => b.MonthlyLimitUnits).HasPrecision(18, 4);
            e.Property(b => b.MonthlyLimitCost).HasPrecision(18, 2);

            // One budget per property per resource
            e.HasIndex(b => new { b.PropertyId, b.Resource }).IsUnique();

            e.HasOne<Property>()
             .WithMany(p => p.Budgets)
             .HasForeignKey(b => b.PropertyId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<UsageAlert>(e =>
        {
            e.Property(a => a.Type).IsRequired().HasMaxLength(30);
            e.Property(a => a.Message).IsRequired().HasMaxLength(300);
            e.Property(a => a.Resource).HasConversion<string>().HasMaxLength(20);
            e.Property(a => a.PeriodKey).HasMaxLength(7);

            e.HasIndex(a => new { a.PropertyId, a.IsRead, a.CreatedAt });

            // Budget alerts fire at most once per property, resource, type and month
            e.HasIndex(a => new { a.PropertyId, a.Resource, a.Type, a.PeriodKey })
             .IsUnique()
             .HasFilter("[PeriodKey] IS NOT NULL");

            e.HasOne(a => a.Property)
             .WithMany(p => p.Alerts)
             .HasForeignKey(a => a.PropertyId)
             .OnDelete(DeleteBehavior.Cascade);
        });
    }
}