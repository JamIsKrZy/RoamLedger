# RoamLedger — Startup Guide

RoamLedger is a **.NET 10 Blazor Web App** using **Tailwind CSS v4**, **Blazor-ApexCharts**, and **PostgreSQL** (via Docker Compose locally, wired through Dependency Injection for easy migration to **Supabase**).

---

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (`10.0`+)
- [Docker](https://docs.docker.com/get-docker/) & Docker Compose (`docker compose`)
- [Node.js 20+](https://nodejs.org/) *(only needed if you edit `Styles/app.css` or Tailwind classes; precompiled CSS is already included at `wwwroot/css/app.css`)*

---

## 1. Start the Local Stack (Docker Compose)

From the repository root (`RoamLedger/`):

```bash
cp .env.example .env
docker compose up -d
```

> **Linux permission note:** If `docker compose` reports `permission denied while trying to connect to the docker API`, either run with `sudo docker compose up -d` or add your user to the `docker` group (`sudo usermod -aG docker $USER` and re-login).

Compose builds and starts the web app and PostgreSQL. Open the app at `http://localhost:8080` (or the host port set by `APP_PORT`). Verify both services are running:

```bash
docker compose ps
```

*(Optional)* Start **Adminer** (web-based DB browser at `http://localhost:8081`):

```bash
docker compose --profile tools up -d
```

Adminer login details (matching `.env.example` / `appsettings.json`):
- **System:** `PostgreSQL`
- **Server:** `postgres`
- **Username:** `roamledger`
- **Password:** `roamledger_dev`
- **Database:** `roamledger`

---

## 2. Run the Application from the Host (Optional)

Use this instead of the Compose `web` service when developing the app directly. Keep the Compose PostgreSQL service running:

```bash
dotnet run
```

By default (`appsettings.json`), `Database.AutoMigrate` and `Database.SeedDemoData` are `true`, so on first launch against a running PostgreSQL container RoamLedger automatically:
1. Creates/migrates the PostgreSQL schema, including user accounts and user-owned trip data.
2. Seeds the global **Activity-Driven Auto-Packing Matrix** rules plus demo accounts and a sample trip (*"Tokyo & Hakone Autumn Expedition"*) that demonstrates a post-flight **10-minute tight gap warning**, auto-generated packing list, budget variance charts, and confirmation vault.

### Sign-in and accounts

The local demo database is seeded with:

- **Admin:** `admin@roamledger.local` / `Admin123!`
- **Traveler:** `traveler@roamledger.local` / `Travel123!`

Use **Create account** to register a separate account; trips created while signed in belong only to that account. The admin role can be managed from **Admin**. The first sign-in also opens a short in-app tour, and the full guide is always available from the top bar.

These seeded passwords are for local development only. Before deploying, disable `Database:SeedDemoData` and use a production database and secret configuration.

Open the URL printed by `dotnet run` (typically `http://localhost:5214` or `https://localhost:7050`).

---

## 3. Working with Tailwind CSS (Optional for UI Development)

The compiled stylesheet is already checked in at `wwwroot/css/app.css`. If you modify Razor markup or `Styles/app.css`, rebuild or watch Tailwind CSS:

```bash
npm install
npm run build:css
# or watch continuously during development:
npm run watch:css
```

---

## 4. Generating & Applying EF Core Migrations Manually

If you install `dotnet-ef` (`dotnet tool install --global dotnet-ef`), you can manage schema migrations explicitly:

```bash
# Create a new migration after editing Domain entities
dotnet ef migrations add YourMigrationName

# Apply migrations to the configured database
dotnet ef database update
```

---

## 5. Troubleshooting

- **App starts with "PostgreSQL Database Unavailable":** Ensure `docker compose up -d` succeeded and port `5432` is listening (`localhost:5432`), then click **Retry Connection** in the browser.
- **Port 5432 already in use:** Change `POSTGRES_PORT=5433` in `.env` and update `Port=5433` in `appsettings.json` (`ConnectionStrings:DefaultConnection`).
- **Reset demo data:** Run `docker compose down -v && docker compose up -d`, then restart `dotnet run`.

## 6. Deploying with Docker on Render

The repository includes a multi-stage `Dockerfile` for the .NET 10 app. In Render, create a **Web Service**, connect this repository, and select **Docker** as the runtime. Render will build the image from the repository root. The container listens on `0.0.0.0:$PORT` (falling back to `8080` for local runs), so no fixed Render port needs to be configured.

Render's PostgreSQL integration provides `DATABASE_URL` as a PostgreSQL URL; the app converts it to an Npgsql connection string and prioritizes it over `ConnectionStrings__DefaultConnection`. Alternatively, set the following variables in the Render service:

- `DATABASE_URL`: PostgreSQL URL, for example `postgresql://<user>:<password>@<host>:5432/<database>?sslmode=require`.
- `ConnectionStrings__DefaultConnection`: alternatively, an Npgsql connection string such as `Host=<host>;Port=5432;Database=<database>;Username=<user>;Password=<password>;SSL Mode=Require`.
- `Database__SeedDemoData`: `false` for production.

To build and smoke-test the image locally:

```bash
docker build -t roamledger .
docker run --rm -e PORT=8080 -p 8080:8080 roamledger
curl -i http://localhost:8080/
```

The app can start while PostgreSQL is unavailable, but database-backed features need a reachable database configured before deployment.
