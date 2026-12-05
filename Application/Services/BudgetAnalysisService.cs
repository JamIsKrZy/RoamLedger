using RoamLedger.Application.Models;
using RoamLedger.Domain.Entities;
using RoamLedger.Domain.Enums;

namespace RoamLedger.Application.Services;

public class BudgetAnalysisService
{
    public TripBudgetSummary Analyze(Trip trip)
    {
        var summaries = new List<CategoryBudgetSummary>();

        foreach (var category in Enum.GetValues<BudgetCategory>())
        {
            var plan = trip.BudgetCategoryPlans.FirstOrDefault(p => p.Category == category);
            var catExpenses = trip.Expenses.Where(e => e.Category == category).ToList();

            decimal plannedCap = plan?.PlannedAmount ?? catExpenses.Sum(e => e.PlannedAmount);
            decimal actualSpent = catExpenses.Sum(e => e.ActualAmount);
            decimal remaining = plannedCap - actualSpent;
            double utilization = plannedCap > 0
                ? Math.Round((double)(actualSpent / plannedCap) * 100, 1)
                : (actualSpent > 0 ? 100 : 0);

            summaries.Add(new CategoryBudgetSummary(
                category,
                FormatCategoryName(category),
                plannedCap,
                actualSpent,
                remaining,
                utilization,
                plannedCap > 0 ? actualSpent > plannedCap : actualSpent > 0,
                catExpenses.Count));
        }

        decimal totalPlanned = summaries.Sum(s => s.PlannedCap);
        decimal totalActual = summaries.Sum(s => s.ActualSpent);
        decimal effectiveCap = trip.TotalBudgetCap > 0 ? trip.TotalBudgetCap : totalPlanned;
        decimal totalRemaining = effectiveCap - totalActual;
        double overallPercent = effectiveCap > 0
            ? Math.Round((double)(totalActual / effectiveCap) * 100, 1)
            : 0;

        return new TripBudgetSummary(
            effectiveCap,
            totalPlanned,
            totalActual,
            totalRemaining,
            overallPercent,
            effectiveCap > 0 && totalActual > effectiveCap,
            summaries);
    }

    public static string FormatCategoryName(BudgetCategory category) => category switch
    {
        BudgetCategory.Flights => "Flights & Airfare",
        BudgetCategory.Lodging => "Lodging & Stays",
        BudgetCategory.Transit => "Ground Transit",
        BudgetCategory.Activities => "Activities & Tours",
        BudgetCategory.Dining => "Food & Dining",
        BudgetCategory.ShoppingGear => "Gear & Shopping",
        BudgetCategory.EmergencyMisc => "Emergency & Misc",
        _ => category.ToString()
    };
}
