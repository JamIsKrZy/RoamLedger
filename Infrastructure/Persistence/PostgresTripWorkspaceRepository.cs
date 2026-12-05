using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Components.Authorization;
using RoamLedger.Application.Interfaces;
using RoamLedger.Application.Services;
using RoamLedger.Domain.Entities;
using RoamLedger.Domain.Enums;
using RoamLedger.Infrastructure.Auth;

namespace RoamLedger.Infrastructure.Persistence;

public class PostgresTripWorkspaceRepository(
    IDbContextFactory<RoamLedgerDbContext> dbFactory,
    AutoPackingEngine packingEngine,
    AuthenticationStateProvider authStateProvider) : ITripWorkspaceRepository
{
    public async Task<List<Trip>> GetTripsForUserAsync(Guid ownerUserId, CancellationToken ct = default)
    {
        var currentUser = await GetCurrentUserAsync();
        if (!currentUser.IsAuthenticated) return [];
        if (ownerUserId != currentUser.UserId && !currentUser.IsAdmin) ownerUserId = currentUser.UserId;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Trips
            .AsNoTracking()
            .Where(t => t.OwnerUserId == ownerUserId)
            .Include(t => t.Days)
                .ThenInclude(d => d.Items)
            .Include(t => t.BudgetCategoryPlans)
            .Include(t => t.Expenses)
            .Include(t => t.PackingItems)
            .Include(t => t.Bookings)
            .OrderBy(t => t.StartDate)
            .ToListAsync(ct);
    }

    public async Task<List<Trip>> GetAllTripsAdminAsync(CancellationToken ct = default)
    {
        await RequireAdminAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Trips
            .AsNoTracking()
            .Include(t => t.OwnerUser)
            .Include(t => t.Days)
                .ThenInclude(d => d.Items)
            .Include(t => t.BudgetCategoryPlans)
            .Include(t => t.Expenses)
            .Include(t => t.PackingItems)
            .Include(t => t.Bookings)
            .OrderBy(t => t.StartDate)
            .ToListAsync(ct);
    }

    public async Task<Trip?> GetTripFullAsync(Guid tripId, Guid requestingUserId, bool isAdmin = false, CancellationToken ct = default)
    {
        var currentUser = await GetCurrentUserAsync();
        if (!currentUser.IsAuthenticated) return null;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var query = db.Trips
            .AsNoTracking()
            .Include(t => t.OwnerUser)
            .Include(t => t.Days.OrderBy(d => d.DayNumber))
                .ThenInclude(d => d.Items)
                    .ThenInclude(i => i.BookingReference)
            .Include(t => t.BudgetCategoryPlans)
            .Include(t => t.Expenses)
            .Include(t => t.PackingItems)
            .Include(t => t.Bookings)
            .AsSplitQuery();

        var trip = currentUser.IsAdmin
            ? await query.FirstOrDefaultAsync(t => t.Id == tripId, ct)
            : await query.FirstOrDefaultAsync(t => t.Id == tripId && t.OwnerUserId == currentUser.UserId, ct);

        if (trip is not null)
        {
            foreach (var day in trip.Days)
            {
                day.Items = day.Items.OrderBy(i => i.StartTime).ThenBy(i => i.EndTime).ToList();
            }
        }

        return trip;
    }

    public async Task<Trip> CreateTripAsync(Trip trip, CancellationToken ct = default)
    {
        var currentUser = await GetCurrentUserAsync();
        if (!currentUser.IsAuthenticated) throw new UnauthorizedAccessException("Sign in before creating a trip.");
        trip.OwnerUserId = currentUser.UserId;

        await using var db = await dbFactory.CreateDbContextAsync(ct);

        if (trip.Days.Count == 0 && trip.EndDate >= trip.StartDate)
        {
            var totalDays = trip.EndDate.DayNumber - trip.StartDate.DayNumber + 1;
            for (int i = 0; i < totalDays; i++)
            {
                trip.Days.Add(new TripDay
                {
                    TripId = trip.Id,
                    DayNumber = i + 1,
                    Date = trip.StartDate.AddDays(i),
                    LocationCity = trip.Destination
                });
            }
        }

        if (trip.BudgetCategoryPlans.Count == 0)
        {
            foreach (var category in Enum.GetValues<BudgetCategory>())
            {
                trip.BudgetCategoryPlans.Add(new BudgetCategoryPlan
                {
                    TripId = trip.Id,
                    Category = category,
                    PlannedAmount = 0m
                });
            }
        }

        db.Trips.Add(trip);
        await db.SaveChangesAsync(ct);
        return trip;
    }

    public async Task<Trip> CreateSampleTripForUserAsync(Guid ownerUserId, CancellationToken ct = default)
    {
        var currentUser = await GetCurrentUserAsync();
        if (!currentUser.IsAuthenticated || (ownerUserId != currentUser.UserId && !currentUser.IsAdmin))
            throw new UnauthorizedAccessException("You cannot create a trip for another account.");

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rules = await db.PackingRules.AsNoTracking().ToListAsync(ct);
        if (rules.Count == 0)
        {
            rules = DatabaseSeeder.GetDefaultPackingRules();
            db.PackingRules.AddRange(rules);
            await db.SaveChangesAsync(ct);
        }

        var sample = DatabaseSeeder.BuildSampleTripForUser(ownerUserId, packingEngine, rules);
        db.Trips.Add(sample);
        await db.SaveChangesAsync(ct);
        return sample;
    }

    public async Task UpdateTripAsync(Trip trip, Guid requestingUserId, bool isAdmin = false, CancellationToken ct = default)
    {
        var currentUser = await GetCurrentUserAsync();
        if (!currentUser.IsAuthenticated) throw new UnauthorizedAccessException("Sign in before updating a trip.");

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var existing = currentUser.IsAdmin
            ? await db.Trips.FirstOrDefaultAsync(t => t.Id == trip.Id, ct)
            : await db.Trips.FirstOrDefaultAsync(t => t.Id == trip.Id && t.OwnerUserId == currentUser.UserId, ct);
        if (existing is null) return;

        existing.Title = trip.Title;
        existing.Destination = trip.Destination;
        existing.StartDate = trip.StartDate;
        existing.EndDate = trip.EndDate;
        existing.Currency = trip.Currency;
        existing.DefaultTightGapMinutes = trip.DefaultTightGapMinutes;
        existing.PostFlightBufferMinutes = trip.PostFlightBufferMinutes;
        existing.TotalBudgetCap = trip.TotalBudgetCap;
        existing.Notes = trip.Notes;
        existing.UpdatedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteTripAsync(Guid tripId, Guid requestingUserId, bool isAdmin = false, CancellationToken ct = default)
    {
        var currentUser = await GetCurrentUserAsync();
        if (!currentUser.IsAuthenticated) throw new UnauthorizedAccessException("Sign in before deleting a trip.");

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var existing = currentUser.IsAdmin
            ? await db.Trips.FirstOrDefaultAsync(t => t.Id == tripId, ct)
            : await db.Trips.FirstOrDefaultAsync(t => t.Id == tripId && t.OwnerUserId == currentUser.UserId, ct);
        if (existing is null) return;

        db.Trips.Remove(existing);
        await db.SaveChangesAsync(ct);
    }

    public async Task<TripDay> AddOrUpdateDayAsync(TripDay day, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await RequireTripAccessAsync(db, day.TripId, ct);
        var existing = await db.TripDays.FirstOrDefaultAsync(d => d.Id == day.Id, ct);
        if (existing is not null && existing.TripId != day.TripId)
            throw new UnauthorizedAccessException("A trip day cannot be moved between trips.");
        if (existing is null)
        {
            db.TripDays.Add(day);
        }
        else
        {
            existing.DayNumber = day.DayNumber;
            existing.Date = day.Date;
            existing.LocationCity = day.LocationCity;
            existing.Summary = day.Summary;
        }
        await db.SaveChangesAsync(ct);
        return day;
    }

    public async Task<ItineraryItem> SaveItineraryItemAsync(ItineraryItem item, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var targetTripId = await db.TripDays
            .Where(d => d.Id == item.TripDayId)
            .Select(d => (Guid?)d.TripId)
            .FirstOrDefaultAsync(ct);
        if (!targetTripId.HasValue) throw new InvalidOperationException("The selected trip day no longer exists.");
        await RequireTripAccessAsync(db, targetTripId.Value, ct);

        var existing = await db.ItineraryItems.FirstOrDefaultAsync(i => i.Id == item.Id, ct);
        if (existing is not null)
        {
            var existingTripId = await db.TripDays.Where(d => d.Id == existing.TripDayId).Select(d => d.TripId).FirstAsync(ct);
            await RequireTripAccessAsync(db, existingTripId, ct);
        }
        if (existing is null)
        {
            db.ItineraryItems.Add(item);
        }
        else
        {
            existing.TripDayId = item.TripDayId;
            existing.Title = item.Title;
            existing.ItemType = item.ItemType;
            existing.StartTime = item.StartTime;
            existing.EndTime = item.EndTime;
            existing.Location = item.Location;
            existing.Notes = item.Notes;
            existing.ActivityTags = item.ActivityTags.ToList();
            existing.EstimatedCost = item.EstimatedCost;
            existing.RequiresBooking = item.RequiresBooking;
            existing.CustomMinGapAfterMinutes = item.CustomMinGapAfterMinutes;
            existing.BookingReferenceId = item.BookingReferenceId;
        }

        await db.SaveChangesAsync(ct);
        return item;
    }

    public async Task DeleteItineraryItemAsync(Guid itemId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var existing = await db.ItineraryItems.FirstOrDefaultAsync(i => i.Id == itemId, ct);
        if (existing is null) return;
        var tripId = await db.TripDays.Where(d => d.Id == existing.TripDayId).Select(d => d.TripId).FirstAsync(ct);
        await RequireTripAccessAsync(db, tripId, ct);
        db.ItineraryItems.Remove(existing);
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveBudgetCategoryPlansAsync(Guid tripId, IEnumerable<BudgetCategoryPlan> plans, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await RequireTripAccessAsync(db, tripId, ct);
        var existingPlans = await db.BudgetCategoryPlans.Where(p => p.TripId == tripId).ToListAsync(ct);

        foreach (var plan in plans)
        {
            var match = existingPlans.FirstOrDefault(e => e.Category == plan.Category);
            if (match is null)
            {
                db.BudgetCategoryPlans.Add(new BudgetCategoryPlan
                {
                    TripId = tripId,
                    Category = plan.Category,
                    PlannedAmount = plan.PlannedAmount
                });
            }
            else
            {
                match.PlannedAmount = plan.PlannedAmount;
            }
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<ExpenseItem> SaveExpenseAsync(ExpenseItem expense, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await RequireTripAccessAsync(db, expense.TripId, ct);
        var existing = await db.ExpenseItems.FirstOrDefaultAsync(e => e.Id == expense.Id, ct);
        if (existing is not null && existing.TripId != expense.TripId)
            throw new UnauthorizedAccessException("An expense cannot be moved between trips.");
        if (existing is null)
        {
            db.ExpenseItems.Add(expense);
        }
        else
        {
            existing.Title = expense.Title;
            existing.Category = expense.Category;
            existing.PlannedAmount = expense.PlannedAmount;
            existing.ActualAmount = expense.ActualAmount;
            existing.Status = expense.Status;
            existing.SpentDate = expense.SpentDate;
            existing.Notes = expense.Notes;
            existing.ItineraryItemId = expense.ItineraryItemId;
        }

        await db.SaveChangesAsync(ct);
        return expense;
    }

    public async Task DeleteExpenseAsync(Guid expenseId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var existing = await db.ExpenseItems.FirstOrDefaultAsync(e => e.Id == expenseId, ct);
        if (existing is null) return;
        await RequireTripAccessAsync(db, existing.TripId, ct);
        db.ExpenseItems.Remove(existing);
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<PackingRule>> GetPackingRulesAsync(CancellationToken ct = default)
    {
        var currentUser = await GetCurrentUserAsync();
        if (!currentUser.IsAuthenticated) throw new UnauthorizedAccessException("Sign in to access packing rules.");
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.PackingRules
            .AsNoTracking()
            .OrderBy(r => r.Tag)
            .ThenBy(r => r.ItemName)
            .ToListAsync(ct);
    }

    public async Task<PackingRule> SavePackingRuleAsync(PackingRule rule, CancellationToken ct = default)
    {
        await RequireAdminAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var existing = await db.PackingRules.FirstOrDefaultAsync(r => r.Id == rule.Id, ct);
        if (existing is null)
        {
            db.PackingRules.Add(rule);
        }
        else
        {
            existing.Tag = rule.Tag;
            existing.ItemName = rule.ItemName;
            existing.Category = rule.Category;
            existing.BaseQuantity = rule.BaseQuantity;
            existing.PerDay = rule.PerDay;
            existing.IsEssential = rule.IsEssential;
        }
        await db.SaveChangesAsync(ct);
        return rule;
    }

    public async Task DeletePackingRuleAsync(Guid ruleId, CancellationToken ct = default)
    {
        await RequireAdminAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var existing = await db.PackingRules.FirstOrDefaultAsync(r => r.Id == ruleId, ct);
        if (existing is null) return;
        db.PackingRules.Remove(existing);
        await db.SaveChangesAsync(ct);
    }

    public async Task ReplaceAutoPackingItemsAsync(Guid tripId, IReadOnlyList<PackingItem> syncedItems, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await RequireTripAccessAsync(db, tripId, ct);
        var existing = await db.PackingItems.Where(p => p.TripId == tripId).ToListAsync(ct);

        var keepIds = syncedItems.Select(s => s.Id).ToHashSet();
        var toRemove = existing.Where(e => !keepIds.Contains(e.Id)).ToList();
        if (toRemove.Count > 0)
        {
            db.PackingItems.RemoveRange(toRemove);
        }

        foreach (var item in syncedItems)
        {
            var match = existing.FirstOrDefault(e => e.Id == item.Id);
            if (match is null)
            {
                item.TripId = tripId;
                db.PackingItems.Add(item);
            }
            else
            {
                match.ItemName = item.ItemName;
                match.Category = item.Category;
                match.Quantity = item.Quantity;
                match.IsEssential = item.IsEssential;
                match.IsAutoGenerated = item.IsAutoGenerated;
                match.SourceTags = item.SourceTags.ToList();
                match.TriggeredBySummary = item.TriggeredBySummary;
            }
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<PackingItem> SavePackingItemAsync(PackingItem item, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await RequireTripAccessAsync(db, item.TripId, ct);
        var existing = await db.PackingItems.FirstOrDefaultAsync(p => p.Id == item.Id, ct);
        if (existing is not null && existing.TripId != item.TripId)
            throw new UnauthorizedAccessException("A packing item cannot be moved between trips.");
        if (existing is null)
        {
            db.PackingItems.Add(item);
        }
        else
        {
            existing.ItemName = item.ItemName;
            existing.Category = item.Category;
            existing.Quantity = item.Quantity;
            existing.IsPacked = item.IsPacked;
            existing.IsEssential = item.IsEssential;
        }
        await db.SaveChangesAsync(ct);
        return item;
    }

    public async Task TogglePackingItemAsync(Guid itemId, bool isPacked, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var existing = await db.PackingItems.FirstOrDefaultAsync(p => p.Id == itemId, ct);
        if (existing is null) return;
        await RequireTripAccessAsync(db, existing.TripId, ct);
        existing.IsPacked = isPacked;
        await db.SaveChangesAsync(ct);
    }

    public async Task DeletePackingItemAsync(Guid itemId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var existing = await db.PackingItems.FirstOrDefaultAsync(p => p.Id == itemId, ct);
        if (existing is null) return;
        await RequireTripAccessAsync(db, existing.TripId, ct);
        db.PackingItems.Remove(existing);
        await db.SaveChangesAsync(ct);
    }

    public async Task<BookingReference> SaveBookingAsync(BookingReference booking, Guid? linkItineraryItemId = null, CancellationToken ct = default)
    {
        booking.CheckInOrEventTime = booking.CheckInOrEventTime?.ToUniversalTime();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await RequireTripAccessAsync(db, booking.TripId, ct);
        var existing = await db.BookingReferences.FirstOrDefaultAsync(b => b.Id == booking.Id, ct);
        if (existing is not null && existing.TripId != booking.TripId)
            throw new UnauthorizedAccessException("A booking cannot be moved between trips.");
        if (existing is null)
        {
            db.BookingReferences.Add(booking);
        }
        else
        {
            existing.Title = booking.Title;
            existing.BookingType = booking.BookingType;
            existing.Provider = booking.Provider;
            existing.ConfirmationCode = booking.ConfirmationCode;
            existing.Status = booking.Status;
            existing.CheckInOrEventTime = booking.CheckInOrEventTime;
            existing.TerminalGateOrSeat = booking.TerminalGateOrSeat;
            existing.ContactInfo = booking.ContactInfo;
            existing.BookingUrl = booking.BookingUrl;
            existing.Notes = booking.Notes;
        }

        if (linkItineraryItemId.HasValue)
        {
            var itinerary = await db.ItineraryItems.FirstOrDefaultAsync(i => i.Id == linkItineraryItemId.Value, ct);
            if (itinerary is not null)
            {
                var itineraryTripId = await db.TripDays.Where(d => d.Id == itinerary.TripDayId).Select(d => d.TripId).FirstAsync(ct);
                if (itineraryTripId != booking.TripId)
                    throw new InvalidOperationException("The booking and itinerary item must belong to the same trip.");
                itinerary.BookingReferenceId = booking.Id;
                itinerary.RequiresBooking = true;
            }
        }

        await db.SaveChangesAsync(ct);
        return booking;
    }

    public async Task DeleteBookingAsync(Guid bookingId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var existing = await db.BookingReferences.FirstOrDefaultAsync(b => b.Id == bookingId, ct);
        if (existing is null) return;
        await RequireTripAccessAsync(db, existing.TripId, ct);
        db.BookingReferences.Remove(existing);
        await db.SaveChangesAsync(ct);
    }

    private async Task<CurrentUserInfo> GetCurrentUserAsync()
    {
        var state = await authStateProvider.GetAuthenticationStateAsync();
        return AuthClaimsHelper.Extract(state.User);
    }

    private async Task RequireAdminAsync()
    {
        var currentUser = await GetCurrentUserAsync();
        if (!currentUser.IsAuthenticated || !currentUser.IsAdmin)
            throw new UnauthorizedAccessException("Administrator access is required.");
    }

    private async Task RequireTripAccessAsync(RoamLedgerDbContext db, Guid tripId, CancellationToken ct)
    {
        var currentUser = await GetCurrentUserAsync();
        var ownerUserId = await db.Trips
            .Where(t => t.Id == tripId)
            .Select(t => (Guid?)t.OwnerUserId)
            .FirstOrDefaultAsync(ct);
        if (!currentUser.IsAuthenticated || !ownerUserId.HasValue
            || (!currentUser.IsAdmin && ownerUserId.Value != currentUser.UserId))
            throw new UnauthorizedAccessException("You do not have access to this trip.");
    }
}
