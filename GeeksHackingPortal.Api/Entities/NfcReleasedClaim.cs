using SqlSugar;

namespace GeeksHackingPortal.Api.Entities;

[SugarIndex("IX_NfcReleasedClaim_Uid_End", nameof(Uid), OrderByType.Asc, nameof(ReleasedAt), OrderByType.Asc)]
[SugarIndex("IX_NfcReleasedClaim_End", nameof(ReleasedAt), OrderByType.Asc)]
public class NfcReleasedClaim
{
    // Preserve the claim identity even when the same user reclaims the UID.
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    [SugarColumn(Length = 20)]
    public string Uid { get; set; } = null!;

    public Guid UserId { get; set; }

    [SugarColumn(ColumnDataType = "datetime(6)")]
    public DateTimeOffset VerifiedFrom { get; set; }

    [SugarColumn(ColumnDataType = "datetime(6)")]
    public DateTimeOffset ReleasedAt { get; set; }
}
