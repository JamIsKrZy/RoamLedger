using RoamLedger.Domain.Entities;

namespace RoamLedger.Application.Interfaces;

public interface ITripWorkspaceRepository
{
    Task<List<Trip>> GetTripsForUserAsync(Guid ownerUserId, CancellationToken ct = default);
    Task<List<Trip>> GetAllTripsAdminAsync(CancellationToken ct = default);
    Task<Trip?> GetTripFullAsync(Guid tripId, Guid requestingUserId, bool isAdmin = false, CancellationToken ct = default);
    Task<Trip> CreateTripAsync(Trip trip, CancellationToken ct = default);
    Task<Trip> CreateSampleTripForUserAsync(Guid ownerUserId, CancellationToken ct = default);
    Task UpdateTripAsync(Trip trip, Guid requestingUserId, bool isAdmin = false, CancellationToken ct = default);
    Task DeleteTripAsync(Guid tripId, Guid requestingUserId, bool isAdmin = false, CancellationToken ct = default);

    Task<TripDay> AddOrUpdateDayAsync(TripDay day, CancellationToken ct = default);
    Task<ItineraryItem> SaveItineraryItemAsync(ItineraryItem item, CancellationToken ct = default);
    Task DeleteItineraryItemAsync(Guid itemId, CancellationToken ct = default);

    Task SaveBudgetCategoryPlansAsync(Guid tripId, IEnumerable<BudgetCategoryPlan> plans, CancellationToken ct = default);
    Task<ExpenseItem> SaveExpenseAsync(ExpenseItem expense, CancellationToken ct = default);
    Task DeleteExpenseAsync(Guid expenseId, CancellationToken ct = default);

    Task<List<PackingRule>> GetPackingRulesAsync(CancellationToken ct = default);
    Task<PackingRule> SavePackingRuleAsync(PackingRule rule, CancellationToken ct = default);
    Task DeletePackingRuleAsync(Guid ruleId, CancellationToken ct = default);

    Task ReplaceAutoPackingItemsAsync(Guid tripId, IReadOnlyList<PackingItem> syncedItems, CancellationToken ct = default);
    Task<PackingItem> SavePackingItemAsync(PackingItem item, CancellationToken ct = default);
    Task TogglePackingItemAsync(Guid itemId, bool isPacked, CancellationToken ct = default);
    Task DeletePackingItemAsync(Guid itemId, CancellationToken ct = default);

    Task<BookingReference> SaveBookingAsync(BookingReference booking, Guid? linkItineraryItemId = null, CancellationToken ct = default);
    Task DeleteBookingAsync(Guid bookingId, CancellationToken ct = default);
}
