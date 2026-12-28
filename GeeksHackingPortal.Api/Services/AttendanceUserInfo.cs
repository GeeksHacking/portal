using System.Security.Claims;
using GeeksHackingPortal.Api.Entities;
using OpenIddict.Abstractions;
using SqlSugar;

namespace GeeksHackingPortal.Api.Services;

internal static class AttendanceUserInfo
{
    public const string Scope = "attendance";
    public const string ClientClaim = "portal_attendance_client";

    public static bool IsApproved(ClaimsPrincipal principal, IConfiguration configuration)
    {
        var clientId = principal.GetClaim(ClientClaim);
        return principal.HasScope(Scope)
            && principal.HasScope(OpenIddictConstants.Scopes.OpenId)
            && !string.IsNullOrEmpty(clientId)
            && configuration.GetSection("OpenIddict:AttendanceClients")
                .Get<string[]>()?.Contains(clientId, StringComparer.Ordinal) == true;
    }

    public static async Task<IEnumerable<object>> ReadAsync(
        ISqlSugarClient sql, Guid userId, CancellationToken ct
    )
    {
        var visits = await sql.Queryable<VenueCheckIn>()
            .InnerJoin<ActivityRegistration>((v, r) =>
                v.ActivityRegistrationId == r.Id && v.ActivityId == r.ActivityId)
            .Where((v, r) => r.UserId == userId)
            .GroupBy((v, r) => v.ActivityId)
            .Select((v, r) => new
            {
                v.ActivityId,
                FirstCheckIn = SqlFunc.AggregateMin(v.CheckInTime),
            })
            .ToListAsync(ct);

        return visits.Select(v => new
        {
            event_id = v.ActivityId,
            first_checked_in_at = v.FirstCheckIn.ToUniversalTime(),
        });
    }
}
