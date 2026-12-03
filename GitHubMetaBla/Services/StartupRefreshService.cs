using GitHubMetaLib;

namespace GitHubMetaBla.Services;

/// <summary>
/// Creates/seeds the database on startup. No GitHub calls: new data only comes from a signed-in user's sync.
/// </summary>
public sealed class StartupRefreshService(
    TrafficDataService service,
    GitHubMetaPaths paths,
    ILogger<StartupRefreshService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var init = await service.InitializeAsync(paths.StartupReposPath);
            logger.LogInformation("Database {Db}: {Count} repositories", paths.DatabasePath, init.FinalRepositoryCount);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Startup initialisation failed");
        }
    }
}
