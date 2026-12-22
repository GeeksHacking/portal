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
  same person. No history is stored.
- User tokens are ordered by claim time, then UID. No claims yields an empty list.
- Invalid input returns 400, including a batch containing any invalid UID.
  Missing or invalid bearer credentials return 401. Treat all non-2xx responses,
  malformed results and timeouts as unavailable. A timed-out mutation may have
  committed. Reconcile current ownership before taking further action.

## Deployment checklist

1. Start empty per GeekyKey ADR 0004. Never import Firebase showcase claims.
   Check any existing `NfcTag` table for rows before applying the schema. Stop
   for review if populated because the old table has no hardware UID or claim
   time. The migrator refuses that upgrade even with `--allow-destructive`.
   Supply the migrator's `ConnectionStrings__db` and
   `ConnectionStrings__openiddict`. Run the repository's `diff` and review it,
   then `apply` and repeat `diff`. An empty legacy table produced this MySQL
   diff locally.

   ```text
   NfcTag: +2 ~0 -0 remarks:0
     Uid        varchar(20) NOT NULL
     ClaimedAt  datetime(6) NOT NULL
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
   Verify token issuance, a denied unrelated client and all four operations in
   staging. Keep credentials, UIDs and user IDs out of request logs where possible.
4. Before switching traffic, resolve [#237](https://github.com/GeeksHacking/portal/issues/237)
   and measure cold starts and concurrent traffic on the deployment database.
   Station timeout is 5 seconds. GeekyKey shares 4 seconds across lookup and
   event hand-off with no retry. Local MySQL tests do not establish this budget.

## Decisions before cutover

- Agree where token kinds live and how GeekyKey combines them with owners for
  hand-off and admin operations. This API implements only the four ownership
  calls in GeekyKey's `Claims` interface. Its current parser accepts an omitted
  kind as null. No kind data or kind-management routes move here.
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
