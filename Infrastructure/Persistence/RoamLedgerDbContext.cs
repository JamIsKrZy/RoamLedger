using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using RoamLedger.Domain.Entities;
using RoamLedger.Domain.Enums;

namespace RoamLedger.Infrastructure.Persistence;

public class RoamLedgerDbContext(DbContextOptions<RoamLedgerDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Trip> Trips => Set<Trip>();
    public DbSet<TripDay> TripDays => Set<TripDay>();
    public DbSet<ItineraryItem> ItineraryItems => Set<ItineraryItem>();
    public DbSet<BudgetCategoryPlan> BudgetCategoryPlans => Set<BudgetCategoryPlan>();
    public DbSet<ExpenseItem> ExpenseItems => Set<ExpenseItem>();
    public DbSet<PackingRule> PackingRules => Set<PackingRule>();
    public DbSet<PackingItem> PackingItems => Set<PackingItem>();
    public DbSet<BookingReference> BookingReferences => Set<BookingReference>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var tagListConverter = new ValueConverter<List<ActivityTag>, string>(
            v => SerializeTags(v),
            v => DeserializeTags(v));

        var tagListComparer = new ValueComparer<List<ActivityTag>>(
            (c1, c2) => c1 != null && c2 != null && c1.SequenceEqual(c2),
            c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
            c => c.ToList());

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Email).HasMaxLength(200).IsRequired();
            entity.Property(e => e.DisplayName).HasMaxLength(120).IsRequired();
            entity.Property(e => e.PasswordHash).HasMaxLength(500).IsRequired();
            entity.Property(e => e.Role).HasConversion<string>().HasMaxLength(24);
            entity.HasIndex(e => e.Email).IsUnique();
            entity.HasMany(e => e.Trips).WithOne(t => t.OwnerUser).HasForeignKey(t => t.OwnerUserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Trip>(entity =>
        {
            entity.ToTable("trips");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.OwnerUserId);
            entity.Property(e => e.Title).HasMaxLength(160).IsRequired();
            entity.Property(e => e.Destination).HasMaxLength(160).IsRequired();
            entity.Property(e => e.Currency).HasMaxLength(10).IsRequired();
            entity.Property(e => e.TotalBudgetCap).HasPrecision(14, 2);

            entity.HasMany(e => e.Days).WithOne(d => d.Trip).HasForeignKey(d => d.TripId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.BudgetCategoryPlans).WithOne(b => b.Trip).HasForeignKey(b => b.TripId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.Expenses).WithOne(x => x.Trip).HasForeignKey(x => x.TripId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.PackingItems).WithOne(p => p.Trip).HasForeignKey(p => p.TripId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.Bookings).WithOne(b => b.Trip).HasForeignKey(b => b.TripId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TripDay>(entity =>
        {
            entity.ToTable("trip_days");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.LocationCity).HasMaxLength(120);
            entity.Property(e => e.Summary).HasMaxLength(400);
            entity.HasIndex(e => new { e.TripId, e.DayNumber });
            entity.HasMany(e => e.Items).WithOne(i => i.TripDay).HasForeignKey(i => i.TripDayId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ItineraryItem>(entity =>
        {
            entity.ToTable("itinerary_items");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).HasMaxLength(180).IsRequired();
            entity.Property(e => e.ItemType).HasConversion<string>().HasMaxLength(32);
            entity.Property(e => e.Location).HasMaxLength(200);
            entity.Property(e => e.EstimatedCost).HasPrecision(14, 2);
            entity.Property(e => e.ActivityTags)
                .HasConversion(tagListConverter)
                .Metadata.SetValueComparer(tagListComparer);

            entity.HasOne(e => e.BookingReference)
                .WithMany()
                .HasForeignKey(e => e.BookingReferenceId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<BudgetCategoryPlan>(entity =>
        {
            entity.ToTable("budget_category_plans");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Category).HasConversion<string>().HasMaxLength(32);
            entity.Property(e => e.PlannedAmount).HasPrecision(14, 2);
            entity.HasIndex(e => new { e.TripId, e.Category }).IsUnique();
        });

        modelBuilder.Entity<ExpenseItem>(entity =>
        {
            entity.ToTable("expense_items");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).HasMaxLength(180).IsRequired();
            entity.Property(e => e.Category).HasConversion<string>().HasMaxLength(32);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(24);
            entity.Property(e => e.PlannedAmount).HasPrecision(14, 2);
            entity.Property(e => e.ActualAmount).HasPrecision(14, 2);
        });

        modelBuilder.Entity<PackingRule>(entity =>
        {
            entity.ToTable("packing_rules");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Tag).HasConversion<string>().HasMaxLength(32);
            entity.Property(e => e.Category).HasConversion<string>().HasMaxLength(32);
            entity.Property(e => e.ItemName).HasMaxLength(160).IsRequired();
            entity.HasIndex(e => new { e.Tag, e.ItemName }).IsUnique();
        });

        modelBuilder.Entity<PackingItem>(entity =>
        {
            entity.ToTable("packing_items");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ItemName).HasMaxLength(160).IsRequired();
            entity.Property(e => e.Category).HasConversion<string>().HasMaxLength(32);
            entity.Property(e => e.TriggeredBySummary).HasMaxLength(500);
            entity.Property(e => e.SourceTags)
                .HasConversion(tagListConverter)
                .Metadata.SetValueComparer(tagListComparer);
        });

        modelBuilder.Entity<BookingReference>(entity =>
        {
            entity.ToTable("booking_references");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).HasMaxLength(180).IsRequired();
            entity.Property(e => e.BookingType).HasConversion<string>().HasMaxLength(32);
            entity.Property(e => e.Provider).HasMaxLength(120);
            entity.Property(e => e.ConfirmationCode).HasMaxLength(120);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(24);
            entity.Property(e => e.TerminalGateOrSeat).HasMaxLength(120);
            entity.Property(e => e.ContactInfo).HasMaxLength(200);
            entity.Property(e => e.BookingUrl).HasMaxLength(400);
        });
    }

    private static string SerializeTags(List<ActivityTag> tags) =>
        JsonSerializer.Serialize(tags.Select(t => t.ToString()));

    private static List<ActivityTag> DeserializeTags(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        var raw = JsonSerializer.Deserialize<List<string>>(json) ?? [];
        var list = new List<ActivityTag>();
        foreach (var s in raw)
        {
            if (Enum.TryParse<ActivityTag>(s, out var parsed))
            {
                list.Add(parsed);
            }
        }
        return list;
    }
}
