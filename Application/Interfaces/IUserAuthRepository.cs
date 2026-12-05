using RoamLedger.Domain.Entities;
using RoamLedger.Domain.Enums;

namespace RoamLedger.Application.Interfaces;

public record AdminUserSummary(
    Guid Id,
    string Email,
    string DisplayName,
    UserRole Role,
    bool HasCompletedTutorial,
    int TripCount,
    DateTimeOffset CreatedAt
);

public interface IUserAuthRepository
{
    Task<AppUser?> GetByIdAsync(Guid userId, CancellationToken ct = default);
    Task<AppUser?> ValidateCredentialsAsync(string email, string password, CancellationToken ct = default);
    Task<(bool Succeeded, string? Error, AppUser? User)> RegisterUserAsync(
        string email,
        string displayName,
        string password,
        UserRole role = UserRole.User,
        CancellationToken ct = default);
    Task MarkTutorialCompletedAsync(Guid userId, CancellationToken ct = default);
    Task<List<AdminUserSummary>> GetAllUsersAdminAsync(CancellationToken ct = default);
    Task UpdateUserRoleAsync(Guid userId, UserRole role, CancellationToken ct = default);
    Task DeleteUserAsync(Guid userId, CancellationToken ct = default);
}
