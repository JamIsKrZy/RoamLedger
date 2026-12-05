namespace RoamLedger.Infrastructure.Options;

public static class DatabaseProviders
{
    public const string LocalPostgres = "LocalPostgres";
    public const string Supabase = "Supabase";
}

public class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// Supported values: "LocalPostgres" (Docker Compose) or "Supabase" (Managed PostgreSQL).
    /// </summary>
    public string Provider { get; set; } = DatabaseProviders.LocalPostgres;

    /// <summary>
    /// Runs EF Core migrations automatically on startup when true.
    /// </summary>
    public bool AutoMigrate { get; set; } = true;

    /// <summary>
    /// Seeds sample packing matrix rules and a demo trip when the database is empty.
    /// </summary>
    public bool SeedDemoData { get; set; } = true;

    /// <summary>
    /// Set true when connecting via Supabase Supavisor Transaction Pooler (port 6543).
    /// </summary>
    public bool UseTransactionPooler { get; set; } = false;

    /// <summary>
    /// Optional Supabase project URL (for future Supabase Auth / Storage / REST integration).
    /// </summary>
    public string? SupabaseUrl { get; set; }
}
