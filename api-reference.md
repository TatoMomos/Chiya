# Chiya API Reference

Target design for the Chiya backend's public REST surface, written for the (future) Android
frontend. **Status: design reference, not yet implemented** — the solution currently has EF Core
models and a `DbContext` (`src/Chiya.Api/Models/`, `src/Chiya.Api/Data/ChiyaDbContext.cs`) but no
controllers. Endpoints below are derived from those models plus `restaurant-app-backend-spec.md`
(the authoritative data-model spec) and `restaurant-app-project-spec.md` §4/§9. Treat this as the
contract to build against, not a description of running code.

---

## 1. Conventions

- **Base URL**: `https://api.chiya.app/v1` (placeholder — not provisioned yet).
- **Auth**: `Authorization: Bearer <jwt>` on every endpoint except `POST /auth/login/*`. Tokens are
  issued by the backend after it verifies a Google/Apple OAuth token via ASP.NET Core Identity.
  The domain `User` row (`Models/User.cs`) deliberately carries no auth fields — only
  `username`/`fullName`/`profilePicture` — identity/email lives on the separate Identity user.
- **Content type**: `application/json` both ways.
- **IDs**: every entity (`User`, `Place`, `Review`, `Comment`, `Tag`, `FoodList`, `Follow`, `Like`,
  `PlaceSubmission`, `Report`) has an internal `UUID` primary key. `Place.id` is **always** this
  internal UUID — it is not the Google `place_id`. The provider's ID (Google `place_id` or an OSM
  reference) lives separately in `Place.externalId`, which is `null` for user-submitted places.
  Do not key client-side caches off `externalId`; use `id`.
- **Timestamps**: ISO-8601 UTC, e.g. `"2026-08-02T16:00:00Z"`. `Review.date` (the visit date) is a
  plain date, `"2026-08-02"`, distinct from `createdAt`.
- **Pagination**:
  - Feed, diary, and comment-thread endpoints use cursor pagination: `?cursor=<opaque>&limit=20`,
    response includes `"nextCursor": "<opaque>" | null`.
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
  `VALIDATION_ERROR`, `CONFLICT` (e.g. duplicate follow/like, likely-duplicate place submission),
  `UPSTREAM_ERROR` (Google Places API failure).
- **Ownership**: any `PUT`/`DELETE` on a Review, Comment, or FoodList checks the caller's user ID
  against the resource owner server-side and returns `403 FORBIDDEN` on mismatch.
- **Visibility**: any endpoint listing reviews for a general audience (feed, place detail) filters
  to `sharePublicly = true` unless the requester follows the author — enforced at the query layer.
  Commenting on or liking a review the caller can't see (or liking a private list they don't own)
  returns `404 NOT_FOUND`, the same as reading it.

### Google Places attribution — read before building any Place-displaying screen

Per `restaurant-app-backend-spec.md` §3 / `CLAUDE.md` Non-Obvious Constraints:
- Only `Place.id`, `externalId`, and `geom`(→ `location`) may ever be persisted server-side for
  `source: "Google"` places; `location` is deleted/refreshed after 30 days if not re-synced
  (`coordinatesCachedAt`).
