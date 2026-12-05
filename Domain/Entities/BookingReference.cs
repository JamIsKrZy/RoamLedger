using RoamLedger.Domain.Enums;

namespace RoamLedger.Domain.Entities;

public class BookingReference
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TripId { get; set; }
    public Trip? Trip { get; set; }

    public string Title { get; set; } = string.Empty;
    public BookingType BookingType { get; set; } = BookingType.Flight;
    public string Provider { get; set; } = string.Empty;
    public string ConfirmationCode { get; set; } = string.Empty;
    public BookingStatus Status { get; set; } = BookingStatus.Confirmed;
    public DateTimeOffset? CheckInOrEventTime { get; set; }
    public string? TerminalGateOrSeat { get; set; }
    public string? ContactInfo { get; set; }
    public string? BookingUrl { get; set; }
    public string? Notes { get; set; }
}
