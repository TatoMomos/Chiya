# Chiya API Reference

Target design for the Chiya backend's public REST surface, written for the (future) Android
frontend. **Status: design reference, not yet implemented** — the solution currently has EF Core
models and a `DbContext` (`src/Chiya.Api/Models/`, `src/Chiya.Api/Data/ChiyaDbContext.cs`) but no
controllers. Endpoints below are derived directly from those models plus
`backend_specs.artifact.md` and `restaurant-app-project-spec.md` §4/§9. Treat this as the contract
to build against, not a description of running code.

A few endpoints (comments, list-follow/list-like) describe features mentioned in the product spec
that don't have a backing table yet — those are marked **[Planned]** and listed separately at the
bottom so the frontend doesn't build against something the backend can't yet serve.

---

## 1. Conventions

- **Base URL**: `https://api.chiya.app/v1` (placeholder — not provisioned yet).
- **Auth**: `Authorization: Bearer <jwt>` on every endpoint except `POST /auth/login/*`. Tokens are
  issued by the backend after it verifies a Google/Apple OAuth token (ASP.NET Core Identity handles
  the external login exchange; the client never talks to Google/Apple's user-info endpoints
  directly for this).
- **Content type**: `application/json` both ways.
- **IDs**: `UUID` strings for Users, Reviews, FoodLists, Follows, Likes. `Places.id` is a **string**
  — either a Google `place_id` or an internal UUID for OSM/user-submitted places. Never assume
  Place IDs are UUID-shaped.
- **Timestamps**: ISO-8601 UTC, e.g. `"2026-08-02T16:00:00Z"`.
- **Pagination**:
  - Feed and diary endpoints use cursor pagination: `?cursor=<opaque>&limit=20`, response includes
    `"nextCursor": "<opaque>" | null`.
  - Search/list endpoints use offset pagination: `?page=1&pageSize=20`, response includes
    `"total"`, `"page"`, `"pageSize"`.
- **Errors** — a single envelope shape on every non-2xx response:
  ```json
  {
    "error": "VALIDATION_ERROR",
    "message": "rating must be between 0.0 and 5.0",
    "details": { "field": "rating" }
  }
  ```
  Common `error` codes: `UNAUTHORIZED`, `FORBIDDEN` (not the resource owner), `NOT_FOUND`,
  `VALIDATION_ERROR`, `CONFLICT` (e.g. duplicate follow), `UPSTREAM_ERROR` (Google Places API
  failure).
- **Ownership**: any `PUT`/`DELETE` on a Review or FoodList checks the caller's user ID against
  the resource owner server-side and returns `403 FORBIDDEN` on mismatch — the client should not
  rely on hiding the edit/delete UI as the actual control.

### Google Places attribution — read before building any Place-displaying screen

Per Google's Places API terms (see `CLAUDE.md` Non-Obvious Constraints §1–2):
- Only `id` (place_id) and `geom` may ever be persisted server-side; `geom` is deleted/refreshed
  after 30 days if not re-synced.
- `name`, `photos`, `hours`, `googleRating` etc. for `source: "GOOGLE"` places are fetched live on
  every request that returns them — expect higher latency and occasional `UPSTREAM_ERROR` on these
  fields specifically.
- Every response containing Google-sourced place data includes an `attribution` object (see
  §4.2). The client **must** render the Google attribution mark wherever that data is shown, and
  if the place is shown on a map, it must be rendered on a Google Map — never composited onto a
  non-Google map renderer.
- `source: "OSM"` and `source: "USER_SUBMITTED"` places have no such restriction — all fields are
  freely stored and returned.

---

## 2. Auth

### `POST /auth/login/google`
Exchange a Google ID token (obtained client-side via Google Sign-In) for a Chiya session.

**Request**
```json
{ "idToken": "eyJhbGciOi..." }
```

**Response `200`**
```json
{
  "accessToken": "eyJhbGciOi...",
  "refreshToken": "8f14e45f...",
  "expiresIn": 3600,
  "user": { "id": "uuid", "email": "user@example.com", "name": "Anushilan", "isNewUser": false }
}
```

