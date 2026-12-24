# Running the Chiya Backend

Two paths below: **A** if this machine has never run a .NET project or Postgres before, **B** if that's already sorted and you just want the server up. If you're not sure which applies, run `dotnet --version` and `psql --version` — if both print a version, skip to B.

---

## A. First-time machine setup

### 1. Install the .NET SDK

This project targets **.NET 10**.

```bash
brew install --cask dotnet-sdk
dotnet --version   # should print 10.x
```

(No Homebrew / other OS: grab the installer from https://dotnet.microsoft.com/download/dotnet/10.0.)

### 2. Get PostgreSQL + PostGIS running

PostGIS is mandatory — the `Places.geom` column and radius search depend on it. Two options; Docker is the least fuss since PostGIS isn't a stock Homebrew formula.

**Option 1 — Docker (recommended):**
```bash
docker run -d \
  --name chiya-postgres \
  -e POSTGRES_USER=chiya \
  -e POSTGRES_PASSWORD=changeme \
  -e POSTGRES_DB=chiya \
  -p 5432:5432 \
  postgis/postgis:16-3.4
```
This image ships with the PostGIS extension already installed — nothing further to enable.

**Option 2 — native Homebrew install:**
```bash
brew install postgresql@16 postgis
brew services start postgresql@16
createuser chiya --pwprompt   # set password to match appsettings, e.g. "changeme"
createdb chiya --owner=chiya
psql chiya -c "CREATE EXTENSION postgis;"
```

### 3. Point the app at your database

`src/Chiya.Api/appsettings.json` already has a matching placeholder connection string:
```
Host=localhost;Port=5432;Database=chiya;Username=chiya;Password=changeme
```
If you used different credentials above, either match them or override locally (don't commit real credentials):
```bash
cd src/Chiya.Api
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:ChiyaDb" "Host=localhost;Port=5432;Database=chiya;Username=chiya;Password=<yours>"
```

Then set a JWT signing key. The API can't issue or check tokens without one, and it is deliberately not in `appsettings.json`:
```bash
cd src/Chiya.Api
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48 | tr -d '\n')"
```

### 4. Install the EF Core CLI tool (needed for migrations)

```bash
dotnet tool install --global dotnet-ef
export PATH="$PATH:$HOME/.dotnet/tools"   # add this line to ~/.zshrc too, so it persists
```

### 5. Restore, build, apply the schema

```bash
cd /path/to/ChiyaDB
dotnet restore
dotnet build
cd src/Chiya.Api
dotnet ef database update
```
The last command applies the existing `InitialCreate` migration, creating all tables (Users, Places, Reviews, FoodLists, ListPlaces, Follows, Likes) against your Postgres instance.

### 6. Run it

```bash
dotnet run --launch-profile http
```
Continue at **B.4** below to verify it's actually serving.

---

## B. Everyday run (already set up)

### 1. Make sure Postgres is up
```bash
# Docker:
docker start chiya-postgres

# native Homebrew:
brew services start postgresql@16
```

### 2. Apply any new migrations (only needed if the schema changed since you last ran)
```bash
cd src/Chiya.Api
dotnet ef database update
```

### 3. Run the API

From the CLI:
```bash
cd src/Chiya.Api
dotnet run --launch-profile http          # http://localhost:5258
# or, for hot-reload while editing:
dotnet watch run --launch-profile http
```

From Rider: open `Chiya.sln`, pick the **http** (or **https**) launch profile next to the run button, hit Run/Debug.

### 4. Verify it's alive
```bash
curl http://localhost:5258/openapi/v1.json
```
A `200 OK` with an OpenAPI JSON body (empty `paths` until controllers exist) means the app booted correctly.

Or open the interactive Swagger UI in a browser: http://localhost:5258/swagger — same document, rendered
with a "Try it out" console per endpoint. Both are Development-only (gated alongside `MapOpenApi` in
`Program.cs`); neither is exposed in Production.

---

## Troubleshooting

- **`Address already in use` on port 5258/7140** — a previous `dotnet run` is still bound to the port. Find and stop it: `lsof -nP -iTCP:5258 -sTCP:LISTEN` then `kill <PID>`.
- **EF Core can't connect to Postgres** — confirm the container/service is actually running (`docker ps` / `brew services list`) and that the connection string's host/port/credentials match.
- **`dotnet ef` command not found** — the global tool installs to `~/.dotnet/tools`, which needs to be on `PATH` (step A.4).
