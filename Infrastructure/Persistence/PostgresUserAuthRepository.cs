using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using RoamLedger.Application.Interfaces;
using RoamLedger.Domain.Entities;
using RoamLedger.Domain.Enums;
using RoamLedger.Infrastructure.Auth;

namespace RoamLedger.Infrastructure.Persistence;

public class PostgresUserAuthRepository(
    IDbContextFactory<RoamLedgerDbContext> dbFactory,
    IPasswordHasher<AppUser> passwordHasher,
    AuthenticationStateProvider authStateProvider) : IUserAuthRepository
{
    public async Task<AppUser?> GetByIdAsync(Guid userId, CancellationToken ct = default)
    {
        var currentUser = await GetCurrentUserAsync();
        if (!currentUser.IsAuthenticated || currentUser.UserId != userId) return null;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
    }

    public async Task<AppUser?> ValidateCredentialsAsync(string email, string password, CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == normalized, ct);
        if (user is null) return null;

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded
            ? user
            : null;
    }

    public async Task<(bool Succeeded, string? Error, AppUser? User)> RegisterUserAsync(
        string email,
        string displayName,
        string password,
        UserRole role = UserRole.User,
        CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalized) || !normalized.Contains('@'))
        {
            return (false, "Please enter a valid email address.", null);
        }
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return (false, "Display name is required.", null);
        }
        if (displayName.Trim().Length > 120 || normalized.Length > 200)
        {
            return (false, "Name must be at most 120 characters and email at most 200 characters.", null);
        }
        if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
        {
            return (false, "Password must be at least 6 characters.", null);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await db.Users.AnyAsync(u => u.Email == normalized, ct))
        {
            return (false, "An account with that email already exists.", null);
        }

        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = normalized,
            DisplayName = displayName.Trim(),
            Role = UserRole.User,
            HasCompletedTutorial = false,
            CreatedAt = DateTimeOffset.UtcNow
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return (true, null, user);
    }

    public async Task MarkTutorialCompletedAsync(Guid userId, CancellationToken ct = default)
    {
        var currentUser = await GetCurrentUserAsync();
        if (!currentUser.IsAuthenticated || currentUser.UserId != userId)
            throw new UnauthorizedAccessException("You can only update your own tutorial status.");
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null || user.HasCompletedTutorial) return;

        user.HasCompletedTutorial = true;
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<AdminUserSummary>> GetAllUsersAdminAsync(CancellationToken ct = default)
    {
        await RequireAdminAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Users
            .AsNoTracking()
            .OrderBy(u => u.CreatedAt)
            .Select(u => new AdminUserSummary(
                u.Id,
                u.Email,
                u.DisplayName,
                u.Role,
                u.HasCompletedTutorial,
                u.Trips.Count,
                u.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task UpdateUserRoleAsync(Guid userId, UserRole role, CancellationToken ct = default)
    {
        await RequireAdminAsync();
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role));
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return;

        if (user.Role == UserRole.Admin && role != UserRole.Admin
            && await db.Users.CountAsync(u => u.Role == UserRole.Admin, ct) <= 1)
            throw new InvalidOperationException("The last administrator cannot be demoted.");
        user.Role = role;
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteUserAsync(Guid userId, CancellationToken ct = default)
    {
        var currentUser = await RequireAdminAsync();
        if (currentUser.UserId == userId)
            throw new InvalidOperationException("You cannot delete the account you are currently using.");
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return;

        if (user.Role == UserRole.Admin
            && await db.Users.CountAsync(u => u.Role == UserRole.Admin, ct) <= 1)
            throw new InvalidOperationException("The last administrator cannot be deleted.");
        db.Users.Remove(user);
        await db.SaveChangesAsync(ct);
    }

    private async Task<CurrentUserInfo> GetCurrentUserAsync()
    {
        var state = await authStateProvider.GetAuthenticationStateAsync();
        return AuthClaimsHelper.Extract(state.User);
    }

    private async Task<CurrentUserInfo> RequireAdminAsync()
    {
        var currentUser = await GetCurrentUserAsync();
        if (!currentUser.IsAuthenticated || !currentUser.IsAdmin)
            throw new UnauthorizedAccessException("Administrator access is required.");
        return currentUser;
    }
}
