using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using RoamLedger.Domain.Entities;

namespace RoamLedger.Infrastructure.Auth;

public record CurrentUserInfo(
    bool IsAuthenticated,
    Guid UserId,
    string Email,
    string DisplayName,
    bool IsAdmin
);

public static class AuthClaimsHelper
{
    public static ClaimsPrincipal CreatePrincipal(AppUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Role, user.Role.ToString())
        };

        var identity = new ClaimsIdentity(claims, "RoamLedgerCookie");
        return new ClaimsPrincipal(identity);
    }

    public static async Task<CurrentUserInfo> GetCurrentUserAsync(AuthenticationStateProvider authStateProvider)
    {
        var state = await authStateProvider.GetAuthenticationStateAsync();
        return Extract(state.User);
    }

    public static CurrentUserInfo Extract(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true)
        {
            return new CurrentUserInfo(false, Guid.Empty, "", "", false);
        }

        var idClaim = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        Guid.TryParse(idClaim, out var userId);
        var email = principal.FindFirstValue(ClaimTypes.Email) ?? "";
        var name = principal.FindFirstValue(ClaimTypes.Name) ?? email;
        var isAdmin = principal.IsInRole("Admin");

        return new CurrentUserInfo(userId != Guid.Empty, userId, email, name, isAdmin);
    }
}