- `name`, `address`, `photos`, `aggregateRating`-adjacent live fields (hours, Google's own rating)
  for Google-sourced places are fetched live on every request that returns them — expect higher
  latency and occasional `UPSTREAM_ERROR` on those fields specifically. The `Place` table has
  columns for `name`/`address`/`photos`, but for `source: "Google"` rows those columns are left
  unpopulated in the DB — never write Google response data into them "just to have it."
- Every response containing Google-sourced place data includes an `attribution` object (see §4.2).
  The client **must** render the Google attribution mark wherever that data is shown, and if the
  place is shown on a map, it must be a Google Map — never composited onto a non-Google renderer.
- `source: "Osm"` and `source: "UserSubmitted"` places have no such restriction — all fields are
  freely stored and returned, including `photos`.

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
  "user": { "id": "uuid", "username": "anushilan", "fullName": "Anushilan", "isNewUser": false }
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
**Response `200`**
```json
{
  "id": "uuid",
  "username": "anushilan",
  "fullName": "Anushilan",
  "profilePicture": "https://...",
  "stats": {
    "followerCount": 240,
    "followingCount": 180,
    "visitedCount": 45,
    "avgRatingGiven": 4.1
  }
}
```
`followerCount`/`followingCount` are the denormalized counters on `User`, kept in sync
transactionally on `Follow` insert/delete — not a live `COUNT()` per request.

### `GET /users/{userId}`
Public profile view of another user. Same shape as above, plus `"isFollowedByMe": true`.

### `PUT /users/me`
**Request** (all optional): `{ "fullName": "Anushilan G.", "profilePicture": "https://..." }`
**Response `200`**: updated profile, same shape as `GET /users/me`.

### `GET /users/{userId}/reviews`
Diary — reverse-chronological by `date`. `?cursor=&limit=`.
**Response `200`**: `{ "items": [ /* Review objects, §7 */ ], "nextCursor": "..." | null }`.
Private (`sharePublicly: false`) reviews are excluded unless the caller is the owner or follows them.

### `GET /users/{userId}/lists`
`?page=&pageSize=`. **Response `200`**: `{ "items": [ /* FoodList summary, §6 */ ], "total", "page", "pageSize" }`.

---

## 4. Places

Maps to `Models/Place.cs`. `source` is `Google` | `Osm` | `UserSubmitted`. `status` is
`Pending` | `Verified` | `Rejected` (replaces the old boolean `isVerified`).

### 4.1 `GET /places/search`
Text + optional geo search. Checks local DB (OSM/verified/user-submitted rows) first, proxies to
Google Places API for additional results, dedupes by name+proximity before returning.

**Query params**
| Param | Type | Required | Notes |
|---|---|---|---|
| `q` | string | yes | Free-text query (name, cuisine) |
| `lat`, `lng` | float | no | Biases/filters to a location |
| `radius` | int (meters) | no | Default 3000, used only with `lat`/`lng` |
| `category` | string | no | `restaurant`\|`cafe`\|`bar`\|`bakery`\|`streetStall`\|`foodTruck`\|`other` |
| `priceRange` | string | no | `budget`\|`moderate`\|`expensive`\|`luxury` ($/$$/$$$/$$$$) |
| `tags` | comma-separated tag IDs | no | Filters against `Tag`-vocabulary cuisine/review tags |
| `friendsOnly` | bool | no | Restrict to places rated by users the caller follows |
| `page`, `pageSize` | int | no | Default `1`, `20` |

**Response `200`**
```json
{
  "items": [
    {
      "id": "9c1f6e2a-....-....-....-............",
      "externalId": "ChIJN1t_tDeuEmsRUsoyG83frY4",
      "name": "Roadhouse Cafe",
      "category": "cafe",
      "location": { "lat": 27.7172, "lng": 85.3240 },
      "priceRange": "moderate",
      "source": "Google",
      "status": "verified",
      "aggregateRating": 4.3,
      "totalReviews": 118,
      "attribution": { "requiredMark": "Powered by Google", "logoUrl": "https://..." }
    }
  ],
  "total": 34,
  "page": 1,
  "pageSize": 20
}
```
`attribution` is present only when `source == "Google"`; omitted entirely (not `null`) for
`Osm`/`UserSubmitted` results.

### 4.2 `GET /places/{placeId}`
`placeId` is the internal `Place.id`, not `externalId`. For `source: "Google"` places,
`name`/`address`/`photos`/`hours` are fetched live on every call — see the attribution note in §1.

**Response `200`**
```json
{
  "id": "9c1f6e2a-....-....-....-............",
  "externalId": "ChIJN1t_tDeuEmsRUsoyG83frY4",
  "name": "Roadhouse Cafe",
  "category": "cafe",
  "location": { "lat": 27.7172, "lng": 85.3240 },
  "address": "Thamel, Kathmandu 44600, Nepal",
  "priceRange": "moderate",
  "source": "Google",
  "status": "verified",
  "photos": ["https://...", "https://..."],
  "hours": { "monday": "10:00-22:00", "...": "..." },
  "cuisineTags": [ { "id": "uuid", "label": "Italian" }, { "id": "uuid", "label": "Pizza" } ],
  "aggregateRating": 4.3,
  "totalReviews": 118,
  "friendsWhoVisited": [ { "userId": "uuid", "username": "prasanna", "profilePicture": "https://..." } ],
  "listsFeaturingCount": 12,
  "attribution": { "requiredMark": "Powered by Google", "logoUrl": "https://..." }
}
```
For `Osm`/`UserSubmitted` places, `photos` are backend-stored (object storage), `hours` is
omitted, and `attribution` is omitted.

### `GET /places/{placeId}/reviews`
Paginated reviews for a place. Same shape as `GET /users/{userId}/reviews`.

### `GET /places/{placeId}/lists`
Lists featuring this place (`place.id` present in `FoodList.placeIds`). `?page=&pageSize=`.

### 4.3 `POST /places` — user-submitted place
Creates a place with `source: "UserSubmitted"`, `status: "pending"`, and a corresponding
`PlaceSubmission` row (`submittedBy` = caller). Server runs the name+geo-proximity dedup check
before insert; on a likely duplicate it does **not** insert and returns the candidate instead.

**Request**
```json
{
  "name": "Momo Corner",
  "category": "streetStall",
  "location": { "lat": 27.7000, "lng": 85.3200 },
  "address": "New Road, Kathmandu",
  "priceRange": "budget"
}
```

**Response `201`**
```json
{
  "id": "generated-uuid",
  "name": "Momo Corner",
  "category": "streetStall",
  "location": { "lat": 27.7000, "lng": 85.3200 },
  "priceRange": "budget",
  "source": "UserSubmitted",
  "status": "pending",
  "submission": { "id": "submission-uuid", "confirmationsCount": 0 }
}
```

**Response `409 CONFLICT`**
```json
{
  "error": "CONFLICT",
  "message": "A similar place already exists nearby",
  "details": { "candidate": { "id": "existing-uuid", "name": "Momo Corner Thamel", "distanceMeters": 42 } }
}
```

### `POST /places/{placeId}/confirm`
Records an independent confirmation on a pending `PlaceSubmission` (`Confirmations` array).
Idempotent per user. The submitter can't confirm their own place (`403`). When `confirmations` reaches the backend-configured threshold, `Place.status`
and `PlaceSubmission.status` both flip to `verified` automatically.

**Response `200`**
```json
{ "placeId": "uuid", "confirmationsCount": 2, "status": "pending" }
```

---

## 5. Feed

### `GET /feed`
Paginated reviews from users the caller follows, reverse-chronological by `date`. `?cursor=&limit=`.
Not a stored table — a live query over `Follow` + `Review` (`restaurant-app-backend-spec.md` §5).

**Response `200`**: `{ "items": [ /* Review objects, §7 */ ], "nextCursor": "..." | null }`.

---

## 6. Lists

Maps to `Models/FoodList.cs` (the spec's `List` entity — renamed in the backend to avoid
colliding with `System.Collections.Generic.List<T>`). `placeIds` is an embedded ordered array,
not a join table — adding/removing a place rewrites the array server-side.

### `POST /lists`
**Request**
```json
{ "name": "Best momo in Kathmandu", "description": "Ongoing hunt for the best momo spot", "coverImage": "https://...", "isPublic": true }
```
**Response `201`**: FoodList detail (see below).

### `GET /lists/{listId}`
**Response `200`**
```json
{
  "id": "uuid",
  "createdBy": { "id": "uuid", "username": "anushilan" },
  "name": "Best momo in Kathmandu",
  "description": "Ongoing hunt for the best momo spot",
  "coverImage": "https://...",
  "isPublic": true,
  "totalLikes": 9,
  "places": [
    { "placeId": "uuid", "name": "Roadhouse Cafe", "photoUrl": "https://..." }
  ]
}
```
Places are returned in the stored array order. "FoodList summary" objects referenced elsewhere in
this doc (§3, §4) are the same shape without the `places` array, plus a `placeCount` integer.

### `PUT /lists/{listId}`
Owner-only. **Request**: any of `name`, `description`, `coverImage`, `isPublic`.
**Response `200`**: updated FoodList detail.

### `DELETE /lists/{listId}`
Owner-only. **Response `204`**.

### `PUT /lists/{listId}/places/{placeId}`
Appends a place to `placeIds` (idempotent — re-adding is a no-op `200`). Owner-only.
**Response `200`**: `{ "listId": "uuid", "placeIds": ["uuid", "uuid", "..."] }`.

### `DELETE /lists/{listId}/places/{placeId}`
Removes a place from `placeIds`. Owner-only. **Response `200`**: `{ "listId": "uuid", "placeIds": [...] }`.

---

## 7. Reviews

Maps to `Models/Review.cs`. `rating` is `numeric(2,1)`, 0.0–5.0. A "visit" (no write-up) is a
Review with `reviewMessage` empty/null — there is no separate Visit resource.

**Review object** (returned by feed, place-reviews, user-reviews endpoints):
```json
{
  "id": "uuid",
  "createdBy": { "id": "uuid", "username": "anushilan", "profilePicture": "https://..." },
  "place": { "id": "uuid", "name": "Roadhouse Cafe" },
  "rating": 4.5,
  "date": "2026-08-02",
  "isARevisit": false,
  "reviewMessage": "Best pizza in town!",
  "recommendedItems": "Margherita, garlic bread",
  "tags": [ { "id": "uuid", "label": "solo-friendly" } ],
  "sharePublicly": true,
  "totalLikes": 12,
  "totalComments": 3,
  "isLikedByMe": true,
  "createdAt": "2026-08-02T16:00:00Z"
}
```

### `POST /reviews`
**Request**
```json
{
  "placeId": "uuid",
  "rating": 4.5,
  "date": "2026-08-02",
  "isARevisit": false,
  "reviewMessage": "Best pizza in town!",
  "recommendedItems": "Margherita, garlic bread",
  "tagIds": ["uuid"],
  "sharePublicly": true
}
```
Server sanitizes `reviewMessage`/`recommendedItems` before storage. **Response `201`**: Review object.

### `GET /reviews/{reviewId}`
**Response `200`**: Review object. `404` if private and caller isn't the owner or a follower.

### `PUT /reviews/{reviewId}`
Owner-only. Same request fields as `POST /reviews`, all optional. **Response `200`**: updated Review object.

### `DELETE /reviews/{reviewId}`
Owner-only. **Response `204`**.

---

## 8. Comments

Maps to `Models/Comment.cs` — its own table so `Review` never holds an unbounded comment array.

### `GET /reviews/{reviewId}/comments`
`?cursor=&limit=`, ordered by `createdAt`.
**Response `200`**
```json
{
  "items": [
    {
      "id": "uuid",
      "reviewId": "uuid",
      "createdBy": { "id": "uuid", "username": "prasanna", "profilePicture": "https://..." },
      "text": "Agreed, the crust is incredible",
      "totalLikes": 2,
      "isLikedByMe": false,
      "createdAt": "2026-08-02T17:00:00Z"
    }
  ],
  "nextCursor": "..." | null
}
```

### `POST /reviews/{reviewId}/comments`
**Request**: `{ "text": "Agreed, the crust is incredible" }` (sanitized server-side).
**Response `201`**: Comment object; also increments `Review.totalComments`.

### `PUT /comments/{commentId}`
Owner-only. **Request**: `{ "text": "..." }`. **Response `200`**: updated Comment object.

### `DELETE /comments/{commentId}`
Owner-only. **Response `204`**; also decrements `Review.totalComments`.

---

## 9. Likes

Maps to `Models/Like.cs` — a single polymorphic table across every likeable entity
(`review`/`comment`/`list`/`place`), instead of a per-entity likes endpoint.

### `POST /likes`
Idempotent per `(userId, targetType, targetId)`.
**Request**: `{ "targetType": "review", "targetId": "uuid" }`
**Response `200`**: `{ "targetType": "review", "targetId": "uuid", "totalLikes": 13, "isLikedByMe": true }`
Also increments the denormalized counter on the target (`Review.totalLikes`, `Comment.totalLikes`,
or `FoodList.totalLikes`; `Place` has no counter field, so place likes surface only via a
`GET /likes?targetType=place` style query, not a displayed count).

### `DELETE /likes`
**Request** (query or body): `{ "targetType": "review", "targetId": "uuid" }`
**Response `200`**: same shape as `POST /likes` with `isLikedByMe: false` and the decremented count.

---

## 10. Social

Maps to `Models/Follow.cs`.

### `POST /social/follow/{userId}`
Idempotent. Increments `User.followerCount` (target) / `followingCount` (caller) transactionally.
**Response `200`**: `{ "followerId": "uuid", "followingId": "uuid", "isFollowing": true }`.

### `DELETE /social/follow/{userId}`
**Response `200`**: `{ "followerId": "uuid", "followingId": "uuid", "isFollowing": false }`.

### `GET /users/{userId}/followers`
`?page=&pageSize=`. **Response `200`**: `{ "items": [ { "id", "username", "profilePicture", "isFollowedByMe" } ], "total", "page", "pageSize" }`.

### `GET /users/{userId}/following`
Same shape as `/followers`.

---

## 11. Tags

Maps to `Models/Tag.cs` — a small, backend-managed reference vocabulary (seeded at launch, not
user-generated). The client fetches this once (or on a long cache) to render selectable chips.

### `GET /tags`
**Query params**: `category` (`dietary`\|`ambiance`\|`occasion`\|`cuisine`, optional),
`appliesTo` (`review`\|`place`\|`both`, optional).
**Response `200`**
```json
{
  "tags": [
    { "id": "uuid", "label": "solo-friendly", "category": "ambiance", "appliesTo": "review" },
    { "id": "uuid", "label": "Italian", "category": "cuisine", "appliesTo": "place" }
  ]
}
```
No create/update/delete endpoints exposed to clients — tag vocabulary changes go through an
internal admin process.

---

## 12. Reports

Maps to `Models/Report.cs` — moderation flagging for review/comment/place/user content.

### `POST /reports`
**Request**
```json
{ "targetType": "review", "targetId": "uuid", "reason": "defamatory", "details": "Optional free text" }
```
**Response `201`**: `{ "id": "uuid", "status": "pending", "createdAt": "..." }`.

There is no public `GET /reports` — the moderation queue (`status = pending`, sorted by
`createdAt`) is an internal admin tool, not part of the client-facing API
(`restaurant-app-backend-spec.md` §4.10).
