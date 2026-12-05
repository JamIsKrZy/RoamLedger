namespace RoamLedger.Domain.Entities;

public class Trip
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerUserId { get; set; }
    public AppUser? OwnerUser { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Destination { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Currency { get; set; } = "USD";
    public int DefaultTightGapMinutes { get; set; } = 30;
    public int PostFlightBufferMinutes { get; set; } = 75;
    public decimal TotalBudgetCap { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<TripDay> Days { get; set; } = [];
    public List<BudgetCategoryPlan> BudgetCategoryPlans { get; set; } = [];
    public List<ExpenseItem> Expenses { get; set; } = [];
    public List<PackingItem> PackingItems { get; set; } = [];
    public List<BookingReference> Bookings { get; set; } = [];
}
