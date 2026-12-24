# Technical Specification: Restaurant/Food Review App — Backend

**Purpose of this document**: this is the handoff spec for the backend team. It defines every data model, why it exists, how the models relate to each other, and the non-obvious constraints (legal, caching, moderation) that affect how they must be implemented. Read this fully before starting schema work — several fields have rules attached that aren't visible from the schema alone.

---

## 1. System Overview

A social cataloguing/review platform for restaurants and food places (Letterboxd's model, applied to food). Users log visits, rate and review places, follow each other, curate lists, and browse a feed of reviews from people they follow.

**Architecture pattern**: the backend acts as a broker between the client and external place-data providers (Google Places API, OpenStreetMap). The mobile client never calls these providers directly — it only talks to our API. This keeps provider API keys server-side and lets us centrally enforce the caching/attribution rules described in Section 3.

**Stack**: Node.js + Express + TypeScript, PostgreSQL with PostGIS (for geo queries — radius search, "near me"), Android client (Kotlin/Compose).

---

## 2. Design Principle: No Recursive/Unbounded Reference Arrays

This governs every model below, so it's stated once here rather than repeated per-model.

**Rule**: a document/row must never store a growing array of references to other same-complexity documents that could themselves grow without bound (e.g., a user storing a list of every follower; a review storing every comment). Two problems result if this rule is violated:
1. **Unbounded growth** — a popular user's follower array, or a popular review's comment array, grows indefinitely and makes that single row/document increasingly expensive to read and write.
2. **No single source of truth** — a bidirectional relationship (e.g., "A follows B") stored as an array on both A and B can drift out of sync between the two copies.

**Fix applied throughout**: relationships are their own table/collection, with foreign keys pointing at the two things being connected (`Follow`, `Like`, `Comment`). "Who follows me," "what have I liked," "my diary" are all queries against these join tables, not stored arrays.

**Exception — when embedding is fine**: an array is fine when it is (a) owned by a single document, (b) bounded in realistic size, and (c) not a reverse-reference to something that also points back. `List.places` (a list realistically has tens of entries, owned by one list) and `PlaceSubmission.confirmations` (bounded to the low dozens before resolution) both meet this bar and are kept as embedded arrays.

---

## 3. Data Sourcing & Legal Constraints (reads before building `Place`)

Places come from three sources, tracked via `Place.source`:

- **`google`** — sourced from the Google Places API.
- **`osm`** — sourced from OpenStreetMap (Overpass API), ODbL-licensed, fully storable.
- **`user_submitted`** — added by a user, goes through the verification workflow (Section 4.9).

**Hard constraint on Google-sourced data**: Google's Terms of Service prohibit persisting most Places API response fields. Specifically:
- `place_id` (our `externalId`) — exempt, **storable indefinitely**.
- Latitude/longitude — storable for **at most 30 consecutive days**, then must be refreshed or purged. This is why `Place.coordinatesCachedAt` exists — a scheduled job must check this field and either re-fetch or null out stale coordinates past the 30-day mark.
- Name, address, photos, hours, ratings — **not storable at all**. For any `Place` with `source = "google"`, these fields must be fetched live from the Places API at request time and returned to the client without being written to our database. Whenever this data is displayed, Google's attribution logo must be shown per their branding guidelines, and if the place appears on a map, it must render on a Google Map (not a third-party map tile provider).

**Practical implication for the backend team**: the `Place` table's schema is a superset — it has columns for `name`/`address`/`photos`, but for Google-sourced rows those columns should be left null/unpopulated, and the API layer must fetch-and-merge live data before responding to the client. Do not populate them from a Google response even "just to have it" — that's the exact behavior the ToS prohibits.

**Why this doesn't apply to OSM/user-submitted places**: no such restriction exists on OSM (open license) or on our own users' submissions (our data), so those rows can and should have all fields fully populated and stored normally.

Do not scrape Google Maps, Yelp, or TripAdvisor under any circumstance — all three have ToS provisions against it and Yelp/TripAdvisor have pursued legal action over it previously. Always go through the official API/licensed data source.

---

## 4. Data Models

### 4.1 User

**Purpose**: the account record. Deliberately minimal — this table should almost never need a schema migration, because everything that changes frequently (follows, likes, posts) lives elsewhere.

```
User
├── _id              PK
├── username          unique, indexed
├── fullName
└── profilePicture     (URL/reference to object storage)
```

No relationship data lives here. See Sections 4.5–4.8 for how followers, likes, lists, and diary entries are derived.

---

### 4.2 Review

**Purpose**: the core content unit of the app — a user's logged visit to a place, optionally with a written review. A "Visit" (Letterboxd's "log" concept) is simply a Review with `reviewMessage` empty — there is deliberately no separate Visit table, to avoid duplicating the same relationship logic in two places.

