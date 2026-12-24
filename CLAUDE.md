# CLAUDE.md

Guidance for Claude Code when working in this repository.

## Project Overview

**Chiya** is a social cataloguing/review app for restaurants and food places — pitched as "Letterboxd for food." Users log visits, rate and review places, build shareable lists, follow other users, and discover new spots through their social graph rather than generic aggregate star ratings. Launch market is Kathmandu, Nepal, with local place coverage (long-tail spots under-indexed on Google) as a deliberate growth wedge.

Full product spec: `restaurant-app-project-spec.md`
Backend/DB spec (**current, authoritative for the data model**): `restaurant-app-backend-spec.md`
Backend/DB spec (superseded by the above — kept for the original §4 endpoint sketch, not the schema): `backend_specs.artifact.md`

Read all before making architectural decisions — this file is a summary and pointer, not a replacement.

**Stack note**: `restaurant-app-backend-spec.md` §1 names a Node.js/Express/TypeScript stack. That is stale/inherited boilerplate from whatever template produced that doc — this repo's backend is, and stays, ASP.NET Core (C#), per the Tech Stack section below. Only the doc's *data model* (§2–§10) is authoritative; disregard its §1 stack line and any Node/Express-specific phrasing elsewhere in it.

## Current State

`Chiya.sln` → `src/Chiya.Api` (ASP.NET Core Web API, controller-based, .NET 10). The full REST surface documented in `api-reference.md` is implemented (`Controllers/`) and verified against a live Postgres+PostGIS instance: Auth, Users, Places, Feed, Lists, Reviews, Comments, Likes, Social, Tags, Reports.

- **Auth**: real JWT bearer auth is wired up (`Program.cs` — `AddAuthentication().AddJwtBearer(...)`), backed by ASP.NET Core Identity (`ChiyaDbContext : IdentityUserContext<ApplicationUser, Guid>`, `Models/Identity/`) for credentials/external-login, kept separate from the minimal domain `User` row per the Domain Model section below. Google Sign-In is implemented for real (`Services/GoogleIdentityVerifier.cs`, `Google.Apis.Auth`). **Apple Sign-In is not implemented** — `POST /auth/login/apple` deliberately returns `501 Not Implemented`, not a fake success. Refresh tokens are hashed, rotated, and reuse-detected (`Services/AuthService.cs`).
- **Places broker**: `GET /places/search` / `GET /places/{id}` are **local-DB-only** this pass — no live Google Places HTTP calls are made yet. `Services/IGooglePlacesClient.cs` + `GooglePlacesClient.cs` is a real (compiles, not stubbed) seam for that live enrichment, wired via DI, just not yet called by any controller. No OSM import script exists yet.
- **Business logic**: denormalized counters (follow/like/comment counts, place rating) go through `Services/ICounterService.cs`; place-submission dedup (name similarity + `ST_DWithin` geo pre-filter) and confirmation auto-promotion go through `Services/IPlaceSubmissionService.cs`.
- **Dev-only test login**: `POST /v1/dev/login` (`Controllers/DevController.cs`, hidden from Swagger, guarded to `IWebHostEnvironment.IsDevelopment()`) mints a real token pair for a find-or-created user, bypassing external identity verification — the only practical way to exercise the authenticated surface without a provisioned Google OAuth client.
- Local dev Postgres note: if a native/other Postgres is already bound to `127.0.0.1:5432` on your machine, `localhost:5432` will resolve to *that* one instead of the Docker container from `RUNNING.md` even though `docker ps` shows the container's port mapping — remap the container to a free host port (e.g. `-p 5433:5432`) and point `ConnectionStrings:ChiyaDb` at it via `dotnet user-secrets` rather than fighting over 5432.

Next step per the build order below: the Places API broker's live Google enrichment (wiring `IGooglePlacesClient` into `PlacesController`), then the OSM skeleton import.

## Tech Stack

