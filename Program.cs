using ApexCharts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using RoamLedger.Application.Interfaces;
using RoamLedger.Components;
using RoamLedger.Domain.Enums;
using RoamLedger.Infrastructure;
using RoamLedger.Infrastructure.Auth;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/access-denied";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    });

builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddHttpContextAccessor();

builder.Services.AddApexCharts();
builder.Services.AddRoamLedgerInfrastructure(builder.Configuration);

var app = builder.Build();

await app.Services.InitializeRoamLedgerDatabaseAsync(app.Logger);

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// Cookie Auth HTTP endpoints (used by Login & Register forms)
app.MapPost("/auth/login", async (
    HttpContext http,
    [FromForm] string email,
    [FromForm] string password,
    [FromForm] string? returnUrl,
    IUserAuthRepository authRepo,
    IDatabaseInitializer dbInit) =>
{
    await dbInit.EnsureInitializedAsync();
    var user = await authRepo.ValidateCredentialsAsync(email ?? "", password ?? "");
    if (user is null)
    {
        return Results.Redirect("/login?error=Invalid+email+or+password.");
    }

    var principal = AuthClaimsHelper.CreatePrincipal(user);
    await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

    var safeReturn = !string.IsNullOrWhiteSpace(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//")
        ? returnUrl
        : "/";
    return Results.Redirect(safeReturn);
}).DisableAntiforgery().AllowAnonymous();

app.MapPost("/auth/register", async (
    HttpContext http,
    [FromForm] string displayName,
    [FromForm] string email,
    [FromForm] string password,
    IUserAuthRepository authRepo,
    IDatabaseInitializer dbInit) =>
{
    await dbInit.EnsureInitializedAsync();
    var (succeeded, error, user) = await authRepo.RegisterUserAsync(email ?? "", displayName ?? "", password ?? "", UserRole.User);
    if (!succeeded || user is null)
    {
        var encoded = Uri.EscapeDataString(error ?? "Registration failed.");
        return Results.Redirect($"/register?error={encoded}");
    }

    var principal = AuthClaimsHelper.CreatePrincipal(user);
    await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
    return Results.Redirect("/?welcome=1");
}).DisableAntiforgery().AllowAnonymous();

app.MapPost("/auth/logout", async (HttpContext http) =>
{
    await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/login");
}).DisableAntiforgery().RequireAuthorization();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