```
Review
├── _id                  PK
├── rating
├── date                    (when the visit happened — may differ from createdAt)
├── isARevisit
├── reviewMessage            (nullable/empty = this row is a Visit, not a written Review)
├── recommendedItems          (text or array of text — what the user recommends ordering)
├── tags                        FK[] → Tag._id
├── sharePublicly                boolean — true: visible to all; false: followers-only
├── totalLikes                    denormalized counter, see note below
├── totalComments                  denormalized counter, see note below
├── place                            FK → Place._id
├── createdBy                         FK → User._id
├── createdAt
└── updatedAt
```

**On the two counters**: `totalLikes`/`totalComments` are intentionally denormalized (stored redundantly for fast reads) even though `Like` and `Comment` are the sources of truth. This is safe and does not violate the no-unbounded-array rule from Section 2 — a counter is a single integer, not a growing array. Increment/decrement it transactionally whenever a row is inserted/deleted in `Like` (`targetType = "review"`) or `Comment`.

**Visibility enforcement**: any query that lists reviews for a general audience (feed, place detail page reviews tab) must filter `sharePublicly = true` unless the requesting user is in the author's follower set — enforce this at the query layer, not just in client UI.

---

### 4.3 Place

**Purpose**: represents a restaurant/café/food establishment. See Section 3 for the legal constraints governing which fields may actually be populated depending on `source`.

```
Place
├── _id                    PK
├── externalId               source API's place_id; null for user_submitted
├── source                     enum: google | osm | user_submitted
├── name
├── category                     enum: restaurant | cafe | bar | bakery | street_stall | food_truck | other
├── cuisineTags                    FK[] → Tag._id
├── latitude
├── longitude
├── address
├── priceRange                       enum: $ | $$ | $$$ | $$$$
├── photos                             array of image references (object storage URLs)
├── aggregateRating                       denormalized average, recomputed on Review insert/delete
├── totalReviews                            denormalized counter
├── status                                    enum: verified | pending | rejected
├── submittedBy                                 FK → User._id, nullable
├── coordinatesCachedAt                           timestamp, drives the 30-day Google cache rule
├── createdAt
└── updatedAt
```

**Indexing**: spatial index on `(latitude, longitude)` via PostGIS (`GIST` index on a `geography` column) to support "places near me" queries efficiently. Standard index on `externalId` for dedup lookups against the Google/OSM source before inserting a new row.

**Deduplication requirement**: before inserting a user-submitted place, run a proximity + fuzzy-name-match check against existing `Place` rows (both API-sourced and previously user-submitted) to avoid the same restaurant existing as multiple fragmented rows with split reviews. This should happen server-side at submission time, not left to the client.

---

### 4.4 Comment

**Purpose**: a comment on a review. Exists as its own table specifically so `Review` doesn't need an embedded, unbounded comment array (see Section 2).

```
Comment
├── _id            PK
├── reviewId          FK → Review._id, indexed
├── createdBy           FK → User._id
├── text
├── totalLikes            denormalized counter
├── createdAt
└── updatedAt
```

Fetch a review's comments via `SELECT * FROM Comment WHERE reviewId = ? ORDER BY createdAt`.

---

### 4.5 Follow

**Purpose**: the social graph edge. Replaces what would otherwise be embedded `followers`/`following` arrays on `User` — see Section 2 for why that's necessary.

```
Follow
├── _id              PK
├── followerId          FK → User._id — the one doing the following
├── followingId           FK → User._id — the one being followed
└── createdAt
```

**Unique constraint** on `(followerId, followingId)` — prevents duplicate follow rows.

- "Who follows me": `WHERE followingId = ?`
- "Who do I follow": `WHERE followerId = ?`
- If follower/following **counts** need to render fast on a profile page, cache them as plain integer columns on `User` (e.g., `followerCount`, `followingCount`) and update transactionally on Follow insert/delete — this is a single integer per row, not an array, so it's exempt from the Section 2 rule.

---

### 4.6 Like

**Purpose**: a single polymorphic table for likes across every likeable entity (review, comment, list, place), instead of a separate embedded array per entity type. This also replaces what would otherwise be a `likedPlaces` array on `User`.

```
Like
├── _id             PK
├── userId             FK → User._id
├── targetType           enum: review | comment | list | place
├── targetId
└── createdAt
```

**Unique constraint** on `(userId, targetType, targetId)` — enforces one like per user per target at the database level, not just in application code.

- "Places I've liked": `WHERE userId = ? AND targetType = 'place'`
- "Who liked this review": `WHERE targetType = 'review' AND targetId = ?`

**Note for query planning**: since `targetId` isn't a typed foreign key to a single table (it's polymorphic), the application layer — not the database — is responsible for validating that `targetId` actually corresponds to a real row of the given `targetType` before insert.

---

### 4.7 Tag

**Purpose**: a shared, curated vocabulary for both review tags (e.g., "solo-friendly") and place cuisine tags (e.g., "Italian"). A single shared table prevents free-text drift (e.g., "veg-friendly" vs. "vegetarian options" existing as two different strings meaning the same thing) and gives the client a fixed list to render as selectable chips.

```
Tag
├── _id          PK
├── label
├── category         enum: dietary | ambiance | occasion | cuisine
└── appliesTo          enum: review | place | both
```

