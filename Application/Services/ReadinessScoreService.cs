using RoamLedger.Application.Models;
using RoamLedger.Domain.Entities;
using RoamLedger.Domain.Enums;

namespace RoamLedger.Application.Services;

public class ReadinessScoreService(
    TimelineValidationService timelineValidator,
    BudgetAnalysisService budgetAnalyzer)
{
    public TripReadinessReport Evaluate(Trip trip)
    {
        var audit = timelineValidator.AuditTrip(trip);
        var budget = budgetAnalyzer.Analyze(trip);
        var actions = new List<ReadinessActionItem>();

        // 1. Schedule Integrity (30 pts)
        double scheduleScore = 30;
        if (audit.TotalItems == 0)
        {
            scheduleScore = 0;
            actions.Add(new("Build your day-by-day itinerary", "Add flights, lodging, and activities to validate schedule gaps.", "warning", 30, "timeline"));
        }
        else
        {
            if (audit.OverlapCount > 0)
            {
                int penalty = Math.Min(20, audit.OverlapCount * 10);
                scheduleScore -= penalty;
                actions.Add(new($"Resolve {audit.OverlapCount} schedule overlap(s)", "Two or more itinerary items occur at the same time.", "critical", penalty, "timeline"));
            }
            if (audit.TightGapCount > 0)
            {
                int penalty = Math.Min(15, audit.TightGapCount * 5);
                scheduleScore -= penalty;
                actions.Add(new($"Review {audit.TightGapCount} tight gap warning(s)", "Short turnarounds (especially after flight landings) need extra buffer time.", "warning", penalty, "timeline"));
            }
            if (audit.InvalidCount > 0)
            {
                scheduleScore -= Math.Min(10, audit.InvalidCount * 5);
                actions.Add(new($"Fix {audit.InvalidCount} invalid time range(s)", "End time must be after start time.", "critical", 5, "timeline"));
            }

            int emptyDays = trip.Days.Count(d => d.Items.Count == 0);
            if (emptyDays > 0)
            {
                int penalty = Math.Min(6, emptyDays * 2);
                scheduleScore -= penalty;
                actions.Add(new($"Plan {emptyDays} unscheduled day(s)", "Some trip days have no planned activities yet.", "info", penalty, "timeline"));
            }
        }
        scheduleScore = Math.Clamp(scheduleScore, 0, 30);

        // 2. Booking Vault Coverage (25 pts)
        var bookableItems = trip.Days.SelectMany(d => d.Items)
            .Where(i => i.RequiresBooking || i.ItemType is ScheduleItemType.Flight or ScheduleItemType.Lodging)
            .ToList();

        double vaultScore;
        if (bookableItems.Count == 0)
        {
            vaultScore = trip.Bookings.Any(b => b.Status == BookingStatus.Confirmed && !string.IsNullOrWhiteSpace(b.ConfirmationCode))
                ? 25
                : 15;
        }
        else
        {
            var confirmedIds = trip.Bookings
                .Where(b => b.Status == BookingStatus.Confirmed && !string.IsNullOrWhiteSpace(b.ConfirmationCode))
                .Select(b => b.Id)
                .ToHashSet();

            int covered = bookableItems.Count(i => i.BookingReferenceId.HasValue && confirmedIds.Contains(i.BookingReferenceId.Value));
            double ratio = (double)covered / bookableItems.Count;
            vaultScore = Math.Round(ratio * 25, 1);

            int missing = bookableItems.Count - covered;
            if (missing > 0)
            {
                int pts = (int)Math.Ceiling(25 - vaultScore);
                actions.Add(new($"Link {missing} confirmation code(s) in Vault", "Flights, lodging, or booked tours are missing a confirmed booking reference.", "warning", pts, "vault"));
            }
        }

        // 3. Packing Readiness (25 pts)
        double packingScore;
        if (trip.PackingItems.Count == 0)
        {
            packingScore = 0;
            actions.Add(new("Generate your Auto-Packing checklist", "Sync packing items from your itinerary activity tags.", "warning", 25, "packing"));
        }
        else
        {
            double totalWeight = trip.PackingItems.Sum(p => p.IsEssential ? 2.0 : 1.0);
            double packedWeight = trip.PackingItems.Where(p => p.IsPacked).Sum(p => p.IsEssential ? 2.0 : 1.0);
            packingScore = Math.Round((packedWeight / totalWeight) * 25, 1);

            int unpackedEssentials = trip.PackingItems.Count(p => p.IsEssential && !p.IsPacked);
            int unpackedTotal = trip.PackingItems.Count(p => !p.IsPacked);
            if (unpackedTotal > 0)
            {
                int pts = (int)Math.Ceiling(25 - packingScore);
                string desc = unpackedEssentials > 0
                    ? $"{unpackedEssentials} essential item(s) and {unpackedTotal - unpackedEssentials} other item(s) left to pack."
                    : $"{unpackedTotal} packing item(s) still unchecked.";
                actions.Add(new("Finish packing checklist", desc, unpackedEssentials > 0 ? "warning" : "info", pts, "packing"));
            }
        }

        // 4. Budget Alignment (20 pts)
        double budgetScore = 0;
        if (budget.TotalPlannedByCategory > 0 || trip.TotalBudgetCap > 0)
        {
            budgetScore += 10;
            if (!budget.IsOverTotalCap)
            {
                budgetScore += 10;
            }
            else
            {
                decimal overRatio = budget.TripBudgetCap > 0
                    ? (budget.TotalActualSpent - budget.TripBudgetCap) / budget.TripBudgetCap
                    : 1;
                double remainingBudgetPts = Math.Max(0, 10 - (double)overRatio * 20);
                budgetScore += Math.Round(remainingBudgetPts, 1);
                actions.Add(new("Review over-budget categories", $"Actual spending exceeds your trip cap by {budget.TotalActualSpent - budget.TripBudgetCap:N0} {trip.Currency}.", "critical", (int)Math.Ceiling(10 - remainingBudgetPts), "budget"));
            }
        }
        else
        {
            actions.Add(new("Set category budget targets", "Define planned spending targets to track actual expenses.", "info", 10, "budget"));
        }

        int finalScore = (int)Math.Clamp(Math.Round(scheduleScore + vaultScore + packingScore + budgetScore), 0, 100);

        var (label, tone) = finalScore switch
        {
            >= 85 => ("Ready for Takeoff", "emerald"),
            >= 65 => ("On Track — Minor Checks", "blue"),
            >= 40 => ("Needs Attention", "amber"),
            _ => ("Early Planning", "rose")
        };

        var pillars = new List<ReadinessPillar>
        {
            new("Schedule Integrity", Math.Round(scheduleScore, 1), 30,
                audit.HasIssues ? $"{audit.OverlapCount} overlap, {audit.TightGapCount} tight gaps" : "No conflicts detected"),
            new("Booking Vault", Math.Round(vaultScore, 1), 25,
                $"{trip.Bookings.Count(b => b.Status == BookingStatus.Confirmed)} confirmed reference(s)"),
            new("Packing Matrix", Math.Round(packingScore, 1), 25,
                $"{trip.PackingItems.Count(p => p.IsPacked)}/{trip.PackingItems.Count} items packed"),
            new("Budget Alignment", Math.Round(budgetScore, 1), 20,
                budget.IsOverTotalCap ? "Over budget cap" : $"{budget.OverallUtilizationPercent:N0}% of cap spent")
        };

        return new TripReadinessReport(
            finalScore,
            label,
            tone,
            pillars,
            actions.OrderByDescending(a => a.PotentialPoints).ToList());
    }
}
