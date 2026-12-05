using RoamLedger.Application.Models;
using RoamLedger.Domain.Entities;
using RoamLedger.Domain.Enums;

namespace RoamLedger.Application.Services;

public class TimelineValidationService
{
    public TimelineAuditResult AuditTrip(Trip trip)
    {
        var dayAnalyses = new List<DayScheduleAnalysis>();
        int totalItems = 0;
        int totalOverlaps = 0;
        int totalTight = 0;
        int totalInvalid = 0;
        int unbookedRequired = 0;

        foreach (var day in trip.Days.OrderBy(d => d.DayNumber))
        {
            var ordered = day.Items
                .OrderBy(i => i.StartTime)
                .ThenBy(i => i.EndTime)
                .ToList();

            totalItems += ordered.Count;
            var gaps = new List<ScheduleGapCheck>();
            int dayOverlaps = 0;
            int dayTight = 0;
            int dayInvalid = 0;

            for (int i = 0; i < ordered.Count; i++)
            {
                var current = ordered[i];
                if (current.RequiresBooking && current.BookingReferenceId is null)
                {
                    unbookedRequired++;
                }

                if (current.EndTime <= current.StartTime)
                {
                    dayInvalid++;
                    gaps.Add(new ScheduleGapCheck(
                        day.Id,
                        day.DayNumber,
                        current.Id,
                        current.Title,
                        null,
                        null,
                        0,
                        0,
                        GapSeverity.Invalid,
                        $"'{current.Title}' has an end time ({current.EndTime:HH:mm}) that is not after its start time ({current.StartTime:HH:mm}).",
                        false));
                }

                if (i == 0) continue;

                var prev = ordered[i - 1];
                var gapMinutes = (int)Math.Round((current.StartTime.ToTimeSpan() - prev.EndTime.ToTimeSpan()).TotalMinutes);
                var isPostFlight = prev.ItemType == ScheduleItemType.Flight;

                int requiredGap;
                if (prev.CustomMinGapAfterMinutes.HasValue)
                {
                    requiredGap = prev.CustomMinGapAfterMinutes.Value;
                }
                else if (isPostFlight)
                {
                    requiredGap = trip.PostFlightBufferMinutes;
                }
                else if (prev.ItemType == ScheduleItemType.Buffer || current.ItemType == ScheduleItemType.Buffer)
                {
                    requiredGap = 0;
                }
                else
                {
                    requiredGap = trip.DefaultTightGapMinutes;
                }

                GapSeverity severity;
                string message;

                if (gapMinutes < 0)
                {
                    severity = GapSeverity.Overlap;
                    dayOverlaps++;
                    message = $"Time overlap of {Math.Abs(gapMinutes)} min between '{prev.Title}' (ends {prev.EndTime:HH:mm}) and '{current.Title}' (starts {current.StartTime:HH:mm}).";
                }
                else if (gapMinutes < requiredGap)
                {
                    severity = GapSeverity.Tight;
                    dayTight++;
                    message = isPostFlight
                        ? $"Tight post-flight turnaround: only {gapMinutes} min between flight landing ({prev.EndTime:HH:mm}) and '{current.Title}' ({current.StartTime:HH:mm}). Recommended ≥ {requiredGap} min."
                        : $"Tight transition: only {gapMinutes} min between '{prev.Title}' and '{current.Title}'. Recommended ≥ {requiredGap} min.";
                }
                else
                {
                    severity = GapSeverity.Ok;
                    message = $"{gapMinutes} min transition buffer";
                }

                gaps.Add(new ScheduleGapCheck(
                    day.Id,
                    day.DayNumber,
                    prev.Id,
                    prev.Title,
                    current.Id,
                    current.Title,
                    gapMinutes,
                    requiredGap,
                    severity,
                    message,
                    isPostFlight));
            }

            totalOverlaps += dayOverlaps;
            totalTight += dayTight;
            totalInvalid += dayInvalid;

            dayAnalyses.Add(new DayScheduleAnalysis(day, ordered, gaps, dayOverlaps, dayTight, dayInvalid));
        }

        return new TimelineAuditResult(
            dayAnalyses,
            totalItems,
            totalOverlaps,
            totalTight,
            totalInvalid,
            unbookedRequired);
    }
}
