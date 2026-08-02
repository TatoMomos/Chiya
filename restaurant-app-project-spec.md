# Project Spec: Restaurant/Food Review App ("Letterboxd for Food")

## 1. Overview

A social cataloguing and review platform for restaurants and food places, modeled on Letterboxd's approach to films. Users log places they've eaten, rate and review them, build lists, follow other users, and discover new spots through their network rather than generic star-rating aggregates.

**Core insight from Letterboxd's success**: the product isn't the database of films (IMDb already has that) — it's the layer of personal, social, curatorial activity on top of it. The same applies here: Google/OSM already have the places; the product is what users do with them.

---

## 2. Problem Statement

Existing options are unsatisfying:
- **Google Maps / Yelp reviews** are generic, often fake or incentivized, and have no social/curatorial layer — no "your taste graph," no lists, no sense of a community whose opinions you trust.
- **Instagram food accounts** are visual but not structured or searchable/trackable over time.
- **Zomato** (relevant in South Asia / Nepal) is closer, but is delivery/discovery-commerce first, not identity/taste-first.

There's no place to build a personal, ongoing record of "everywhere I've eaten and what I thought," shaped like a diary + social network, the way Letterboxd did for film-watching.

---

## 3. Target Users

- Primary: Food-curious urban users (starting in Nepal, likely Kathmandu) who eat out regularly and want to track/share opinions.
- Secondary: Small local restaurants/cafés currently under-indexed on Google (useful growth wedge — see Section 9).

---

## 4. Core Feature Set (MVP)

### 4.1 Places
- Each place = name, category (restaurant/café/street stall/bar/bakery/etc.), location, price range, cuisine tags.
- Place detail page: aggregate rating, review feed, photos, "who you follow has been here," lists that include this place.
- Places can be **API-sourced** (verified, from Google/OSM) or **user-submitted** (pending verification — see Section 6).

### 4.2 Logging & Reviews
- "Log a visit" — similar to Letterboxd's "log a watch": date visited, rating (e.g., 1–5 or half-star), short review text, photos, tags (e.g., "solo-friendly," "good for groups," "vegetarian options," "quiet").
- Optional fields: what they ordered, price paid, revisit intent (yes/no/maybe).
- Reviews are public by default, with a privacy toggle per-log.

### 4.3 Lists
- User-curated lists: "Best momo in Kathmandu," "Rainy day comfort food," "Date night spots."
- Lists are followable/likeable, similar to Letterboxd lists.

### 4.4 Social Graph
- Follow other users.
- Activity feed: what people you follow logged/reviewed recently.
- Comments/likes on reviews.

### 4.5 Search & Discovery
- Search by place name, cuisine, tag, or location.
- Filter by "places your friends rated highly."
- Map view of places (using Google Maps SDK per attribution rules).

