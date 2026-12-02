using GitHubMetaLib;

namespace GitHubMetaBla.Services;

/// <summary>
/// Serialises GitHub sync operations and notifies viewers when data changes.
/// </summary>
public sealed class TrafficSyncCoordinator(TrafficDataService service, ILogger<TrafficSyncCoordinator> logger)
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public bool IsBusy => _gate.CurrentCount == 0;

    public string Status { get; private set; } = "Ready.";

    public DateTime? LastSyncUtc { get; private set; }

    public event Action? DataChanged;

    public event Action? StatusChanged;

    public Task<SyncBatchResult?> SyncAsync(IReadOnlyList<RepoConfig> repositories, string? token) =>
        RunAsync(token, t => service.SyncRepositoriesAsync(repositories, t, onSyncingRepository: r => SetStatus($"Syncing {r}...")));

    public async Task<SyncBatchResult?> RefreshRecentAsync(string? token)
    {
        RecentDataRefreshResult? result = null;
        await RunAsync(token, async t =>
        {
            result = await service.EnsureRecentDataUpToDateAsync(t, (r, todayOnly) =>
                SetStatus(todayOnly ? $"Refreshing today for {r}..." : $"Reloading all data for {r}..."));
            return result.SyncResult ?? new SyncBatchResult(0, 0, []);
        });

        return result?.SyncResult;
    }

    public async Task AddRepositoryAsync(string owner, string name)
    {
        await service.AddOrGetRepositoryAsync(owner, name);
        DataChanged?.Invoke();
    }

    public async Task RemoveRepositoryAsync(long id)
    {
        await service.RemoveRepositoryAsync(id);
        DataChanged?.Invoke();
    }

    private async Task<SyncBatchResult?> RunAsync(string? token, Func<string, Task<SyncBatchResult>> operation)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            SetStatus("GitHub token is required.");
            return null;
        }

        if (!await _gate.WaitAsync(0))
        {
            SetStatus("A sync is already running.");
            return null;
        }

        try
        {
            var result = await operation(token);
            if (result.SucceededRepositories > 0)
            {
                LastSyncUtc = DateTime.UtcNow;
            }

            SetStatus(result.TotalRepositories == 0
                ? "No repositories to sync."
                : result.Succeeded
                    ? $"Sync completed ({result.SucceededRepositories} repo(s))."
                    : $"Sync completed with {result.Failures.Count} failure(s).");
            return result;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Sync failed");
            SetStatus($"Sync failed: {ex.Message}");
            return null;
        }
        finally
        {
            _gate.Release();
            DataChanged?.Invoke();
        }
    }

    private void SetStatus(string status)
    {
        Status = status;
        StatusChanged?.Invoke();
    }
}
