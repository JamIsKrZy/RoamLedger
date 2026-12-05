using RoamLedger.Domain.Enums;

namespace RoamLedger.Domain.Entities;

public class ExpenseItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TripId { get; set; }
    public Trip? Trip { get; set; }

    public Guid? ItineraryItemId { get; set; }
    public string Title { get; set; } = string.Empty;
    public BudgetCategory Category { get; set; } = BudgetCategory.Activities;
    public decimal PlannedAmount { get; set; }
    public decimal ActualAmount { get; set; }
    public ExpenseStatus Status { get; set; } = ExpenseStatus.Planned;
    public DateOnly? SpentDate { get; set; }
    public string? Notes { get; set; }
}
