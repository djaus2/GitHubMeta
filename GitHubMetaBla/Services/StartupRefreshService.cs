using GitHubMetaLib;

namespace GitHubMetaBla.Services;

/// <summary>
/// Creates/seeds the database on startup and, when a token is already configured, runs the incremental refresh.
/// </summary>
public sealed class StartupRefreshService(
    TrafficDataService service,
    GitHubMetaPaths paths,
    GitHubTokenProvider tokenProvider,
    TrafficSyncCoordinator coordinator,
    ILogger<StartupRefreshService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var init = await service.InitializeAsync(paths.StartupReposPath);
            logger.LogInformation("Database {Db}: {Count} repositories", paths.DatabasePath, init.FinalRepositoryCount);

            var token = tokenProvider.Resolve();
            if (token.HasToken && init.FinalRepositoryCount > 0)
            {
                await coordinator.RefreshRecentAsync(token.Token);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Startup initialisation failed");
        }
    }
}
