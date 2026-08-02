# Backend Specification: Chiya App

This document outlines the data models and database schema required for the Chiya backend.

## 1. Database Overview
- **Recommended Database**: PostgreSQL
- **Extensions**: **PostGIS** (Mandatory for geo-spatial queries like "restaurants near me").
- **ID Strategy**: Use `UUID` for internal records. Use `place_id` (String) for records anchored to the Google Places API.
- **Backend Stack**: ASP.NET Core Web API (C#), EF Core + `Npgsql.EntityFrameworkCore.PostgreSQL` for data access, `NetTopologySuite` plugin for mapping the `GEOMETRY(Point, 4326)` column to a native `Point` type and translating `ST_DWithin` through LINQ. `UUID` columns map to `Guid`; `Array(String)` columns (e.g., `tags`) are natively supported by Npgsql; `Enum` columns (e.g., `source`) map to C# enums via a value converter.

---

## 2. Database Schema

### Users Table
| Column | Type | Description |
| :--- | :--- | :--- |
| `id` | UUID | Primary Key |
| `email` | String | Unique |
| `name` | String | Display name |
| `avatar_url` | String | S3/Object storage link |
| `bio` | Text | User biography |
| `created_at` | Timestamp | |

### Places Table
*Note: This stores the "skeleton" of places. Per Google TOS, only `place_id` can be stored indefinitely. Latitude/Longitude can be cached for 30 days.*
| Column | Type | Description |
| :--- | :--- | :--- |
| `id` | String | Primary Key (`place_id` from Google or internal UUID) |
| `name` | String | |
| `category` | String | e.g., "Cafe", "Restaurant" |
| `geom` | GEOMETRY(Point, 4326) | PostGIS coordinates |
| `price_range` | Integer | 1-4 (for $, $$, $$$) |
| `source` | Enum | `GOOGLE`, `OSM`, `USER_SUBMITTED` |
| `is_verified` | Boolean | Default false for user submissions |
| `last_sync` | Timestamp | For refreshing Google data |

### Reviews Table
| Column | Type | Description |
| :--- | :--- | :--- |
| `id` | UUID | Primary Key |
| `user_id` | UUID | Foreign Key -> Users |
| `place_id` | String | Foreign Key -> Places |
| `rating` | Numeric(2,1) | 0.0 to 5.0 |
| `comment` | Text | |
| `tags` | Array(String) | e.g., ["solo-friendly", "quiet"] |
| `is_public` | Boolean | Default true |
| `created_at` | Timestamp | |

### Food_Lists Table
| Column | Type | Description |
| :--- | :--- | :--- |
| `id` | UUID | Primary Key |
| `user_id` | UUID | Foreign Key -> Users |
| `name` | String | |
| `description` | Text | |
| `cover_url` | String | Header image for the list |

### List_Places Join Table
| Column | Type | Description |
| :--- | :--- | :--- |
| `list_id` | UUID | Foreign Key -> Food_Lists |
| `place_id` | String | Foreign Key -> Places |
| `added_at` | Timestamp | |

### Social (Follows/Likes)
- **Follows**: `follower_id` (UUID), `followed_id` (UUID) -> Primary Key is composite.
- **Likes**: `user_id` (UUID), `review_id` (UUID) -> Primary Key is composite.

---

## 3. API Data Models (JSON)

### User Profile
```json
{
  "id": "uuid",
  "name": "Anushilan",
  "avatarUrl": "https://...",
  "bio": "Foodie from Kathmandu",
  "stats": {
    "followersCount": 240,
    "followingCount": 180,
    "visitedCount": 45
  }
}
```

### Review Object
```json
{
  "id": "uuid",
  "userId": "uuid",
  "userName": "Anushilan",
  "userAvatarUrl": "https://...",
  "placeId": "google_place_id",
  "placeName": "Roadhouse Cafe",
  "rating": 4.5,
  "comment": "Best pizza in town!",
  "photos": ["https://...", "https://..."],
  "tags": ["Italian", "Pizza"],
  "likesCount": 12,
  "commentsCount": 3,
  "isLikedByMe": true,
  "timestamp": "2026-08-02T16:00:00Z"
}
```

---

## 4. Key Endpoints

### Discovery
- `GET /feed`: Returns paginated reviews from followed users.
- `GET /search?q={query}&lat={lat}&lng={lng}`:
    1. Check local DB for verified places.
    2. Proxy to Google Places API for new results.
    3. Merge and return.

### Interactions
- `POST /reviews`: Create a new log.
- `POST /social/follow/{userId}`: Follow a user.
- `POST /lists`: Create a new food list.
- `PUT /lists/{listId}/places/{placeId}`: Add a restaurant to a list.

---

## 5. Critical Backend Responsibilities
1. **Google Proxy**: The backend must act as a broker for the Google Places API to keep API keys secure and enforce caching rules (lat/lng < 30 days).
2. **PostGIS Queries**: Efficiently handle radius searches using `ST_DWithin`.
3. **UGC Security**: Sanitize review text and validate that only owners can edit their lists/reviews.
