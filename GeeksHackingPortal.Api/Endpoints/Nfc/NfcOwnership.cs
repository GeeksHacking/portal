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
        ISqlSugarClient sql,
        CancellationToken ct
    )
    {
        if (!ValidUid(uid) || request.OwnerId == Guid.Empty)
            return Results.BadRequest();

        var deleted = await sql.Deleteable<NfcTag>()
            .Where(tag => tag.Uid == uid && tag.UserId == request.OwnerId)
            .ExecuteCommandAsync(ct);
        return Results.Ok(new { result = deleted == 1 ? "released" : "not_owner" });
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
