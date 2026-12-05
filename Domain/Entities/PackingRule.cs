using RoamLedger.Domain.Enums;

namespace RoamLedger.Domain.Entities;

public class PackingRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public ActivityTag Tag { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public PackingCategory Category { get; set; } = PackingCategory.ActivitySpecific;
    public int BaseQuantity { get; set; } = 1;
    public bool PerDay { get; set; }
    public bool IsEssential { get; set; }
}
