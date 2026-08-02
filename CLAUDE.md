# CLAUDE.md

Guidance for Claude Code when working in this repository.

## Project Overview

**Chiya** is a social cataloguing/review app for restaurants and food places — pitched as "Letterboxd for food." Users log visits, rate and review places, build shareable lists, follow other users, and discover new spots through their social graph rather than generic aggregate star ratings. Launch market is Kathmandu, Nepal, with local place coverage (long-tail spots under-indexed on Google) as a deliberate growth wedge.

Full product spec: `restaurant-app-project-spec.md`
Backend/DB spec: `backend_specs.artifact.md`

Read both before making architectural decisions — this file is a summary and pointer, not a replacement.

## Current State

The solution is scaffolded but unimplemented: `Chiya.sln` → `src/Chiya.Api` (ASP.NET Core Web API, controller-based, .NET 10). `Data/ChiyaDbContext.cs` maps all entities from `backend_specs.artifact.md` §2 (`Models/`), and an initial EF Core migration (`Data/Migrations/`) has been generated and verified to build — it has **not** been applied to any database yet (no Postgres instance is configured). No controllers, no Places API broker, no auth wiring, and no OSM import script exist yet. Next step per the build order below: stand up a local Postgres+PostGIS instance, apply the migration, then build the Places API broker.

## Tech Stack

- **Backend**: ASP.NET Core Web API (C#) — the sole backend service. Acts as a broker between the Android client and external Places APIs; the client never calls Google directly.
- **Data access**: EF Core + `Npgsql.EntityFrameworkCore.PostgreSQL`, with the `NetTopologySuite` plugin for PostGIS geometry columns (maps `GEOMETRY(Point, 4326)` to `Point`, translates `ST_DWithin` via LINQ).
- **Database**: PostgreSQL with the **PostGIS** extension. Mandatory — radius search ("places near me") depends on it.
- **Auth**: ASP.NET Core Identity + OAuth (Google/Apple sign-in).
- **Image storage**: S3-compatible object storage for user-uploaded photos.
- **Mobile client**: Android, Kotlin + Jetpack Compose (separate repo — not part of this one).
- **Maps rendering**: Google Maps SDK on the client, used only when displaying Google-sourced place data (attribution requirement — see Legal Constraints below).

## Domain Model (summary)

See `backend_specs.artifact.md` §2 for the authoritative schema. Core entities:
- **Users** — profile, auth identity.
- **Places** — hybrid-sourced (`GOOGLE` / `OSM` / `USER_SUBMITTED`), keyed by `place_id` (Google's ID or an internal UUID for OSM/user-submitted). Only `place_id` + short-lived lat/lng are persisted for Google-sourced data — see caching rule below.
- **Reviews** — a user's logged visit: rating, comment, tags, public/private.
- **Food_Lists** / **List_Places** — user-curated collections of places.
- **Follows** / **Likes** — social graph, composite-key join tables.

## Non-Obvious Constraints (load-bearing — do not casually change)

These come from Google Places API's Terms of Service and directly shape the data layer. Getting them wrong is a legal/liability issue, not just a style choice.

1. **Google-sourced place data caching rule**: only `place_id` may be stored indefinitely. Latitude/longitude may be cached for **at most 30 consecutive days**, then must be deleted or refreshed. Everything else (name, address, photos, hours, ratings) must be fetched live at display time — never persisted. This is why `Places.last_sync` exists and why the backend must own all Places API calls (never expose the API key to the client).
2. **Attribution**: Google logo + attribution required anywhere Places-sourced data is shown; if shown on a map, it must be a Google Map — never combine Google-sourced place data with a non-Google map renderer.
3. **Hybrid sourcing model**: OSM (Overpass API) provides the fully-storable place skeleton; Google Places API is enrichment-only, called on-demand; users can submit places missing from both, entering as `is_verified = false` until moderator review or N independent confirmations. Preserve this three-tier model — don't collapse it into "just call Google" as a shortcut.
4. **Dedup on user submissions**: match new user-submitted places against existing entries by name + geo-proximity before insert, to avoid fragmenting reviews across duplicate place records. This is a known failure mode for review apps at scale — build it in from the start, not as a later patch.
5. **UGC/ownership checks**: sanitize review text server-side; only the owning user may edit/delete their own reviews and lists.

## Build Order

Per `restaurant-app-project-spec.md` §13, roughly in order: DB schema → Places API broker → OSM skeleton import → Android place search/log-a-visit flow → user-submitted place + dedup flow → social layer (follow/feed/likes) → lists → profile polish → ads monetization. This repo's scope is primarily the first two-to-three steps.