### 4.6 Profile
- Diary of all visits (chronological), stats (places visited, favorite cuisine, avg rating given), badges/achievements (optional gamification, consistent with your prior apps' pattern of streaks/gamification).

---

## 5. Out of Scope for MVP (Future Phases)

- Reservations/ordering integration.
- Business owner dashboard/claim-your-listing flow.
- Advanced recommendation engine (collaborative filtering on taste graph).
- Multi-city/international expansion.
- Push notifications beyond basic social activity.

---

## 6. Data Sourcing Strategy

**Decision: Hybrid — API-seeded skeleton + user-submitted long tail, not scraping.**

### 6.1 Why not scrape
Google Maps Platform's Terms of Service (Section 3.2.3, checked against the current text as of mid-2026) prohibit exporting, extracting, or otherwise scraping "Google Maps Content" for use outside their services — this applies whether data is pulled via headless browser/HTML parsing or via the official API; the delivery mechanism doesn't change the restriction. The same posture holds for Yelp and TripAdvisor, both of which have pursued legal action over unauthorized scraping historically. This is a real liability, not a theoretical one — avoid entirely.

### 6.2 What's actually storable from Google Places API
- `place_id` — exempt from caching restrictions, **storable indefinitely**. This is the anchor ID to key everything else off.
- Latitude/longitude — cacheable up to **30 consecutive days**, then must be deleted/refreshed.
- Everything else (name, address, photos, hours, ratings) — **not storable**; must be fetched live at display time, with required Google attribution (logo + style guidelines) whenever shown.

### 6.3 Recommended architecture
- **Skeleton layer**: OpenStreetMap (via Overpass API) for places that can be fully stored (ODbL-licensed, open data) — gives you a persistent local index of place existence + category + coordinates, though coverage in Nepal will be patchier than Google's for smaller establishments.
- **Enrichment layer**: Google Places API called on-demand for display-time details (name, photos, hours) — never persisted beyond `place_id` + short-lived coordinates.
- **User-submitted layer**: Users can add places missing from both sources. These enter as "pending" and are promoted to "verified" after moderator review or N independent user confirmations.
- Consider Foursquare Places API or Yelp Fusion API as alternative/supplementary sources — both have different (sometimes more permissive) caching terms, but verify current terms before integrating, as these change.

### 6.4 Deduplication
Match user-submitted places against existing API/OSM entries by name + geo-proximity before insert, to avoid the same restaurant existing as two fragmented entries with split reviews. This is a common failure point for review apps at scale — build the merge/dedup flow early, not as a later fix.

---

## 7. Legal Considerations

- **Attribution compliance**: Google logo + attribution required anywhere Places data is shown; if shown on a map, must be a Google Map (can't combine Google-sourced place data with a non-Google map).
- **Public Terms of Use + Privacy Policy**: required to even use the Places API — must incorporate Google's Terms/Privacy Policy by reference.
- **User-generated content liability**: standard UGC legal groundwork — moderation policy, takedown process for defamatory reviews, terms of service users agree to on signup.
- **Business/defamation risk**: false or malicious reviews about real businesses can create liability exposure; have a flagging + review process before a business can be publicly damaged by unverified claims.
- **Data privacy**: if storing user location history (visit logs with location), handle as sensitive data — clear privacy policy, no third-party sharing without consent.
- **Recheck terms before build**: API terms of service change; re-verify Google/OSM/Foursquare/Yelp terms at implementation time rather than relying on this document.

---

## 8. Tech Stack (proposed, aligned with current skill-building)

- **Mobile**: Android, Kotlin + Jetpack Compose (consistent with existing app-building experience).
- **Backend**: ASP.NET Core (C#) Web API — acts as a broker between the client and external Places APIs (client never calls Google directly, keeps API keys server-side, enforces caching rules centrally). EF Core + Npgsql handles data access.
- **Database**: PostgreSQL, with **PostGIS** extension for geo-queries (radius search, "places near me").
- **Maps rendering**: Google Maps SDK for Android (required if displaying Google-sourced places on a map).
- **Auth**: standard email/OAuth (Google/Apple sign-in).
- **Image storage**: object storage (e.g., S3-compatible) for user-uploaded photos.
- **Monetization**: given IAP is unavailable in Nepal (as with the speech-practice app), ad-based monetization is the likely path unless a web-based subscription/payment flow is added later.

---

## 9. UI Layout

### 9.1 Navigation structure
Bottom navigation bar (standard Android pattern), 5 tabs:
1. **Feed** — home/activity feed of people you follow.
2. **Search** — place search, filters, map view toggle.
3. **Log** (center, emphasized) — quick "log a visit" action, floating-action-style.
4. **Lists** — your lists + lists you follow.
5. **Profile** — your diary, stats, settings.

### 9.2 Screen-by-screen layout

**Feed screen**
- Top app bar: app logo/name, notification bell icon (top right).
- Scrollable feed of cards, each card = one friend's logged visit: their avatar + name, place name/photo thumbnail, rating, short review snippet, timestamp, like/comment icons at card bottom.
- Pull-to-refresh.

**Search screen**
- Top: search bar with filter icon (cuisine, price, tags, "friends' picks only").
- Toggle: List view / Map view.
- List view: scrollable cards (place photo thumbnail left, name/cuisine/rating/price right).
- Map view: full-screen Google Map with pins; tapping a pin surfaces a bottom sheet preview card.

**Place detail screen**
- Hero image carousel at top (user-submitted photos + API photo if available).
- Place name, category/cuisine tags, price range, aggregate rating (large, prominent).
- Google attribution logo (required, small, near data sourced from Places API).
- Action row: "Log a visit," "Add to list," "Share."
- Tabs below: Reviews / Photos / Lists featuring this place.
- Reviews tab: scrollable list of review cards (reviewer avatar, rating, text, photos, like/comment).

**Log-a-visit screen (modal/bottom sheet)**
- Place search/confirm (if not launched from a place page).
- Date picker (defaults to today).
- Star/rating selector (large, tap-friendly).
- Text field for review (optional, expandable).
- Photo picker (grid of thumbnails + add button).
- Tag chips (multi-select: "solo-friendly," "vegetarian," "good for groups," etc.).
- Privacy toggle (public/private) and "Save" button pinned at bottom.

**Lists screen**
- Grid of list cover cards (auto-generated collage of place photos in that list), list name, place count.
- "+ New list" button (top right or floating).
- Tapping a list opens a detail view: ordered/unordered place cards, drag-to-reorder for the list owner.

**Profile screen**
- Header: avatar, username, bio, follower/following counts, stats row (places visited, avg rating given, current streak).
- Tabs: Diary (chronological log) / Lists / Reviews.
- Diary tab: reverse-chronological list of logged visits, similar to Letterboxd's diary grid.

### 9.3 Layout principles
- Photo-forward: place photos and review photos should be prominent (this is a visual, food-driven product — text-only cards will feel flat).
- Card-based lists throughout, for scannability while browsing on mobile.
- Rating visibility: rating should be glanceable on every card, not buried — it's the primary signal users scan for.

---

## 10. Color Scheme

**Design direction**: warm, appetite-associated tones (food apps benefit from warm palettes — reds/oranges stimulate appetite associations), with a neutral base so photos remain the visual focus rather than competing with UI chrome.

| Role | Color | Hex (suggested) |
|---|---|---|
| Primary | Warm terracotta/burnt orange | `#D96C3F` |
| Secondary | Deep olive/herb green | `#5A6B47` |
| Accent (ratings, highlights) | Golden mustard | `#E8A93B` |
| Success (verified place, saved) | Muted sage green | `#7A9B76` |
| Error/alert | Brick red | `#B84C3E` |
| Background (light mode) | Warm off-white | `#FAF6F1` |
| Background (dark mode) | Deep charcoal-brown | `#211D1A` |
| Text primary | Near-black warm gray | `#2B2521` |
| Text secondary | Muted warm gray | `#7A736C` |
| Card surface | White / near-white | `#FFFFFF` (light) / `#2E2925` (dark) |

Notes:
- This is a proposed starting palette, not a final decision — treat it as a draft to react to and adjust, the same way the speech-practice app's coral/amber/pink/teal palette was picked deliberately for that product's tone.
- Star ratings and interactive/actionable elements should consistently use the golden mustard accent so rating information reads instantly across all screens.
- Dark mode should be a first-class variant given evening dining/browsing use patterns, not a bolted-on inversion.

---

## 11. Growth Wedge

Kathmandu (and Nepal generally) is under-indexed on Google/major platforms relative to actual restaurant density — many small local spots aren't listed at all. This is a genuine opportunity: being the app where the *long tail* of local places actually shows up (via user submission) is a differentiator Google/Yelp can't easily match locally, and gives early users a reason to contribute rather than just consume.

---

## 12. Open Questions / To Decide

- Exact rating scale (5-star vs. 5-star-with-halves vs. thumbs-based).
- Whether lists/reviews are public-by-default or opt-in.
- Moderation model: volunteer moderators vs. algorithmic flagging vs. manual review team.
- Whether to support cities beyond Kathmandu at launch or stay hyper-local for MVP.
- Business claim/verification flow — timing (MVP or later phase).

---

## 13. Suggested Build Order

1. Data model + Postgres/PostGIS schema (places, users, logs/reviews, lists, follows).
2. Backend API broker for Google Places (place search, details-on-demand, attribution handling).
3. OSM skeleton import script for initial place coverage.
4. Android app: place search/browse, place detail page, log-a-visit flow.
5. User-submitted place flow + dedup logic.
6. Social layer: follow, feed, likes/comments.
7. Lists feature.
8. Polish: profile stats, badges, map view.
9. Ads integration for monetization.
