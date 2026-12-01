using GitHubMetaLib;

var repoRoot = RepoEnvironment.ResolveRepoRoot();
var startupReposFile = RepoEnvironment.GetStartupReposPath(repoRoot);
var appSettingsPath = Path.Combine(repoRoot, "GitHubMetaConsole", "appsettings.json");

var tokenResolution = TrafficDataService.ResolveToken(appSettingsPath);
if (!tokenResolution.HasToken)
{
    Console.WriteLine("GitHub token is required. Set GITHUB_TOKEN or GitHub:Token in GitHubMetaConsole/appsettings.json.");
    return;
}

var token = tokenResolution.Token!;

var service = TrafficDataService.CreateForRepoRoot(repoRoot);
var initResult = await service.InitializeAsync(startupReposFile);
if (initResult.SeedAttempted)
{
    Console.WriteLine(initResult.StartupConfigRepositoryCount == 0
        ? "First run: no repositories found in startup_repos.json."
        : "First run: seeded repositories from startup_repos.json.");
}

if (initResult.FinalRepositoryCount == 0)
{
    Console.WriteLine("No repositories configured in the database.");
    Console.WriteLine("On first run, set startup_repos.json before starting the app.");
    return;
}

var syncResult = await service.SyncAllRepositoriesAsync(token, onSyncingRepository: repo =>
{
    Console.WriteLine($"Syncing {repo.Owner}/{repo.Name}...");
});

foreach (var failure in syncResult.Failures)
{
    Console.WriteLine($"Failed {failure.Repository}: {failure.Message}");
}

Console.WriteLine(syncResult.Succeeded
    ? "Sync completed successfully."
    : "Sync completed with failures.");
