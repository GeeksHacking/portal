using SqlSugar;

namespace GeeksHackingPortal.Api.Endpoints.Nfc;

public sealed record NfcHistory(int? RetentionDays)
{
    public static NfcHistory FromConfiguration(IConfiguration configuration)
    {
        var days = configuration.GetValue<int?>("Nfc:RetentionDays");
        if (days is <= 0 || days > (DateTime.UtcNow - new DateTime(1000, 1, 1)).Days)
            throw new InvalidOperationException("Nfc:RetentionDays must be positive and within the database date range.");
        return new(days);
    }
}

public sealed class NfcHistoryCleanup(
    ISqlSugarClient sql, NfcHistory history, ILogger<NfcHistoryCleanup> logger
) : BackgroundService
{
    public Task<int> DeleteExpiredBatchAsync() =>
        history.RetentionDays is int days
            ? sql.Ado.ExecuteCommandAsync("""
                DELETE FROM NfcReleasedClaim
                WHERE ReleasedAt <= DATE_SUB(UTC_TIMESTAMP(6), INTERVAL @days DAY)
                ORDER BY ReleasedAt LIMIT 1000
                """, new { days })
            : Task.FromResult(0);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!history.RetentionDays.HasValue)
            return;

        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                while (!stoppingToken.IsCancellationRequested && await DeleteExpiredBatchAsync() == 1000)
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "NFC history cleanup failed. Retrying next hour.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
