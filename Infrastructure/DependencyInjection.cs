using System.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using RoamLedger.Application.Interfaces;
using RoamLedger.Application.Services;
using RoamLedger.Domain.Entities;
using RoamLedger.Infrastructure.Options;
using RoamLedger.Infrastructure.Persistence;

namespace RoamLedger.Infrastructure;

public interface IDatabaseInitializer
{
    Task EnsureInitializedAsync(CancellationToken ct = default);
}

internal sealed class DatabaseInitializer(
    IDbContextFactory<RoamLedgerDbContext> factory,
    IOptions<DatabaseOptions> options,
    AutoPackingEngine packingEngine,
    IPasswordHasher<AppUser> passwordHasher,
    ILogger<DatabaseInitializer> logger) : IDatabaseInitializer
{
    private volatile bool _initialized;

    public async Task EnsureInitializedAsync(CancellationToken ct = default)
    {
        if (_initialized) return;

        await using var db = await factory.CreateDbContextAsync(ct);

        if (options.Value.AutoMigrate)
        {
            var pendingMigrations = await db.Database.GetPendingMigrationsAsync(ct);
            if (pendingMigrations.Any())
            {
                logger.LogInformation("Applying {Count} EF Core migration(s) for provider {Provider}...",
                    pendingMigrations.Count(), options.Value.Provider);
                await db.Database.MigrateAsync(ct);
            }
            else if (!(await db.Database.GetAppliedMigrationsAsync(ct)).Any())
            {
                await UpgradePreAuthSchemaIfNeededAsync(db, ct);
                await db.Database.EnsureCreatedAsync(ct);
            }
        }

        if (options.Value.SeedDemoData)
        {
            await DatabaseSeeder.SeedAsync(db, packingEngine, passwordHasher, ct);
            await EnsureOwnerForeignKeyIfMissingAsync(db, ct);
        }

        _initialized = true;
        logger.LogInformation("RoamLedger database initialized successfully using provider '{Provider}'.",
            options.Value.Provider);
    }

    private static async Task UpgradePreAuthSchemaIfNeededAsync(RoamLedgerDbContext db, CancellationToken ct)
    {
        // Allows seamless upgrade if an earlier local Docker Postgres database existed before `users` was added.
        const string sql = """
            DO $$
            BEGIN
                IF to_regclass('public.trips') IS NOT NULL AND to_regclass('public.users') IS NULL THEN
                    CREATE TABLE users (
                        "Id" uuid NOT NULL PRIMARY KEY,
                        "Email" character varying(200) NOT NULL,
                        "DisplayName" character varying(120) NOT NULL,
                        "PasswordHash" character varying(500) NOT NULL,
                        "Role" character varying(24) NOT NULL,
                        "HasCompletedTutorial" boolean NOT NULL DEFAULT false,
                        "CreatedAt" timestamp with time zone NOT NULL
                    );
                    CREATE UNIQUE INDEX "IX_users_Email" ON users ("Email");

                    ALTER TABLE trips ADD COLUMN IF NOT EXISTS "OwnerUserId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';
                    CREATE INDEX IF NOT EXISTS "IX_trips_OwnerUserId" ON trips ("OwnerUserId");
                END IF;
            END $$;
            """;

        await db.Database.ExecuteSqlRawAsync(sql, ct);
    }

    private static async Task EnsureOwnerForeignKeyIfMissingAsync(RoamLedgerDbContext db, CancellationToken ct)
    {
        const string fkSql = """
            DO $$
            BEGIN
                IF to_regclass('public.trips') IS NOT NULL AND to_regclass('public.users') IS NOT NULL THEN
                    IF NOT EXISTS (
                        SELECT 1 FROM pg_constraint WHERE conname = 'FK_trips_users_OwnerUserId'
                    ) AND NOT EXISTS (
                        SELECT 1 FROM trips WHERE "OwnerUserId" = '00000000-0000-0000-0000-000000000000'
                    ) THEN
                        ALTER TABLE trips
                        ADD CONSTRAINT "FK_trips_users_OwnerUserId"
                        FOREIGN KEY ("OwnerUserId") REFERENCES users ("Id") ON DELETE CASCADE;
                    END IF;
                END IF;
            END $$;
            """;

        await db.Database.ExecuteSqlRawAsync(fkSql, ct);
    }
}

