using GitHubMetaLib;

namespace GitHubMetaBla.Services;

/// <summary>
/// When the admin turns it on, syncs the tracked repos of every owner who allows background refresh,
/// every <see cref="RefreshSchedule.IntervalHours"/> hours, using that owner's saved (encrypted) sign-in token.
/// Each owner's token is only used for their own repos. A token GitHub rejects is deleted.
/// </summary>
public sealed class PeriodicRefreshService(
    TrafficDataService service,
    TrafficSyncCoordinator coordinator,
    GitHubRepoClient repoClient,
    RefreshTokenProtector protector,
    ILogger<PeriodicRefreshService> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(1);
    private readonly SemaphoreSlim _running = new(1, 1);

    public bool IsRunning => _running.CurrentCount == 0;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CheckInterval);
        do
        {
            try
            {
                var schedule = await service.GetRefreshScheduleAsync();
                if (schedule.NextRunUtc is { } next && next <= DateTime.UtcNow)
                {
                    await RunAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Periodic refresh check failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Runs one refresh now and returns a one-line summary (also saved as the last result).</summary>
    public async Task<string> RunAsync(CancellationToken cancellationToken = default)
    {
        if (!await _running.WaitAsync(0, cancellationToken))
        {
            return "A background refresh is already running.";
        }

        var startedUtc = DateTime.UtcNow;
        string summary;
        try
        {
            summary = await RefreshAllOwnersAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Periodic refresh failed");
            summary = $"Failed: {ex.Message}";
        }
        finally
        {
            _running.Release();
        }

        await service.SetRefreshLastRunAsync(startedUtc, summary);
        logger.LogInformation("Periodic refresh: {Summary}", summary);
        return summary;
    }

    private async Task<string> RefreshAllOwnersAsync(CancellationToken cancellationToken)
    {
        var repos = await service.GetRepositoryConfigsAsync();
        var results = new List<string>();
        foreach (var owner in await service.GetOwnerRefreshTokensAsync())
        {
            var mine = repos.Where(r => string.Equals(r.Owner, owner.Login, StringComparison.OrdinalIgnoreCase)).ToList();
            if (mine.Count == 0)
            {
                results.Add($"{owner.Login}: no tracked repos");
                continue;
            }

            var token = protector.Unprotect(owner.ProtectedToken);
            var login = token is null ? null : await repoClient.GetLoginAsync(token, cancellationToken);
            if (token is null || !string.Equals(login, owner.Login, StringComparison.OrdinalIgnoreCase))
            {
                await service.DeleteOwnerRefreshTokenAsync(owner.Login);
                results.Add($"{owner.Login}: saved token no longer works and was deleted (sign in and allow again)");
                continue;
            }

            var result = await coordinator.SyncAsync(mine, token, waitForTurn: true, cancellationToken);
            results.Add(result is null
                ? $"{owner.Login}: sync failed"
                : $"{owner.Login}: {result.SucceededRepositories}/{result.TotalRepositories} repos");
        }

        return results.Count == 0 ? "No owners allow background refresh." : string.Join("; ", results);
    }
}
