# Chiya

[![CI](https://github.com/TatoMomos/Chiya/actions/workflows/ci.yml/badge.svg)](https://github.com/TatoMomos/Chiya/actions/workflows/ci.yml)

**Backend API for a restaurant review app: "Letterboxd for food".** Users log the places they eat at, rate and review them, build lists, and discover new spots through people they follow. Designed for Kathmandu first, where many good places are missing from the big map services.

Built with ASP.NET Core and PostgreSQL/PostGIS. This is a personal project and a work in progress.

## Features

- **Reviews and visits:** ratings, tags, recommended items, revisits, and a public or followers-only setting for each review
- **Place search:** by name, category, price, tags, distance, or "visited by people I follow"
- **User-submitted places:** possible duplicates are caught by comparing names and distance, and a new place is verified once enough other users confirm it
- **Social:** follow users, a feed of their reviews, comments and likes
- **Lists:** public or private collections of places
- **Accounts:** Google Sign-In with short-lived JWT access tokens and rotating refresh tokens
- **Reports:** users can flag reviews, comments, places and users

## Tech stack

C# · .NET 10 · ASP.NET Core Web API · EF Core · PostgreSQL 16 + PostGIS · ASP.NET Core Identity · JWT · OpenAPI / Swagger

## Engineering notes

- **Geospatial queries:** distance search uses PostGIS `ST_DWithin`, with a GiST index on place locations.
- **Stable paging:** the feed, reviews and comments use cursors instead of page numbers, so new posts don't cause repeated or skipped items while scrolling.
- **Refresh tokens:** stored only as hashes and replaced on every use. If an old token is used again, all of that user's sessions are revoked.
- **Privacy:** reading, commenting on and liking a review all follow the same visibility rule. Hidden content returns `404`, so its existence isn't revealed.
- **Consistent errors:** every error has the same JSON shape, with a machine-readable code.
- **Google Places terms:** the data model separates what may be stored permanently from what may only be cached for a limited time.

## Project structure

```
src/Chiya.Api/
├── Controllers/   REST endpoints
├── Services/      auth, counters, place submissions, visibility checks
├── Models/        database entities
├── Data/          EF Core context and migrations
├── Dtos/          request and response types
├── Pagination/    cursor and page-number paging
└── Middleware/    error handling
tests/Chiya.Api.Tests/   integration and unit tests
```

## Running locally

**Requirements:** .NET 10 SDK, Docker, and the EF Core CLI (`dotnet tool install --global dotnet-ef`).

```bash
docker run -d --name chiya-postgres \
  -e POSTGRES_USER=chiya -e POSTGRES_PASSWORD=changeme -e POSTGRES_DB=chiya \
  -p 5432:5432 postgis/postgis:16-3.4

cd src/Chiya.Api
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48 | tr -d '\n')"
dotnet ef database update
dotnet run --launch-profile http
```

Then open Swagger at <http://localhost:5258/swagger>.

To try it without a Google account, get a token from the development-only login (disabled outside the Development environment), then paste the `accessToken` into Swagger's **Authorize** box:

```bash
curl -X POST http://localhost:5258/v1/dev/login \
  -H "Content-Type: application/json" -d '{"username":"alice"}'
```

## Tests

```bash
dotnet test
```

The integration tests send real HTTP requests to the API and use a real PostGIS database, which Testcontainers starts and removes automatically. Docker must be running. GitHub Actions runs the same tests on every push and pull request.

More detail: [RUNNING.md](RUNNING.md) for setup and troubleshooting, [api-reference.md](api-reference.md) for the full API.

## Status and next steps

The endpoints in the API reference are in place, except Apple Sign-In, which returns `501`. Still to do:

- [ ] Starter tags and places (the database starts empty)
- [ ] Live place details from Google Places (the client is written but not connected yet)
- [ ] OpenStreetMap import for Kathmandu
- [ ] Safe counters under heavy simultaneous use
- [ ] Store review and comment text as typed and leave HTML encoding to clients (it is currently encoded when saved)
- [ ] Android client
