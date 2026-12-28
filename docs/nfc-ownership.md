# GeekyKey NFC ownership

Portal stores one current claim per hardware UID. Only the GeekyKey backend calls
these routes. GeekyKey authenticates people, enforces the token cap, authorizes
owner and admin releases, logs the actor and invalidates its ownership cache.
No station, browser or event service should receive the machine credential.

## Service authentication

Send an HTTPS form POST to `/connect/token` with `grant_type=client_credentials`,
`client_id=geekykey-service`, `client_secret` and `scope=nfc.ownership`. Reuse the
access token until shortly before `expires_in` elapses. Send it as
`Authorization: Bearer <access_token>` to the same Portal origin. Only this
client credentials grant with the requested scope gets the `portal-nfc`
audience. Portal validates the local OpenIddict access token, audience, subject
and scope. Cookies alone cannot authorize these calls. Existing Portal routes
keep cookie authentication.

## Ownership contract

All paths below start with `/nfc/v1`. POST bodies and successful responses use
JSON. Supply normalized UIDs of 4–10 whole bytes (8–20 uppercase hex digits)
and nonempty Portal user GUIDs from the OIDC subject. GeekyKey normalizes reader
input before calling Portal. Times are UTC ISO 8601 strings ending in `Z`.

| Method and path | Body | HTTP 200 response |
| --- | --- | --- |
| POST `/owners` | `{"uids":["04A1B2C3D4E5F6"]}` | `{"owners":[{"uid":"04A1B2C3D4E5F6","user_id":"<guid>"}]}` |
| POST `/tokens/{uid}/claim` | `{"user_id":"<guid>"}` | `{"result":"claimed","claimed_at":"2026-12-01T10:00:00Z"}` |
| POST `/tokens/{uid}/release` | `{"owner_id":"<guid>"}` | `{"result":"released"}` or `{"result":"not_owner"}` |
| GET `/users/{user_id}/tokens` | — | `{"tokens":[{"uid":"04A1B2C3D4E5F6","claimed_at":"2026-12-01T10:00:00Z"}]}` |

- Lookup accepts 0–500 entries before deduplication. It returns each claimed UID
  once, in unspecified order. It omits unclaimed UIDs and the optional `kind`.
- First claim wins. Repeating it as the owner returns `already_yours` and the
  original timestamp. Another claimant gets `{"result":"taken","claimed_at":null}`.
  A missing Portal account on claim returns 404.
- Release deletes only the matching UID and current owner. Missing and reassigned
  claims return `not_owner`. A release cannot distinguish a later claim by the
  same person. Reconcile before retrying a timed-out release.
- User tokens are ordered by claim time, then UID. No claims yields an empty list.
- Invalid input returns 400, including a batch containing any invalid UID.
  Missing or invalid bearer credentials return 401. Treat all non-2xx responses,
  malformed results and timeouts as unavailable. A timed-out mutation may have
  committed. Reconcile current ownership before taking further action.

## Historical lookup for offline reconciliation

`POST /nfc/v1/owners-at` uses the same scoped machine token and no-store policy.
Send 0–500 points. Each point supplies a normalized UID and an exact UTC instant
with seconds and optional fractional seconds at microsecond precision. A seventh
fractional digit is accepted only if zero. One invalid point rejects the batch
with 400. Results preserve input order and duplicates.

```json
{"lookups":[{"uid":"04A1B2C3D4E5F6","at":"2026-12-01T10:00:00Z"}]}
```

```json
{"owners":[{"uid":"04A1B2C3D4E5F6","at":"2026-12-01T10:00:00Z","user_id":null}]}
```

A GUID means exactly one verified interval included that instant. Database UTC
time after acquiring the UID lock determines both boundaries. The start is
inclusive and release is exclusive. Release archives and deletes the current
claim atomically. Reclaim creates a distinct interval even for the same owner.
Retries of an active claim keep its original start. A gap, missing evidence,
overlap, future point or point outside retention yields null. Portal exposes
neither interval boundaries nor a history listing.

GeekyKey must hold ambiguous offline rewards for reconciliation. Never substitute
the current owner. A match alone cannot establish the accuracy of a reader clock
or prove when a scan happened. Hold even a positive match if the timestamp is
untrusted or its uncertainty could span an ownership change. Failed requests
and unexpected responses also require reconciliation.

### Retention and upgrade