### `POST /auth/login/apple`
Same shape as above, with `{ "identityToken": "..." }`.

### `POST /auth/refresh`
**Request**: `{ "refreshToken": "8f14e45f..." }`
**Response `200`**: same shape as login (new `accessToken`/`refreshToken` pair).

### `POST /auth/logout`
Revokes the current refresh token. **Response `204`**.

---

## 3. Users / Profile

Maps to `Models/User.cs`.

### `GET /users/me`
Current authenticated user's full profile.

**Response `200`**
```json
{
  "id": "uuid",
  "email": "user@example.com",
  "name": "Anushilan",
  "avatarUrl": "https://...",
  "bio": "Foodie from Kathmandu",
  "createdAt": "2026-01-10T09:00:00Z",
  "stats": {
    "followersCount": 240,
    "followingCount": 180,
    "visitedCount": 45,
    "avgRatingGiven": 4.1
  }
}
```

### `GET /users/{userId}`
Public profile view of another user. Same shape as above minus `email`.

### `PUT /users/me`
Update own profile. Only the owning user may call this (implicit — scoped to the bearer token).

**Request** (all fields optional)
```json
{ "name": "Anushilan G.", "bio": "Updated bio", "avatarUrl": "https://..." }
```
**Response `200`**: updated profile, same shape as `GET /users/me`.

### `GET /users/{userId}/reviews`
A user's review diary, reverse-chronological. `?cursor=&limit=`.

**Response `200`**
```json
{
  "reviews": [ /* Review objects, §7 */ ],
  "nextCursor": "opaque-cursor-string"
}
```
If the caller is not the owner, private (`isPublic: false`) reviews are excluded.

### `GET /users/{userId}/lists`
A user's food lists. `?page=&pageSize=`.

**Response `200`**
```json
{ "lists": [ /* FoodList summary objects, §6 */ ], "total": 8, "page": 1, "pageSize": 20 }
```

---

## 4. Places

Maps to `Models/Place.cs`. `source` is one of `GOOGLE`, `OSM`, `USER_SUBMITTED`.

### 4.1 `GET /places/search`
Text + optional geo search. Backend checks local DB (OSM/verified/user-submitted rows) first, then
proxies to Google Places API for additional results, merges, and dedupes by name+proximity before
returning.

**Query params**
| Param | Type | Required | Notes |
|---|---|---|---|
| `q` | string | yes | Free-text query (name, cuisine) |
| `lat`, `lng` | float | no | Biases/filters results to a location |
| `radius` | int (meters) | no | Default 3000, used only with `lat`/`lng` |
| `priceRange` | int 1-4 | no | |
| `tags` | comma-separated string | no | Matches against review tags aggregated on the place |
| `friendsOnly` | bool | no | Restrict to places rated by users the caller follows |
| `page`, `pageSize` | int | no | Default `1`, `20` |

**Response `200`**
```json
{
  "places": [
    {
      "id": "ChIJN1t_tDeuEmsRUsoyG83frY4",
      "name": "Roadhouse Cafe",
      "category": "Cafe",
      "location": { "lat": 27.7172, "lng": 85.3240 },
      "priceRange": 2,
      "source": "GOOGLE",
      "isVerified": true,
      "aggregateRating": 4.3,
      "reviewCount": 118,
      "attribution": { "requiredMark": "Powered by Google", "logoUrl": "https://..." }
    }
  ],
  "total": 34,
  "page": 1,
  "pageSize": 20
}
```
`attribution` is present only for entries where `source == "GOOGLE"`; omit the key entirely for
`OSM`/`USER_SUBMITTED` results — do not send `null`, so the client can treat its presence as the
"show attribution" signal.

### 4.2 `GET /places/{placeId}`
Full place detail. For `GOOGLE`-sourced places, `name`/`photos`/`hours`/`googleRating` are fetched
live on every call (not read from the DB) — see the attribution note in §1.

