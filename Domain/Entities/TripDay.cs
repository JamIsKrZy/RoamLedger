namespace RoamLedger.Domain.Entities;

public class TripDay
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TripId { get; set; }
    public Trip? Trip { get; set; }

    public int DayNumber { get; set; }
    public DateOnly Date { get; set; }
    public string LocationCity { get; set; } = string.Empty;
    public string? Summary { get; set; }

    public List<ItineraryItem> Items { get; set; } = [];
}
