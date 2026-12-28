using SqlSugar;

namespace GeeksHackingPortal.Api.Entities;

[SugarIndex("UX_NfcTag_Uid", nameof(Uid), OrderByType.Asc, IsUnique = true)]
[SugarIndex("IX_NfcTag_UserId", nameof(UserId), OrderByType.Asc)]
public class NfcTag
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    [SugarColumn(Length = 20)]
    public string Uid { get; set; } = null!;

    public Guid UserId { get; set; }

    [SugarColumn(ColumnDataType = "datetime(6)")]
    public DateTimeOffset ClaimedAt { get; set; }

    [SugarColumn(ColumnDataType = "datetime(6)", IsNullable = true)]
    public DateTimeOffset? VerifiedFrom { get; set; }

    [Navigate(NavigateType.ManyToOne, nameof(UserId))]
    public User User { get; set; } = null!;
}