**Response `200`**
```json
{
  "id": "ChIJN1t_tDeuEmsRUsoyG83frY4",
  "name": "Roadhouse Cafe",
  "category": "Cafe",
  "location": { "lat": 27.7172, "lng": 85.3240 },
  "priceRange": 2,
  "source": "GOOGLE",
  "isVerified": true,
  "photos": ["https://...", "https://..."],
  "hours": { "monday": "10:00-22:00", "...": "..." },
  "googleRating": 4.4,
  "aggregateRating": 4.3,
  "reviewCount": 118,
  "friendsWhoVisited": [
    { "userId": "uuid", "name": "Prasanna", "avatarUrl": "https://..." }
  ],
  "listsFeaturingCount": 12,
  "attribution": { "requiredMark": "Powered by Google", "logoUrl": "https://..." }
}
```
For `OSM`/`USER_SUBMITTED` places, `photos` come from user-uploaded review photos (object storage),
`hours`/`googleRating` are omitted, and `attribution` is omitted.

### `GET /places/{placeId}/reviews`
Paginated reviews for a place. Same shape as `GET /users/{userId}/reviews`.

### `GET /places/{placeId}/lists`
Lists that include this place. `?page=&pageSize=`.

**Response `200`**: `{ "lists": [ /* FoodList summary */ ], "total": ..., "page": ..., "pageSize": ... }`

### 4.3 `POST /places` — user-submitted place
Creates a place with `source: "USER_SUBMITTED"`, `isVerified: false`. Server runs the
name+geo-proximity dedup check (§ CLAUDE.md constraint 4) before insert; if a likely duplicate is
found it does **not** insert and instead returns the candidate match for client-side confirmation.

**Request**
```json
{
  "name": "Momo Corner",
  "category": "Street Stall",
  "location": { "lat": 27.7000, "lng": 85.3200 },
  "priceRange": 1
}
```

**Response `201`**
```json
{
  "id": "generated-uuid",
  "name": "Momo Corner",
  "category": "Street Stall",
  "location": { "lat": 27.7000, "lng": 85.3200 },
  "priceRange": 1,
  "source": "USER_SUBMITTED",
  "isVerified": false
}
```

**Response `409 CONFLICT`** (likely duplicate found)
```json
{
  "error": "CONFLICT",
  "message": "A similar place already exists nearby",
  "details": {
    "candidate": { "id": "existing-id", "name": "Momo Corner Thamel", "distanceMeters": 42 }
  }
}
```

---

## 5. Feed

### `GET /feed`
Paginated reviews from users the caller follows, reverse-chronological. `?cursor=&limit=`.

**Response `200`**
```json
{
  "reviews": [ /* Review objects, §7 */ ],
  "nextCursor": "opaque-cursor-string"
}
```

---

## 6. Lists

Maps to `Models/FoodList.cs` + `Models/ListPlace.cs`.

### `POST /lists`
**Request**
```json
{ "name": "Best momo in Kathmandu", "description": "Ongoing hunt for the best momo spot", "coverUrl": "https://..." }
```
**Response `201`**: FoodList detail (see below).

### `GET /lists/{listId}`
**Response `200`**
```json
{
  "id": "uuid",
  "userId": "uuid",
  "userName": "Anushilan",
  "name": "Best momo in Kathmandu",
  "description": "Ongoing hunt for the best momo spot",
  "coverUrl": "https://...",
  "placeCount": 6,
  "places": [
    {
      "placeId": "ChIJ...",
      "name": "Roadhouse Cafe",
      "photoUrl": "https://...",
      "addedAt": "2026-05-01T12:00:00Z"
    }
  ]
}
```
"FoodList summary" objects referenced elsewhere in this doc (§3, §4) are the same shape without the
`places` array.

### `PUT /lists/{listId}`
Owner-only. **Request**: any of `name`, `description`, `coverUrl`. **Response `200`**: updated
FoodList detail.

