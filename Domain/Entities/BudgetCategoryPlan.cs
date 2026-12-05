using RoamLedger.Domain.Enums;

namespace RoamLedger.Domain.Entities;

public class BudgetCategoryPlan
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TripId { get; set; }
    public Trip? Trip { get; set; }

    public BudgetCategory Category { get; set; }
    public decimal PlannedAmount { get; set; }
}
