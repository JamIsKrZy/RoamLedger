using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RoamLedger.Application.Services;
using RoamLedger.Domain.Entities;
using RoamLedger.Domain.Enums;

namespace RoamLedger.Infrastructure.Persistence;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(
        RoamLedgerDbContext db,
        AutoPackingEngine packingEngine,
        IPasswordHasher<AppUser> passwordHasher,
        CancellationToken ct = default)
    {
        if (!await db.PackingRules.AnyAsync(ct))
        {
            db.PackingRules.AddRange(GetDefaultPackingRules());
            await db.SaveChangesAsync(ct);
        }

        AppUser? travelerUser = await db.Users.FirstOrDefaultAsync(u => u.Email == "traveler@roamledger.local", ct);
        if (!await db.Users.AnyAsync(ct))
        {
            var adminUser = new AppUser
            {
                Id = Guid.NewGuid(),
                Email = "admin@roamledger.local",
                DisplayName = "Alex Mercer (Admin)",
                Role = UserRole.Admin,
                HasCompletedTutorial = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            adminUser.PasswordHash = passwordHasher.HashPassword(adminUser, "Admin123!");

            travelerUser = new AppUser
            {
                Id = Guid.NewGuid(),
                Email = "traveler@roamledger.local",
                DisplayName = "Maya Lin",
                Role = UserRole.User,
                HasCompletedTutorial = false,
                CreatedAt = DateTimeOffset.UtcNow
            };
            travelerUser.PasswordHash = passwordHasher.HashPassword(travelerUser, "Travel123!");

            db.Users.AddRange(adminUser, travelerUser);
            await db.SaveChangesAsync(ct);
        }

        // Backfill any legacy pre-auth trips to the default traveler account
        if (travelerUser is not null)
        {
            var orphanTrips = await db.Trips.Where(t => t.OwnerUserId == Guid.Empty).ToListAsync(ct);
            if (orphanTrips.Count > 0)
            {
                foreach (var trip in orphanTrips)
                {
                    trip.OwnerUserId = travelerUser.Id;
                }
                await db.SaveChangesAsync(ct);
            }
        }

        if (!await db.Trips.AnyAsync(ct) && travelerUser is not null)
        {
            var rules = await db.PackingRules.AsNoTracking().ToListAsync(ct);
            var sampleTrip = BuildSampleTripForUser(travelerUser.Id, packingEngine, rules);
            db.Trips.Add(sampleTrip);
            await db.SaveChangesAsync(ct);
        }
    }

    public static Trip BuildSampleTripForUser(Guid ownerUserId, AutoPackingEngine packingEngine, IReadOnlyList<PackingRule> rules)
    {
        var trip = BuildSampleTrip(ownerUserId);
        trip.PackingItems = packingEngine.BuildSyncedPackingList(trip, rules);
        foreach (var item in trip.PackingItems.Take(5))
        {
            item.IsPacked = true;
        }
        return trip;
    }

    public static List<PackingRule> GetDefaultPackingRules() =>
    [
        // Flight
        new() { Tag = ActivityTag.Flight, ItemName = "Boarding Pass / Offline Airline App", Category = PackingCategory.Documents, BaseQuantity = 1, IsEssential = true },
        new() { Tag = ActivityTag.Flight, ItemName = "Noise-Cancelling Earbuds & Neck Pillow", Category = PackingCategory.GearTech, BaseQuantity = 1, IsEssential = false },
        new() { Tag = ActivityTag.Flight, ItemName = "10,000mAh Power Bank (Carry-on)", Category = PackingCategory.GearTech, BaseQuantity = 1, IsEssential = true },
        new() { Tag = ActivityTag.Flight, ItemName = "Empty Reusable Water Bottle", Category = PackingCategory.ActivitySpecific, BaseQuantity = 1, IsEssential = false },

        // International
        new() { Tag = ActivityTag.International, ItemName = "Passport (6+ Months Validity)", Category = PackingCategory.Documents, BaseQuantity = 1, IsEssential = true },
        new() { Tag = ActivityTag.International, ItemName = "Universal Travel Power Adapter", Category = PackingCategory.GearTech, BaseQuantity = 1, IsEssential = true },
        new() { Tag = ActivityTag.International, ItemName = "eSIM / Pocket Wi-Fi Voucher", Category = PackingCategory.Documents, BaseQuantity = 1, IsEssential = true },
        new() { Tag = ActivityTag.International, ItemName = "Travel Insurance Policy PDF", Category = PackingCategory.Documents, BaseQuantity = 1, IsEssential = true },

        // CityWalking
        new() { Tag = ActivityTag.CityWalking, ItemName = "Broken-In Walking Sneakers", Category = PackingCategory.Footwear, BaseQuantity = 1, IsEssential = true },
        new() { Tag = ActivityTag.CityWalking, ItemName = "Breathable Socks", Category = PackingCategory.Clothing, BaseQuantity = 1, PerDay = true, IsEssential = true },
        new() { Tag = ActivityTag.CityWalking, ItemName = "Crossbody Daypack", Category = PackingCategory.GearTech, BaseQuantity = 1, IsEssential = false },
        new() { Tag = ActivityTag.CityWalking, ItemName = "Blister Bandages", Category = PackingCategory.HealthSafety, BaseQuantity = 1, IsEssential = false },

        // Hiking
        new() { Tag = ActivityTag.Hiking, ItemName = "Trail Hiking Shoes / Boots", Category = PackingCategory.Footwear, BaseQuantity = 1, IsEssential = true },
        new() { Tag = ActivityTag.Hiking, ItemName = "Moisture-Wicking Trail Shirt", Category = PackingCategory.Clothing, BaseQuantity = 1, PerDay = true, IsEssential = true },
        new() { Tag = ActivityTag.Hiking, ItemName = "Compact First-Aid Kit & Electrolytes", Category = PackingCategory.HealthSafety, BaseQuantity = 1, IsEssential = true },
        new() { Tag = ActivityTag.Hiking, ItemName = "Sunscreen & Lip Balm SPF 30+", Category = PackingCategory.Toiletries, BaseQuantity = 1, IsEssential = false },

        // RainyWeather
        new() { Tag = ActivityTag.RainyWeather, ItemName = "Packable Waterproof Rain Jacket", Category = PackingCategory.Clothing, BaseQuantity = 1, IsEssential = true },
        new() { Tag = ActivityTag.RainyWeather, ItemName = "Compact Windproof Umbrella", Category = PackingCategory.ActivitySpecific, BaseQuantity = 1, IsEssential = false },
        new() { Tag = ActivityTag.RainyWeather, ItemName = "Waterproof Dry Pouch for Phone/Docs", Category = PackingCategory.GearTech, BaseQuantity = 1, IsEssential = false },

        // ColdWeather
        new() { Tag = ActivityTag.ColdWeather, ItemName = "Packable Down / Insulated Jacket", Category = PackingCategory.Clothing, BaseQuantity = 1, IsEssential = true },
        new() { Tag = ActivityTag.ColdWeather, ItemName = "Thermal Base Layer Top", Category = PackingCategory.Clothing, BaseQuantity = 1, PerDay = true, IsEssential = true },
        new() { Tag = ActivityTag.ColdWeather, ItemName = "Knit Beanie & Touchscreen Gloves", Category = PackingCategory.Clothing, BaseQuantity = 1, IsEssential = false },

        // BeachSwim
        new() { Tag = ActivityTag.BeachSwim, ItemName = "Swimwear", Category = PackingCategory.Clothing, BaseQuantity = 2, IsEssential = true },
        new() { Tag = ActivityTag.BeachSwim, ItemName = "Quick-Dry Microfiber Towel", Category = PackingCategory.ActivitySpecific, BaseQuantity = 1, IsEssential = false },
        new() { Tag = ActivityTag.BeachSwim, ItemName = "Reef-Safe Sunscreen & Polarized Sunglasses", Category = PackingCategory.Toiletries, BaseQuantity = 1, IsEssential = true },

        // FineDining
        new() { Tag = ActivityTag.FineDining, ItemName = "Smart-Casual Evening Outfit", Category = PackingCategory.Clothing, BaseQuantity = 1, IsEssential = true },
        new() { Tag = ActivityTag.FineDining, ItemName = "Dress Shoes / Loafers", Category = PackingCategory.Footwear, BaseQuantity = 1, IsEssential = false },

        // Photography
        new() { Tag = ActivityTag.Photography, ItemName = "Camera + Extra Batteries & SD Cards", Category = PackingCategory.GearTech, BaseQuantity = 1, IsEssential = true },
        new() { Tag = ActivityTag.Photography, ItemName = "Microfiber Lens Cloth", Category = PackingCategory.GearTech, BaseQuantity = 1, IsEssential = false },

        // Business
        new() { Tag = ActivityTag.Business, ItemName = "Laptop + Charger & HDMI/USB-C Hub", Category = PackingCategory.GearTech, BaseQuantity = 1, IsEssential = true },
        new() { Tag = ActivityTag.Business, ItemName = "Blazer / Wrinkle-Free Button-Down", Category = PackingCategory.Clothing, BaseQuantity = 2, IsEssential = true },

        // Camping
        new() { Tag = ActivityTag.Camping, ItemName = "Headlamp with Extra Batteries", Category = PackingCategory.GearTech, BaseQuantity = 1, IsEssential = true },
        new() { Tag = ActivityTag.Camping, ItemName = "Insect Repellent & Multi-Tool", Category = PackingCategory.HealthSafety, BaseQuantity = 1, IsEssential = false }
    ];

    private static Trip BuildSampleTrip(Guid ownerUserId)
    {
        var start = DateOnly.FromDateTime(DateTime.Today.AddDays(14));
        var tripId = Guid.NewGuid();

        var flightBookingId = Guid.NewGuid();
        var hotelBookingId = Guid.NewGuid();
        var railBookingId = Guid.NewGuid();

        var trip = new Trip
        {
            Id = tripId,
            OwnerUserId = ownerUserId,
            Title = "Tokyo & Hakone Autumn Expedition",
            Destination = "Tokyo & Hakone, Japan",
            StartDate = start,
            EndDate = start.AddDays(3),
            Currency = "USD",
            DefaultTightGapMinutes = 30,
            PostFlightBufferMinutes = 75,
            TotalBudgetCap = 2400m,
            Notes = "Demonstrates RoamLedger's post-flight tight gap warning on Day 1, auto-packing matrix driven by Hiking/Rainy/FineDining tags, and linked confirmation vault."
        };

        trip.Bookings =
        [
            new BookingReference
            {
                Id = flightBookingId,
                TripId = tripId,
                Title = "ANA Flight NH 820 -> Tokyo Haneda (HND)",
                BookingType = BookingType.Flight,
                Provider = "All Nippon Airways",
                ConfirmationCode = "ANA-7K9P2M",
                Status = BookingStatus.Confirmed,
                CheckInOrEventTime = new DateTimeOffset(start.ToDateTime(new TimeOnly(14, 15)), TimeSpan.FromHours(9)).ToUniversalTime(),
                TerminalGateOrSeat = "Terminal 3 • Seat 24A",
                ContactInfo = "+81-3-6741-8800",
                Notes = "Includes 2 checked bags (23kg each)."
            },
            new BookingReference
            {
                Id = hotelBookingId,
                TripId = tripId,
                Title = "Hotel Gracery Shinjuku (3 Nights)",
                BookingType = BookingType.Hotel,
                Provider = "Booking.com",
                ConfirmationCode = "BKG-4491028",
                Status = BookingStatus.Confirmed,
                CheckInOrEventTime = new DateTimeOffset(start.ToDateTime(new TimeOnly(15, 30)), TimeSpan.FromHours(9)).ToUniversalTime(),
                TerminalGateOrSeat = "Superior Twin • Non-Smoking",
                ContactInfo = "+81-3-6833-1111",
                Notes = "Check-in from 14:00, luggage storage available."
            },
            new BookingReference
            {
                Id = railBookingId,
                TripId = tripId,
                Title = "Odakyu Romancecar to Hakone-Yumoto",
                BookingType = BookingType.RailTransit,
                Provider = "Odakyu Electric Railway",
                ConfirmationCode = "ROM-8821X",
                Status = BookingStatus.Confirmed,
                TerminalGateOrSeat = "Car 4 • Seats 7A/7B",
                Notes = "Departs Shinjuku West Exit."
            }
        ];

        var day1Id = Guid.NewGuid();
        var day2Id = Guid.NewGuid();
        var day3Id = Guid.NewGuid();
        var day4Id = Guid.NewGuid();

        var itemFlightId = Guid.NewGuid();
        var itemTransferId = Guid.NewGuid();
        var itemHotelId = Guid.NewGuid();
        var itemDinnerId = Guid.NewGuid();
        var itemHikeId = Guid.NewGuid();

        trip.Days =
        [
            new TripDay
            {
                Id = day1Id,
                TripId = tripId,
                DayNumber = 1,
                Date = start,
                LocationCity = "Tokyo (Haneda -> Shinjuku)",
                Summary = "Arrival day — intentionally includes a 10-minute tight gap after landing to showcase validation.",
                Items =
                [
                    new ItineraryItem
                    {
                        Id = itemFlightId,
                        TripDayId = day1Id,
                        Title = "Arrive at Tokyo Haneda (NH 820)",
                        ItemType = ScheduleItemType.Flight,
                        StartTime = new TimeOnly(8, 30),
                        EndTime = new TimeOnly(14, 15),
                        Location = "Haneda Airport Terminal 3",
                        ActivityTags = [ActivityTag.Flight, ActivityTag.International],
                        EstimatedCost = 780m,
                        RequiresBooking = true,
                        BookingReferenceId = flightBookingId,
                        Notes = "Clear immigration, pick up eSIM / IC card."
                    },
                    new ItineraryItem
                    {
                        Id = itemTransferId,
                        TripDayId = day1Id,
                        Title = "Shibuya Sky Observation Slot (Risky 10m post-flight!)",
                        ItemType = ScheduleItemType.Activity,
                        StartTime = new TimeOnly(14, 25),
                        EndTime = new TimeOnly(15, 45),
                        Location = "Shibuya Scramble Square",
                        ActivityTags = [ActivityTag.CityWalking, ActivityTag.Photography],
                        EstimatedCost = 22m,
                        RequiresBooking = true,
                        Notes = "Booked way too close to flight landing — adjust time or add buffer!"
                    },
                    new ItineraryItem
                    {
                        Id = itemHotelId,
                        TripDayId = day1Id,
                        Title = "Check in at Hotel Gracery Shinjuku",
                        ItemType = ScheduleItemType.Lodging,
                        StartTime = new TimeOnly(16, 30),
                        EndTime = new TimeOnly(17, 15),
                        Location = "Kabukicho, Shinjuku",
                        ActivityTags = [ActivityTag.CityWalking],
                        EstimatedCost = 480m,
                        RequiresBooking = true,
                        BookingReferenceId = hotelBookingId
                    },
                    new ItineraryItem
                    {
                        Id = itemDinnerId,
                        TripDayId = day1Id,
                        Title = "Omakase Welcome Dinner",
                        ItemType = ScheduleItemType.Dining,
                        StartTime = new TimeOnly(19, 00),
                        EndTime = new TimeOnly(21, 00),
                        Location = "Ginza District",
                        ActivityTags = [ActivityTag.FineDining],
                        EstimatedCost = 145m,
                        RequiresBooking = false
                    }
                ]
            },
            new TripDay
            {
                Id = day2Id,
                TripId = tripId,
                DayNumber = 2,
                Date = start.AddDays(1),
                LocationCity = "Hakone",
                Summary = "Mountain loop, ropeway, and lakeside trail hike.",
                Items =
                [
                    new ItineraryItem
                    {
                        TripDayId = day2Id,
                        Title = "Odakyu Romancecar Express to Hakone",
                        ItemType = ScheduleItemType.Transit,
                        StartTime = new TimeOnly(8, 00),
                        EndTime = new TimeOnly(9, 25),
                        Location = "Shinjuku Station -> Hakone-Yumoto",
                        ActivityTags = [ActivityTag.CityWalking],
                        EstimatedCost = 36m,
                        RequiresBooking = true,
                        BookingReferenceId = railBookingId
                    },
                    new ItineraryItem
                    {
                        Id = itemHikeId,
                        TripDayId = day2Id,
                        Title = "Old Tokaido Cedar Trail & Lake Ashi Hike",
                        ItemType = ScheduleItemType.Activity,
                        StartTime = new TimeOnly(10, 30),
                        EndTime = new TimeOnly(14, 00),
                        Location = "Moto-Hakone Trailhead",
                        ActivityTags = [ActivityTag.Hiking, ActivityTag.RainyWeather, ActivityTag.ColdWeather, ActivityTag.Photography],
                        EstimatedCost = 18m,
                        RequiresBooking = false,
                        Notes = "Forecast shows crisp 11°C mountain mist."
                    },
                    new ItineraryItem
                    {
                        TripDayId = day2Id,
                        Title = "Return Train to Shinjuku",
                        ItemType = ScheduleItemType.Transit,
                        StartTime = new TimeOnly(17, 15),
                        EndTime = new TimeOnly(18, 45),
                        Location = "Hakone-Yumoto -> Shinjuku",
                        ActivityTags = [ActivityTag.CityWalking],
                        EstimatedCost = 24m
                    }
                ]
            },
            new TripDay
            {
                Id = day3Id,
                TripId = tripId,
                DayNumber = 3,
                Date = start.AddDays(2),
                LocationCity = "Tokyo (Asakusa & Ueno)",
                Summary = "Cultural districts, museums, and street food walk.",
                Items =
                [
                    new ItineraryItem
                    {
                        TripDayId = day3Id,
                        Title = "Senso-ji Morning Walk & Coffee",
                        ItemType = ScheduleItemType.Activity,
                        StartTime = new TimeOnly(8, 30),
                        EndTime = new TimeOnly(11, 00),
                        Location = "Asakusa",
                        ActivityTags = [ActivityTag.CityWalking, ActivityTag.Photography],
                        EstimatedCost = 15m
                    },
                    new ItineraryItem
                    {
                        TripDayId = day3Id,
                        Title = "Tokyo National Museum",
                        ItemType = ScheduleItemType.Activity,
                        StartTime = new TimeOnly(12, 00),
                        EndTime = new TimeOnly(14, 30),
                        Location = "Ueno Park",
                        ActivityTags = [ActivityTag.CityWalking],
                        EstimatedCost = 12m
                    }
                ]
            },
            new TripDay
            {
                Id = day4Id,
                TripId = tripId,
                DayNumber = 4,
                Date = start.AddDays(3),
                LocationCity = "Tokyo -> Home",
                Summary = "Souvenir shopping and return flight.",
                Items =
                [
                    new ItineraryItem
                    {
                        TripDayId = day4Id,
                        Title = "Airport Limousine Bus to Haneda",
                        ItemType = ScheduleItemType.Transit,
                        StartTime = new TimeOnly(10, 00),
                        EndTime = new TimeOnly(11, 00),
                        Location = "Shinjuku Expressway Bus Terminal",
                        ActivityTags = [ActivityTag.CityWalking],
                        EstimatedCost = 14m
                    },
                    new ItineraryItem
                    {
                        TripDayId = day4Id,
                        Title = "Departure Flight Home",
                        ItemType = ScheduleItemType.Flight,
                        StartTime = new TimeOnly(13, 30),
                        EndTime = new TimeOnly(18, 45),
                        Location = "Haneda Terminal 3",
                        ActivityTags = [ActivityTag.Flight, ActivityTag.International],
                        EstimatedCost = 0m,
                        RequiresBooking = true,
                        BookingReferenceId = flightBookingId
                    }
                ]
            }
        ];

        trip.BudgetCategoryPlans =
        [
            new() { TripId = tripId, Category = BudgetCategory.Flights, PlannedAmount = 850m },
            new() { TripId = tripId, Category = BudgetCategory.Lodging, PlannedAmount = 540m },
            new() { TripId = tripId, Category = BudgetCategory.Transit, PlannedAmount = 140m },
            new() { TripId = tripId, Category = BudgetCategory.Activities, PlannedAmount = 180m },
            new() { TripId = tripId, Category = BudgetCategory.Dining, PlannedAmount = 380m },
            new() { TripId = tripId, Category = BudgetCategory.ShoppingGear, PlannedAmount = 200m },
            new() { TripId = tripId, Category = BudgetCategory.EmergencyMisc, PlannedAmount = 110m }
        ];

        trip.Expenses =
        [
            new() { TripId = tripId, ItineraryItemId = itemFlightId, Title = "ANA Roundtrip Airfare (NH 820)", Category = BudgetCategory.Flights, PlannedAmount = 850m, ActualAmount = 780m, Status = ExpenseStatus.Paid, SpentDate = start.AddDays(-20) },
            new() { TripId = tripId, ItineraryItemId = itemHotelId, Title = "Hotel Gracery Shinjuku (3 nights)", Category = BudgetCategory.Lodging, PlannedAmount = 540m, ActualAmount = 480m, Status = ExpenseStatus.Booked, SpentDate = start.AddDays(-12) },
            new() { TripId = tripId, Title = "Odakyu Romancecar + Suica IC Load", Category = BudgetCategory.Transit, PlannedAmount = 120m, ActualAmount = 74m, Status = ExpenseStatus.Paid, SpentDate = start.AddDays(-3) },
            new() { TripId = tripId, ItineraryItemId = itemTransferId, Title = "Shibuya Sky & Museum Passes", Category = BudgetCategory.Activities, PlannedAmount = 90m, ActualAmount = 52m, Status = ExpenseStatus.Booked, SpentDate = start.AddDays(-2) },
            new() { TripId = tripId, ItineraryItemId = itemDinnerId, Title = "Ginza Omakase Deposit & Meals Estimate", Category = BudgetCategory.Dining, PlannedAmount = 380m, ActualAmount = 145m, Status = ExpenseStatus.Booked, SpentDate = start },
            new() { TripId = tripId, Title = "Packable Rain Shell & eSIM Data Plan", Category = BudgetCategory.ShoppingGear, PlannedAmount = 150m, ActualAmount = 118m, Status = ExpenseStatus.Paid, SpentDate = start.AddDays(-5) }
        ];

        return trip;
    }
}
