using RoamLedger.Domain.Entities;
using RoamLedger.Domain.Enums;

namespace RoamLedger.Application.Models;

public record ScheduleGapCheck(
    Guid DayId,
    int DayNumber,
    Guid? PreviousItemId,
    string? PreviousTitle,
    Guid? NextItemId,
    string? NextTitle,
    int GapMinutes,
    int RecommendedMinGapMinutes,
    GapSeverity Severity,
    string Message,
    bool IsPostFlight
);

public record DayScheduleAnalysis(
    TripDay Day,
    IReadOnlyList<ItineraryItem> OrderedItems,
    IReadOnlyList<ScheduleGapCheck> Gaps,
    int OverlapCount,
    int TightGapCount,
    int InvalidCount
);

public record TimelineAuditResult(
    IReadOnlyList<DayScheduleAnalysis> Days,
    int TotalItems,
    int OverlapCount,
    int TightGapCount,
    int InvalidCount,
    int UnbookedRequiredCount
)
{
    public bool HasIssues => OverlapCount > 0 || TightGapCount > 0 || InvalidCount > 0;
}

public record CategoryBudgetSummary(
    BudgetCategory Category,
    string DisplayName,
    decimal PlannedCap,
    decimal ActualSpent,
    decimal Remaining,
    double UtilizationPercent,
    bool IsOverBudget,
    int ExpenseCount
);

public record TripBudgetSummary(
    decimal TripBudgetCap,
    decimal TotalPlannedByCategory,
    decimal TotalActualSpent,
    decimal TotalRemaining,
    double OverallUtilizationPercent,
    bool IsOverTotalCap,
    IReadOnlyList<CategoryBudgetSummary> Categories
);

public record ReadinessPillar(
    string Name,
    double Score,
    double MaxScore,
    string Summary
)
{
    public double Percentage => MaxScore > 0 ? Math.Round(Score / MaxScore * 100, 1) : 0;
}

public record ReadinessActionItem(
    string Title,
    string Description,
    string Severity, // "critical", "warning", "info"
    int PotentialPoints,
    string TargetTab // "timeline", "packing", "budget", "vault"
);

public record TripReadinessReport(
    int TotalScore,
    string ReadinessLabel,
    string BadgeTone,
    IReadOnlyList<ReadinessPillar> Pillars,
    IReadOnlyList<ReadinessActionItem> ActionItems
);