This is a small, backend-managed reference table — not user-generated. Seed it at launch and add new tags via an admin process, not user submission, to keep the vocabulary controlled.

---

### 4.8 List

**Purpose**: a user-curated collection of places (e.g., "Best momo in Kathmandu"). This is the app's other core content type alongside Review.

```
List
├── _id             PK
├── name
├── description        nullable
├── createdBy            FK → User._id
├── places                 ordered array of Place._id (FK[])
├── coverImage               nullable
├── isPublic
├── totalLikes                 denormalized counter
├── createdAt
└── updatedAt
```

`places` is kept as an embedded ordered array intentionally — see the exception criteria in Section 2. It's owned by one list, realistically bounded to a small number of entries, and doesn't point back at anything that also references it.

"My lists": `WHERE createdBy = ?`.

---

### 4.9 PlaceSubmission

**Purpose**: tracks the verification workflow for user-submitted places. `Place.status` alone tells you the current state (pending/verified/rejected) but not the history of confirmations that got it there — this table is that history and the mechanism for promotion.

```
PlaceSubmission
├── _id                PK
├── placeId               FK → Place._id
├── submittedBy             FK → User._id
├── confirmations             array of User._id — users who've independently confirmed this place is real/accurate
├── status                     enum: pending | verified | rejected
├── reviewedBy                   FK → User._id, nullable — set if a moderator resolved it directly
└── createdAt
```

**Promotion logic** (backend-owned business rule, not just a schema note): when `confirmations` reaches a set threshold (define the number — e.g., 3), automatically flip `Place.status` to `verified` and this row's `status` to `verified`. A moderator can also resolve it directly at any time via `reviewedBy`, bypassing the threshold.

`confirmations` is embedded rather than a separate join table because it's bounded (a handful of entries before resolution) and owned entirely by this row — meets the Section 2 exception criteria.

---

### 4.10 Report

**Purpose**: moderation. Any review, comment, place, or user can be flagged. This exists because user-generated public content about real businesses carries defamation/liability risk if left unmoderated (a false or malicious review about a real place is a real legal exposure, not just a UX concern) — a flagging mechanism needs to exist before this goes live publicly, not be added after a problem occurs.

```
Report
├── _id             PK
├── reportedBy         FK → User._id
├── targetType           enum: review | comment | place | user
├── targetId
├── reason                 enum: spam | fake | offensive | defamatory | other
├── details                  nullable free text
├── status                     enum: pending | actioned | dismissed
└── createdAt
```

Needs a basic admin/moderation queue view (even a simple internal tool) filtering `status = pending`, sorted by `createdAt` — not specified further here since it's an internal tool, not a public API surface, but flag it as required before launch.

---

## 5. Feed (Not a Table)

The feed is a **query**, not a stored model, at this stage:

```sql
SELECT * FROM Review
WHERE createdBy IN (SELECT followingId FROM Follow WHERE followerId = :currentUser)
  AND (sharePublicly = true OR createdBy IN (followers-only exception logic, if any))
ORDER BY date DESC
LIMIT :pageSize OFFSET :offset
```

No `FeedItem` or similar materialized table is needed for MVP traffic levels. If/when this query becomes a bottleneck at scale, the standard next step is a fan-out-on-write pattern (a `FeedItem` row inserted into each follower's feed at review-creation time) — worth knowing about, but explicitly **not** something to build now.

---

## 6. Explicitly Out of Scope for This Version

- **Notifications** — removed from MVP scope per product decision. No table, no push infra needed yet. (Revisit once follows/likes/comments are live and the lack of notifications is felt as a gap.)
- Reservation/ordering integration.
- Business owner dashboard/claimed-listing flow.
- Recommendation engine beyond the basic "friends who rated this highly" query.

Don't build scaffolding for these now — they'll change shape once the MVP is live and real usage patterns are known.

---

## 7. Cross-Model Relationship Summary

```
User ──┬── createdBy ──── Review ──┬── place ──── Place
       │                            ├── tags ──── Tag
       │                            └── (reviewId) ── Comment ── createdBy ── User
       ├── createdBy ──── List ──── places[] ──── Place
       ├── followerId/followingId ── Follow ── User
       ├── userId ──── Like ──── targetType/targetId → Review | Comment | List | Place
       ├── submittedBy ──── PlaceSubmission ──── placeId ──── Place
       └── reportedBy ──── Report ──── targetType/targetId → Review | Comment | Place | User
```

---

## 8. Open Items for the Backend Team to Resolve During Implementation

- Exact `confirmations` threshold for auto-promoting a `PlaceSubmission` to verified.
- Whether `followerCount`/`followingCount` cached integers on `User` are needed at MVP traffic, or a live `COUNT()` query is fast enough to start.
- Rate limiting policy on Report submissions (to prevent report-spam as a harassment vector).
- Confirm current Google Places API / OSM Overpass API terms before writing the ingestion layer — terms can change, and Section 3 reflects the terms as understood at time of writing, not a permanent guarantee.
- Object storage provider and CDN strategy for user-uploaded photos (Place photos, Review photos, profile pictures).
