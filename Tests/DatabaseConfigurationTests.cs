using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using RoamLedger.Infrastructure;
using RoamLedger.Infrastructure.Persistence;
using Xunit;

namespace RoamLedger.Tests;

public class DatabaseConfigurationTests
{
    [Fact]
    public async Task DatabaseUrlEnvironmentValue_IsConvertedFromPostgresUri()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DATABASE_URL"] = "postgresql://roam%40ledger:p%40ss%3Aword@db.example.com:5433/roam%20ledger?sslmode=Require"
            })
            .Build();
        var connection = await ResolveConnectionStringAsync(configuration);

        Assert.Equal("db.example.com", connection.Host);
        Assert.Equal(5433, connection.Port);
        Assert.Equal("roam ledger", connection.Database);
        Assert.Equal("roam@ledger", connection.Username);
        Assert.Equal("p@ss:word", connection.Password);
        Assert.Equal(SslMode.Require, connection.SslMode);
    }

    [Fact]
    public async Task ConnectionStringsDoubleUnderscoreEnvironmentVariable_IsMapped()
    {
        const string prefix = "ROAMLEDGER_TEST_";
        const string variable = prefix + "ConnectionStrings__DefaultConnection";
        var originalValue = Environment.GetEnvironmentVariable(variable);
        Environment.SetEnvironmentVariable(variable,
            "Host=env-db.example.com;Port=5434;Database=envdb;Username=envuser;Password=envpass");

        try
        {
            var configuration = new ConfigurationBuilder()
                .AddEnvironmentVariables(prefix)
                .AddInMemoryCollection(new Dictionary<string, string?> { ["DATABASE_URL"] = "" })
                .Build();
            var connection = await ResolveConnectionStringAsync(configuration);

            Assert.Equal("env-db.example.com", connection.Host);
            Assert.Equal(5434, connection.Port);
            Assert.Equal("envdb", connection.Database);
            Assert.Equal("envuser", connection.Username);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, originalValue);
        }
    }

    private static async Task<NpgsqlConnectionStringBuilder> ResolveConnectionStringAsync(
        IConfiguration configuration)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddRoamLedgerInfrastructure(configuration);

        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IDbContextFactory<RoamLedgerDbContext>>();
        await using var context = await factory.CreateDbContextAsync();
        return new NpgsqlConnectionStringBuilder(context.Database.GetDbConnection().ConnectionString);
    }
}
