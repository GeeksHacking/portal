using System.Globalization;
using System.Text.Json.Serialization;
using GeeksHackingPortal.Api.Entities;
using GeeksHackingPortal.Api.Extensions;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;
using SqlSugar;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace GeeksHackingPortal.Api.Endpoints.Nfc;

public static class NfcOwnership
{
    public const string ClientId = "geekykey-service";
    public const string Scope = "nfc.ownership";
    public const string Audience = "portal-nfc";

    public static void MapNfcOwnership(this WebApplication app)
    {
        var group = app.MapGroup("/nfc/v1").RequireAuthorization(policy => policy
            .AddAuthenticationSchemes(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireClaim(Claims.Subject, ClientId)
            .RequireAssertion(context => context.User.HasScope(Scope)));

        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });

        group.MapPost("/owners", Owners);
        group.MapPost("/owners-at", OwnersAt);
        group.MapPost("/tokens/{uid}/claim", Claim);
        group.MapPost("/tokens/{uid}/release", Release);
        group.MapGet("/users/{userId}/tokens", Tokens);
    }

    public record LookupRequest(string[] Uids);
    public record ClaimRequest([property: JsonPropertyName("user_id")] Guid UserId);
    public record ReleaseRequest([property: JsonPropertyName("owner_id")] Guid OwnerId);

    // GeekyKey normalizes reader input before calling Claims. Accept whole bytes only.
    private static bool ValidUid(string? uid) =>
        uid is { Length: >= 8 and <= 20 } && uid.Length % 2 == 0 && uid.All(char.IsAsciiHexDigitUpper);

    private static async Task<IResult> Owners(LookupRequest request, ISqlSugarClient sql, CancellationToken ct)
    {
        if (request.Uids is not { Length: <= 500 } || !request.Uids.All(ValidUid))
            return Results.BadRequest();

        var uids = request.Uids.Distinct().ToArray();
        if (uids.Length == 0)
            return Results.Ok(new { owners = Array.Empty<object>() });

        var owners = await sql.Queryable<NfcTag>()
            .Where(tag => uids.Contains(tag.Uid))
            .Select(tag => new { uid = tag.Uid, user_id = tag.UserId })
            .ToListAsync(ct);
        return Results.Ok(new { owners });
    }

    public record Point(string Uid, string At);
    public record HistoricalRequest(Point[] Lookups);

    private static async Task<IResult> OwnersAt(
        HistoricalRequest request, NfcHistory history, ISqlSugarClient sql, CancellationToken ct
    )
    {
        if (request.Lookups is not { Length: <= 500 } points)
            return Results.BadRequest();

        var times = new DateTime[points.Length];
        for (var i = 0; i < points.Length; i++)
        {
            if (points[i] is not { } point || !ValidUid(point.Uid)
                || point.At is null || point.At.EndsWith(".Z", StringComparison.Ordinal)
                || !DateTime.TryParseExact(point.At, ["yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"],
                    CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out times[i]) || times[i].Year < 1000 || times[i].Ticks % 10 != 0)
                return Results.BadRequest();
        }

        if (history.RetentionDays is not int days)
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        if (points.Length == 0)
            return Results.Ok(new { owners = Array.Empty<object>() });

        // Sample before locking. A release already in flight must finish before we
        // treat an open interval as evidence. Later mutations cannot predate now.
        var now = await sql.Ado.GetDateTimeAsync("SELECT UTC_TIMESTAMP(6)");
        var cutoff = now.AddDays(-days);
        var uids = points.Select(p => p.Uid).Distinct().ToArray();
        var transaction = await sql.Ado.UseTranAsync(async () =>
        {
            var active = await sql.Queryable<NfcTag>()
                .Where(t => uids.Contains(t.Uid))
                .TranLock(DbLockType.Wait)
                .ToListAsync(ct);
            var current = active.ToDictionary(t => t.Uid);

            // Bind values separately. Only ordinal numbers enter the SQL text.
            var parameters = new List<SugarParameter>();
            var selects = new List<string>();
            for (var i = 0; i < points.Length; i++)
            {
                parameters.Add(new SugarParameter($"@uid{i}", points[i].Uid));
                parameters.Add(new SugarParameter($"@at{i}", times[i]));
                selects.Add($"SELECT {i} AS Item, @uid{i} AS Uid, @at{i} AS Instant");
            }
            var closed = await sql.Ado.SqlQueryAsync<Match>($"""
                SELECT p.Item, c.UserId
                FROM ({string.Join(" UNION ALL ", selects)}) p
                JOIN NfcReleasedClaim c ON c.Uid = p.Uid
                  AND c.VerifiedFrom <= p.Instant AND p.Instant < c.ReleasedAt
                FOR UPDATE
                """, parameters.ToArray());
            var matches = closed.ToLookup(m => m.Item, m => m.UserId);
            var owners = points.Select((point, i) =>
            {
                var candidates = matches[i];
                if (current.TryGetValue(point.Uid, out var tag) && tag.VerifiedFrom >= tag.ClaimedAt
                    && tag.VerifiedFrom <= times[i])
                    candidates = candidates.Append(tag.UserId);
                // Even two intervals for the same user are conflicting evidence.
                Guid? owner = times[i] >= cutoff && times[i] <= now && candidates.Take(2).ToArray() is [var id]
                    && id != Guid.Empty ? id : null;
                return new { uid = point.Uid, at = point.At, user_id = owner };
            }).ToArray();
            return Results.Ok(new { owners });
        });
        if (!transaction.IsSuccess)
            throw transaction.ErrorException;
        return transaction.Data;
    }

    private sealed class Match
    {
        public int Item { get; set; }
        public Guid UserId { get; set; }
    }

    private static async Task<IResult> Claim(
        string uid,
        ClaimRequest request,
        ISqlSugarClient sql,
        CancellationToken ct
    )
    {
        if (!ValidUid(uid) || request.UserId == Guid.Empty)
            return Results.BadRequest();

        var id = Guid.NewGuid();
        var transaction = await sql.Ado.UseTranAsync(async () =>
        {
            if (!await sql.LockRowAsync<User>(request.UserId))
                return Results.NotFound();

            // The unique UID serializes claimants across instances. Hold the row until
            // we read the winning id and stored timestamp, even on a duplicate.
            ct.ThrowIfCancellationRequested();
            await sql.Ado.ExecuteCommandAsync(
                """
                INSERT INTO `NfcTag` (`Id`, `Uid`, `UserId`, `ClaimedAt`)
                VALUES (@id, @uid, @userId, UTC_TIMESTAMP(6))
                ON DUPLICATE KEY UPDATE `Id` = `Id`
                """,
                new { id, uid, userId = request.UserId }
            );
            // UTC_TIMESTAMP is fixed at statement start, including lock waits.
            // Replace the provisional timestamp only on a newly inserted row.
            await sql.Ado.ExecuteCommandAsync(
                """
                UPDATE NfcTag SET ClaimedAt = UTC_TIMESTAMP(6), VerifiedFrom = UTC_TIMESTAMP(6)
                WHERE Id = @id AND Uid = @uid
                """, new { id, uid });
            var tag = await sql.Queryable<NfcTag>()
                .Where(t => t.Uid == uid)
                .TranLock(DbLockType.Wait)
                .SingleAsync();
            var ours = tag.UserId == request.UserId;
            return Results.Ok(new
            {
                result = tag.Id == id ? "claimed" : ours ? "already_yours" : "taken",
                claimed_at = ours ? tag.ClaimedAt : (DateTimeOffset?)null,
            });
        });
        if (!transaction.IsSuccess)
            throw transaction.ErrorException;
        return transaction.Data;
    }

    private static async Task<IResult> Release(
        string uid,
        ReleaseRequest request,
        NfcHistory history,
        ISqlSugarClient sql,
        CancellationToken ct
    )
    {
        if (!ValidUid(uid) || request.OwnerId == Guid.Empty)
            return Results.BadRequest();

        var transaction = await sql.Ado.UseTranAsync(async () =>
        {
            var tag = await sql.Queryable<NfcTag>()
                .Where(t => t.Uid == uid)
                .TranLock(DbLockType.Wait)
                .SingleAsync();
            if (tag is null || tag.UserId != request.OwnerId)
                return Results.Ok(new { result = "not_owner" });

            if (history.RetentionDays.HasValue && tag.VerifiedFrom.HasValue)
            {
                var archived = await sql.Ado.ExecuteCommandAsync("""
                    INSERT INTO NfcReleasedClaim (Id, Uid, UserId, VerifiedFrom, ReleasedAt)
                    SELECT Id, Uid, UserId, VerifiedFrom, UTC_TIMESTAMP(6)
                    FROM NfcTag WHERE Id = @id AND VerifiedFrom <= UTC_TIMESTAMP(6)
                    """, new { id = tag.Id });
                if (archived != 1)
                    throw new InvalidOperationException("Invalid NFC release interval.");
            }
            var deleted = await sql.Deleteable<NfcTag>().Where(t => t.Id == tag.Id).ExecuteCommandAsync(ct);
            if (deleted != 1)
                throw new InvalidOperationException("Locked NFC claim disappeared.");
            return Results.Ok(new { result = "released" });
        });
        if (!transaction.IsSuccess)
            throw transaction.ErrorException;
        return transaction.Data;
    }

    private static async Task<IResult> Tokens(Guid userId, ISqlSugarClient sql, CancellationToken ct)
    {
        if (userId == Guid.Empty)
            return Results.BadRequest();

        var tokens = await sql.Queryable<NfcTag>()
            .Where(tag => tag.UserId == userId)
            .OrderBy(tag => tag.ClaimedAt)
            .OrderBy(tag => tag.Uid)
            .Select(tag => new { uid = tag.Uid, claimed_at = tag.ClaimedAt })
            .ToListAsync(ct);
        return Results.Ok(new { tokens });
    }
}