### `DELETE /lists/{listId}`
Owner-only. **Response `204`**.

### `PUT /lists/{listId}/places/{placeId}`
Add a place to a list (idempotent — re-adding an existing place is a no-op `200`, not an error).
Owner-only. **Response `200`**: `{ "listId": "uuid", "placeId": "...", "addedAt": "..." }`.

### `DELETE /lists/{listId}/places/{placeId}`
Remove a place from a list. Owner-only. **Response `204`**.

---

## 7. Reviews

Maps to `Models/Review.cs`. Rating is `numeric(2,1)`, 0.0–5.0.

**Review object** (returned by feed, place-reviews, user-reviews endpoints):
```json
{
  "id": "uuid",
  "userId": "uuid",
  "userName": "Anushilan",
  "userAvatarUrl": "https://...",
  "placeId": "ChIJN1t_tDeuEmsRUsoyG83frY4",
  "placeName": "Roadhouse Cafe",
  "rating": 4.5,
  "comment": "Best pizza in town!",
  "photos": ["https://...", "https://..."],
  "tags": ["Italian", "Pizza"],
  "isPublic": true,
  "likesCount": 12,
  "isLikedByMe": true,
  "createdAt": "2026-08-02T16:00:00Z"
}
```

### `POST /reviews`
**Request**
```json
{
  "placeId": "ChIJN1t_tDeuEmsRUsoyG83frY4",
  "rating": 4.5,
  "comment": "Best pizza in town!",
  "photos": ["https://..."],
  "tags": ["Italian", "Pizza"],
  "isPublic": true
}
```
Server sanitizes `comment` before storage (see CLAUDE.md constraint 5). **Response `201`**: Review
object.

### `GET /reviews/{reviewId}`
**Response `200`**: Review object. `404` if private and caller isn't the owner.

### `PUT /reviews/{reviewId}`
Owner-only. Same request fields as `POST /reviews`, all optional. **Response `200`**: updated
Review object.

### `DELETE /reviews/{reviewId}`
Owner-only. **Response `204`**.

### `POST /reviews/{reviewId}/like`
Maps to `Models/Like.cs`. Idempotent. **Response `200`**: `{ "reviewId": "uuid", "likesCount": 13, "isLikedByMe": true }`.

### `DELETE /reviews/{reviewId}/like`
**Response `200`**: `{ "reviewId": "uuid", "likesCount": 12, "isLikedByMe": false }`.

---

## 8. Social

Maps to `Models/Follow.cs`.

### `POST /social/follow/{userId}`
Idempotent. **Response `200`**: `{ "followerId": "uuid", "followedId": "uuid", "isFollowing": true }`.

### `DELETE /social/follow/{userId}`
**Response `200`**: `{ "followerId": "uuid", "followedId": "uuid", "isFollowing": false }`.

### `GET /users/{userId}/followers`
`?page=&pageSize=`. **Response `200`**: `{ "users": [ { "id", "name", "avatarUrl", "isFollowedByMe" } ], "total", "page", "pageSize" }`.

### `GET /users/{userId}/following`
Same shape as `/followers`.

---

## 9. [Planned] Not yet backed by a database table

These appear in the product spec (`restaurant-app-project-spec.md` §4.4, §4.3) and in the sample
Review JSON in `backend_specs.artifact.md` §3 (`commentsCount`), but there is no `Comments` or
`List_Follows`/`List_Likes` table in the current schema (`backend_specs.artifact.md` §2,
`ChiyaDbContext.cs`). Don't build frontend screens against these until a schema + migration exists.

- **Comments on reviews** — `POST /reviews/{reviewId}/comments`, `GET /reviews/{reviewId}/comments`.
  The Review object's `commentsCount` field should be treated as reserved/always-`0` until this
  lands.
- **List follow/like** — `POST /lists/{listId}/follow`, `POST /lists/{listId}/like` (spec: "Lists
  are followable/likeable, similar to Letterboxd lists").