- Agree on a retention period covering the supported offline and reconciliation
  windows before enabling history. Configure the same positive whole number of
  days in `Nfc__RetentionDays` on every API instance. No production expiry is
  assumed. Without this setting, historical lookup returns 503, releases keep
  no archive and the cleanup worker is inactive. Keep cleanup configured while
  archived data remains. Removing the setting does not purge existing data.
- The query cutoff is inclusive and applies to active and closed intervals.
  The worker deletes closed claims ending at or before the cutoff on startup
  and hourly in batches of 1,000. Monitor cleanup errors and backlog. Active
  claims stay available to current callers. Extending the window cannot restore
  deleted evidence.
- Drain old writers before applying the schema. For an existing UID-aware
  installation, preserve IDs, owners and public claim timestamps. The migrator
  sets nullable `NfcTag.VerifiedFrom` once at cutover because earlier claim
  timestamps could precede lock acquisition. Review future-dated rows left
  unverified. No closed intervals are reconstructed. Check the new
  `NfcReleasedClaim` primary key on claim ID and indexes on (Uid, ReleasedAt)
  and ReleasedAt. Run apply again and verify existing starts stay unchanged.
  Keep database clocks synchronized and avoid mixed writer versions.

## Deployment checklist

1. For new installations start empty per GeekyKey ADR 0004. Never import
   Firebase showcase claims. For an existing `NfcTag` table, check its columns
   and rows first. If populated and missing either UID or claim time, stop for
   review. The migrator refuses that upgrade even with `--allow-destructive`.
   For UID-aware tables follow the cutover procedure above.
   Supply the migrator's `ConnectionStrings__db` and
   `ConnectionStrings__openiddict`. Run the repository's `diff` and review it,
   then `apply` and repeat `diff`. Expect these additions for an empty legacy table.

   ```text
   NfcTag: +3 ~0 -0 remarks:0
     Uid        varchar(20) NOT NULL
     ClaimedAt  datetime(6) NOT NULL
     VerifiedFrom datetime(6) NULL
   ```

   Run `apply` even if the column diff is clean. It checks for a full-column
   unique key on UID alone and fails if the key is missing. If it fails, keep
   traffic off these routes until the index is repaired and verified.
   Verify `SHOW CREATE TABLE NfcTag` includes unique `UX_NfcTag_Uid (Uid)`
   and `IX_NfcTag_UserId (UserId)`. The column diff does not report indexes.
   The unique index is essential for first-claim-wins across instances.
2. Inject a fresh random secret (at least 32 random bytes encoded as hex) as
   `GEEKYKEY_CLIENT_SECRET` into a one-time migrator job and the GeekyKey secret
   store. Run `dotnet run --project GeeksHackingPortal.DbMigrator -- openiddict register-geekykey`.
   It creates a confidential application with only token endpoint, client
   credentials and NFC scope permissions. It refuses an existing ID. Review any
   collision with the Portal operator. Keep this client separate from interactive
   sign-in apps. Remove the secret from the job environment after registration.
   Plan rotation through the OpenIddict application manager. Previously issued
   bearer tokens may remain valid until expiry.
3. Use the same signing and encryption certificates across API instances.
   Verify token issuance, a denied unrelated client and all five operations in
   staging. Keep credentials, UIDs and user IDs out of request logs where possible.
4. Before switching traffic, resolve [#237](https://github.com/GeeksHacking/portal/issues/237)
   and measure cold starts and concurrent traffic on the deployment database.
   Station timeout is 5 seconds. GeekyKey shares 4 seconds across lookup and
   event hand-off with no retry. Local MySQL tests do not establish this budget.

## Decisions before cutover

- Agree where token kinds live and how GeekyKey combines them with owners for
  hand-off and admin operations. This API implements the four current ownership
  calls in GeekyKey's `Claims` interface plus historical lookup. The current
  parser accepts an omitted kind as null. No kind data or kind-management routes move here.
- Decide whether account deletion releases tokens and how to invalidate cached
  ownership. The current navigation adds no cascading delete. Claims can outlive
  a deleted user until explicitly released. Before any manual account deletion,
  prevent new claims for that user, release each token through GeekyKey and
  verify that the user’s list is empty.
- Portal sends `Cache-Control: no-store` and reads current ownership from the
  database. If GeekyKey caches owners, cache positive lookups only and evict the
  UID on claim or release, including a timeout with an uncertain outcome.
  Agree on cache lifetime and cross-region invalidation. Confirm the adapter's
  base path and scope, then test the switch with Portal identities.
