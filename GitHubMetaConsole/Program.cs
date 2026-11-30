using GitHubMetaLib;

var repoRoot = RepoEnvironment.ResolveRepoRoot();
var dbFile = RepoEnvironment.GetDatabasePath(repoRoot);
var startupReposFile = RepoEnvironment.GetStartupReposPath(repoRoot);
var appSettingsPath = Path.Combine(repoRoot, "GitHubMetaConsole", "appsettings.json");
var isFirstRun = !File.Exists(dbFile);

var token = Environment.GetEnvironmentVariable("GITHUB_TOKEN");
token ??= AppSettingsLoader.LoadGitHubToken(appSettingsPath);
token ??= SecureTokenStore.LoadToken();
if (string.IsNullOrWhiteSpace(token))
{
    Console.WriteLine("GitHub token is required. Set GITHUB_TOKEN or GitHub:Token in GitHubMetaConsole/appsettings.json.");
    return;
}

SecureTokenStore.SaveToken(token);

var service = new TrafficDataService(dbFile);
await service.EnsureSchemaAsync();

if (isFirstRun)
{
    var startupRepos = await ReposConfigLoader.LoadAsync(startupReposFile);
    foreach (var repo in startupRepos.Repositories)
    {
        if (string.IsNullOrWhiteSpace(repo.Owner) || string.IsNullOrWhiteSpace(repo.Name))
        {
            continue;
        }

        await service.AddOrGetRepositoryAsync(repo.Owner.Trim(), repo.Name.Trim());
    }

    Console.WriteLine(startupRepos.Repositories.Count == 0
        ? "First run: no repositories found in startup_repos.json."
        : "First run: seeded repositories from startup_repos.json.");
}

var repositories = await service.GetRepositoryConfigsAsync();
if (repositories.Count == 0)
{
    Console.WriteLine("No repositories configured in the database.");
    Console.WriteLine("On first run, set startup_repos.json before starting the app.");
    return;
}

var errors = new List<string>();
foreach (var repo in repositories)
{
    try
    {
        await service.SyncRepositoryAsync(repo, token);
        Console.WriteLine($"Synced {repo.Owner}/{repo.Name}");
    }
    catch (Exception ex)
    {
        var message = $"{repo.Owner}/{repo.Name}: {ex.Message}";
        errors.Add(message);
        Console.WriteLine($"Failed {message}");
    }
}

Console.WriteLine(errors.Count == 0
    ? "Sync completed successfully."
    : "Sync completed with failures.");
