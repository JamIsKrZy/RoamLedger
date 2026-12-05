namespace RoamLedger.Domain.Enums;

public enum ScheduleItemType
{
    Flight,
    Lodging,
    Transit,
    Activity,
    Dining,
    Buffer,
    Other
}

public enum ActivityTag
{
    Flight,
    Hiking,
    BeachSwim,
    FineDining,
    CityWalking,
    RainyWeather,
    ColdWeather,
    Photography,
    International,
    Business,
    Camping
}

public enum BudgetCategory
{
    Flights,
    Lodging,
    Transit,
    Activities,
    Dining,
    ShoppingGear,
    EmergencyMisc
}

public enum ExpenseStatus
{
    Planned,
    Booked,
    Paid
}

public enum BookingType
{
    Flight,
    Hotel,
    RailTransit,
    TourActivity,
    CarRental,
    Insurance,
    VisaEntry,
    Other
}

public enum BookingStatus
{
    Confirmed,
    Pending,
    Cancelled
}

public enum PackingCategory
{
    Documents,
    Clothing,
    Footwear,
    GearTech,
    Toiletries,
    HealthSafety,
    ActivitySpecific
}

public enum GapSeverity
{
    Ok,
    Tight,
    Overlap,
    Invalid
}

public enum UserRole
{
    User,
    Admin
}
