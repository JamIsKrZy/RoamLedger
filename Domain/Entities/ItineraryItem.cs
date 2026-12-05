using RoamLedger.Domain.Enums;

namespace RoamLedger.Domain.Entities;

public class ItineraryItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TripDayId { get; set; }
    public TripDay? TripDay { get; set; }

    public string Title { get; set; } = string.Empty;
    public ScheduleItemType ItemType { get; set; } = ScheduleItemType.Activity;
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string? Location { get; set; }
    public string? Notes { get; set; }
    public List<ActivityTag> ActivityTags { get; set; } = [];
    public decimal EstimatedCost { get; set; }
    public bool RequiresBooking { get; set; }
    public int? CustomMinGapAfterMinutes { get; set; }

    public Guid? BookingReferenceId { get; set; }
    public BookingReference? BookingReference { get; set; }
}