public static class DependencyInjection
{
    public static IServiceCollection AddRoamLedgerInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        var dbOptions = configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions();

        var connectionString = ResolveConnectionString(configuration, dbOptions);

        services.AddDbContextFactory<RoamLedgerDbContext>(options =>
        {
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(RoamLedgerDbContext).Assembly.FullName);
                npgsql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorCodesToAdd: null);
            });
        });

        // Repository & Auth Services registered via Dependency Injection
        services.AddSingleton<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
        services.AddScoped<IUserAuthRepository, PostgresUserAuthRepository>();
        services.AddScoped<ITripWorkspaceRepository, PostgresTripWorkspaceRepository>();
        services.AddSingleton<IDatabaseInitializer, DatabaseInitializer>();
        services.AddSingleton<TimelineValidationService>();
        services.AddSingleton<AutoPackingEngine>();
        services.AddSingleton<BudgetAnalysisService>();
        services.AddSingleton<ReadinessScoreService>();

        return services;
    }

    public static async Task InitializeRoamLedgerDatabaseAsync(this IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
        var initializer = scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();

        try
        {
            await initializer.EnsureInitializedAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Could not connect/initialize database on startup (Provider: {Provider}). Ensure PostgreSQL Docker container is running (`docker compose up -d`).",
                options.Provider);
        }
    }

    private static string ResolveConnectionString(IConfiguration configuration, DatabaseOptions dbOptions)
    {
        var envUrl = configuration["DATABASE_URL"];
        if (!string.IsNullOrWhiteSpace(envUrl))
        {
            return ParseDatabaseUrl(envUrl);
        }

        string raw = string.Equals(dbOptions.Provider, DatabaseProviders.Supabase, StringComparison.OrdinalIgnoreCase)
            ? configuration.GetConnectionString("SupabaseConnection")
              ?? configuration.GetConnectionString("DefaultConnection")
              ?? throw new InvalidOperationException("Missing ConnectionStrings:SupabaseConnection or DefaultConnection.")
            : configuration.GetConnectionString("DefaultConnection")
              ?? "Host=localhost;Port=5432;Database=roamledger;Username=roamledger;Password=roamledger_dev";

        if (string.Equals(dbOptions.Provider, DatabaseProviders.Supabase, StringComparison.OrdinalIgnoreCase))
        {
            var builder = new NpgsqlConnectionStringBuilder(raw);
            if (builder.SslMode == SslMode.Prefer)
            {
                builder.SslMode = SslMode.Require;
            }
            if (dbOptions.UseTransactionPooler)
            {
                builder.NoResetOnClose = true;
                builder.MaxAutoPrepare = 0;
            }
            return builder.ConnectionString;
        }

        return raw;
    }

    private static string ParseDatabaseUrl(string value)
    {
        var isPostgresUrl =
            value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase);
        if (!isPostgresUrl)
        {
            return value;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Host))
        {
            throw new FormatException("DATABASE_URL must be a valid PostgreSQL connection URL.");
        }

        var userInfo = uri.UserInfo;
        var separator = userInfo.IndexOf(':');
        var database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/'));
        if (separator <= 0 || string.IsNullOrWhiteSpace(database))
        {
            throw new FormatException("DATABASE_URL must include a database name and username/password.");
        }

        var connectionString = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort ? 5432 : uri.Port,
            Database = database,
            Username = Uri.UnescapeDataString(userInfo[..separator]),
            Password = Uri.UnescapeDataString(userInfo[(separator + 1)..])
        };

        var query = HttpUtility.ParseQueryString(uri.Query);
        foreach (var key in query.AllKeys)
        {
            if (key is not null)
            {
                connectionString[key] = query[key] ?? string.Empty;
            }
        }

        return connectionString.ConnectionString;
    }
}
