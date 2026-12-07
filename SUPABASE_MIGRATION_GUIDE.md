# RoamLedger — Supabase Migration Guide

RoamLedger's persistence layer is abstracted behind Dependency Injection so moving from **local Docker PostgreSQL** to **Supabase** requires **zero changes to UI components or business logic**.

---

## Architecture Overview (How DI Enables Migration)

1. **Application Interface (`Application/Interfaces/ITripWorkspaceRepository.cs`)**  
   All Blazor pages and domain services depend solely on `ITripWorkspaceRepository`, never directly on EF Core or `Npgsql`.
2. **Configuration & Provider Switching (`Infrastructure/Options/DatabaseOptions.cs` + `Infrastructure/DependencyInjection.cs`)**  
   `AddRoamLedgerInfrastructure(configuration)` reads `Database:Provider` (`"LocalPostgres"` or `"Supabase"`):
   - Selects `ConnectionStrings:DefaultConnection` or `ConnectionStrings:SupabaseConnection` (or `DATABASE_URL` environment variable; PostgreSQL URI formats are converted to Npgsql connection strings).
   - Automatically enforces `SSL Mode=Require` for Supabase.
   - Configures Npgsql for **Supabase Supavisor Transaction Pooler** (`NoResetOnClose = true`, `MaxAutoPrepare = 0`) when `Database:UseTransactionPooler = true`.
3. **PostgreSQL-Native Schema (`Infrastructure/Persistence/RoamLedgerDbContext.cs`)**  
   All tables (`trips`, `trip_days`, `itinerary_items`, `budget_category_plans`, `expense_items`, `packing_rules`, `packing_items`, `booking_references`) use standard PostgreSQL snake_case naming compatible with Supabase's `public` schema and Table Editor.

---

## Option A: Direct Migration to Supabase Managed PostgreSQL (Recommended)

### Step 1: Create a Supabase Project & Gather Connection Strings

1. Go to [supabase.com](https://supabase.com) and create a new project.
2. Open **Project Settings → Database** (or click **Connect** in the top bar).
3. Copy **both** PostgreSQL connection details:
   - **Direct connection (port `5432`)** — used for running EF Core migrations (`dotnet ef database update`) or `pg_restore`.
   - **Transaction Pooler (port `6543`, host `aws-0-<region>.pooler.supabase.com`)** — ideal for runtime app connections in serverless/containerized hosting.

### Step 2: Configure `appsettings.json` or Environment Variables

Never commit real Supabase passwords to Git. Use `.NET User Secrets` or environment variables:

```bash
dotnet user-secrets init
dotnet user-secrets set "Database:Provider" "Supabase"
dotnet user-secrets set "Database:UseTransactionPooler" "true"
dotnet user-secrets set "ConnectionStrings:SupabaseConnection" "Host=aws-0-ap-southeast-1.pooler.supabase.com;Port=6543;Database=postgres;Username=postgres.YOUR_PROJECT_REF;Password=YOUR_DB_PASSWORD;SSL Mode=Require;Trust Server Certificate=true;No Reset On Close=true;Max Auto Prepare=0"
```

Or via environment variables:

```bash
export Database__Provider=Supabase
export Database__UseTransactionPooler=true
export ConnectionStrings__SupabaseConnection="Host=...;Port=6543;Database=postgres;Username=postgres.YOUR_PROJECT_REF;Password=YOUR_DB_PASSWORD;SSL Mode=Require;Trust Server Certificate=true;No Reset On Close=true;Max Auto Prepare=0"
```

> **Note:** The top bar in RoamLedger automatically detects `Database:Provider=Supabase` and updates the badge from `Local Docker PG` to `Supabase PG`.

### Step 3: Push Schema (and Optional Existing Local Data) to Supabase

#### Path 1 — Fresh Schema + Demo Seed
Set `Database:AutoMigrate = true` and `Database:SeedDemoData = true`, temporarily point `SupabaseConnection` at the **Direct Connection (port `5432`)** (or run `dotnet ef database update` using the direct connection string), and launch:

```bash
dotnet run
```

#### Path 2 — Migrate Existing Local Docker Data (`pg_dump` → `psql` / `pg_restore`)
If you already created trips in your local Docker PostgreSQL container and want to move them to Supabase:

1. **Dump local schema & data** from the Docker container:
   ```bash
   docker exec roamledger-postgres pg_dump \
     -U roamledger -d roamledger \
     --no-owner --no-acl -Fp -f /tmp/roamledger_dump.sql
   docker cp roamledger-postgres:/tmp/roamledger_dump.sql ./roamledger_dump.sql
   ```
2. **Restore into Supabase** using your **Direct Connection** URI (port `5432`, found in Supabase Dashboard → Connect → Direct connection):
   ```bash
   psql "postgresql://postgres:YOUR_DB_PASSWORD@db.YOUR_PROJECT_REF.supabase.co:5432/postgres?sslmode=require" \
     -f ./roamledger_dump.sql
   ```
3. Set `Database:SeedDemoData` to `false` (since your data is already imported) and switch `ConnectionStrings:SupabaseConnection` back to **port `6543`** with `Database:UseTransactionPooler = true`.

---

## Option B: Swapping to the Supabase C# SDK (`supabase-csharp`) / PostgREST

Because every feature in RoamLedger talks strictly to `ITripWorkspaceRepository`, you can also replace EF Core entirely with the official `Supabase` C# client (e.g., if you add Supabase Auth + Row Level Security):

1. Install `Supabase` (`dotnet add package Supabase`).
2. Create `SupabaseApiTripWorkspaceRepository : ITripWorkspaceRepository` in `Infrastructure/Persistence/`.
3. In `Infrastructure/DependencyInjection.cs`, register it conditionally:
   ```csharp
   if (configuration.GetValue<bool>("Database:UseSupabaseRestApi"))
   {
       services.AddScoped<ITripWorkspaceRepository, SupabaseApiTripWorkspaceRepository>();
   }
   else
   {
       services.AddScoped<ITripWorkspaceRepository, PostgresTripWorkspaceRepository>();
   }
   ```
4. If enabling **Supabase Row Level Security (RLS)** for multi-user accounts, add a `user_id uuid references auth.users(id)` column to `trips` and add RLS policies scoping `trip_days`, `itinerary_items`, `budget_category_plans`, `expense_items`, `packing_items`, and `booking_references` via `trip_id`.

---

## Verification Checklist After Switching to Supabase

- [ ] Top navigation badge shows **Supabase PG**.
- [ ] Opening `/` loads trips and displays the **Trip Readiness Score** gauge.
- [ ] Creating/editing an itinerary item persists across page refreshes and updates **Supabase Dashboard → Table Editor → `itinerary_items`**.
- [ ] Syncing **Auto-Packing** persists rows in **`packing_items`**.
- [ ] Logging an expense or booking reference appears in **`expense_items`** / **`booking_references`**.