- **Backend**: ASP.NET Core Web API (C#) — the sole backend service. Acts as a broker between the Android client and external Places APIs; the client never calls Google directly.
- **Data access**: EF Core + `Npgsql.EntityFrameworkCore.PostgreSQL`, with the `NetTopologySuite` plugin for PostGIS geometry columns (maps `GEOMETRY(Point, 4326)` to `Point`, translates `ST_DWithin` via LINQ).
- **Database**: PostgreSQL with the **PostGIS** extension. Mandatory — radius search ("places near me") depends on it.
- **Auth**: ASP.NET Core Identity + OAuth (Google/Apple sign-in).
- **Image storage**: S3-compatible object storage for user-uploaded photos.
- **Mobile client**: Android, Kotlin + Jetpack Compose (separate repo — not part of this one).
- **Maps rendering**: Google Maps SDK on the client, used only when displaying Google-sourced place data (attribution requirement — see Legal Constraints below).

## Domain Model (summary)

See `restaurant-app-backend-spec.md` §4 for the authoritative schema, and its §2 for the "no unbounded reference arrays" rule that shapes every model below (relationships are their own join tables — `Follow`, `Like`, `Comment` — except a few explicitly-bounded, single-owner arrays like `FoodList.PlaceIds` and `PlaceSubmission.Confirmations`). Core entities (`Models/`):
- **User** — deliberately minimal: `Username`, `FullName`, `ProfilePicture`, plus denormalized `FollowerCount`/`FollowingCount`. No email/auth fields — those belong to ASP.NET Core Identity, kept separate from this profile row.
- **Place** — hybrid-sourced (`Google` / `Osm` / `UserSubmitted`). `Id` is always an internal `Guid`; `ExternalId` holds the provider's `place_id` (null for user-submitted). Only `Id`/`ExternalId`/`Geom` are persisted for Google-sourced rows — see caching rule below. `Status` (`Pending`/`Verified`/`Rejected`) replaces the old boolean `is_verified`; `AggregateRating`/`TotalReviews` are denormalized counters.
- **Review** — a user's logged visit: `Rating`, `Date`, `ReviewMessage` (empty = a bare "visit" log, not a written review — no separate Visit table), `RecommendedItems`, `IsARevisit`, `SharePublicly`, plus denormalized `TotalLikes`/`TotalComments`. Tagged via the `ReviewTag` join table against the shared `Tag` vocabulary.
- **Comment** — a comment on a review; its own table so `Review` never holds an unbounded comment array.
- **Tag** — shared, backend-curated vocabulary (`Dietary`/`Ambiance`/`Occasion`/`Cuisine`) used by both `ReviewTag` and `PlaceCuisineTag`. Seeded at launch, not user-generated.
- **FoodList** — maps to the spec's `List` entity (renamed in C# to avoid colliding with `System.Collections.Generic.List<T>`). `PlaceIds` is an embedded ordered `uuid[]` array — the one deliberate exception to the join-table rule (bounded, single-owner).
- **Follow** / **Like** — social graph and engagement. `Like` is a single polymorphic table (`TargetType` + `TargetId` spanning Review/Comment/List/Place) instead of per-entity like tables; `TargetId` is validated against `TargetType` at the application layer, not by an FK.
- **PlaceSubmission** — verification workflow for user-submitted places: `Confirmations` (embedded array of confirming user IDs) drives auto-promotion of `Place.Status` to `Verified` past a threshold, or a moderator resolves it directly via `ReviewedBy`.
- **Report** — moderation flagging for review/comment/place/user, required before public launch given UGC defamation/liability exposure.

## Non-Obvious Constraints (load-bearing — do not casually change)

These come from Google Places API's Terms of Service and directly shape the data layer. Getting them wrong is a legal/liability issue, not just a style choice.

1. **Google-sourced place data caching rule**: only `Place.Id`/`ExternalId` may be stored indefinitely. `Geom` (lat/lng) may be cached for **at most 30 consecutive days**, then must be deleted or refreshed. Everything else (name, address, photos, hours, ratings) must be fetched live at display time — never persisted. This is why `Place.CoordinatesCachedAt` exists and why the backend must own all Places API calls (never expose the API key to the client).
2. **Attribution**: Google logo + attribution required anywhere Places-sourced data is shown; if shown on a map, it must be a Google Map — never combine Google-sourced place data with a non-Google map renderer.
3. **Hybrid sourcing model**: OSM (Overpass API) provides the fully-storable place skeleton; Google Places API is enrichment-only, called on-demand; users can submit places missing from both, entering as `Place.Status = Pending` until moderator review or N independent confirmations (`PlaceSubmission`). Preserve this three-tier model — don't collapse it into "just call Google" as a shortcut.
4. **Dedup on user submissions**: match new user-submitted places against existing entries (API-sourced and previously user-submitted) by name + geo-proximity before insert, to avoid fragmenting reviews across duplicate place records. This is a known failure mode for review apps at scale — build it in from the start, not as a later patch.
5. **UGC/ownership checks**: sanitize review/comment text server-side; only the owning user may edit/delete their own reviews, comments, and lists.
6. **No unbounded reference arrays**: never add a growing array of references to other same-complexity rows on a model (e.g. a user's list of every follower). Use a join table instead. The two sanctioned exceptions — `FoodList.PlaceIds`, `PlaceSubmission.Confirmations` — are both single-owner and realistically bounded in size; don't add a third without re-checking it meets that bar.

## Build Order

Per `restaurant-app-project-spec.md` §13, roughly in order: DB schema → Places API broker → OSM skeleton import → Android place search/log-a-visit flow → user-submitted place + dedup flow → social layer (follow/feed/likes) → lists → profile polish → ads monetization. This repo's scope is primarily the first two-to-three steps.
