using GitHubMetaLib;

if (args.Any(a => a is "-h" or "-?" or "/?" || string.Equals(a, "--help", StringComparison.OrdinalIgnoreCase)))
{
    PrintHelp();
    return;
}

if (args.Any(a => string.Equals(a, "--save-token", StringComparison.OrdinalIgnoreCase)))
{
    SaveToken();
    return;
}

var repoRoot = RepoEnvironment.ResolveRepoRoot();
var startupReposFile = RepoEnvironment.GetStartupReposPath(repoRoot);

var tokenResolution = TrafficDataService.ResolveCommandLineToken(args);
if (!tokenResolution.HasToken)
{
    Console.WriteLine("GitHub token is required. Use one of (in order):");
    Console.WriteLine("  --token <pat>");
    Console.WriteLine("  GITHUB_TOKEN environment variable");
    Console.WriteLine("  Encrypted store (save once with: GitHubMetaConsole --save-token)");
    Console.WriteLine("Run with --help for details.");
    return;
}

Console.WriteLine($"Using GitHub token from {tokenResolution.Source}.");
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

static void SaveToken()
{
    if (!OperatingSystem.IsWindows())
    {
        Console.WriteLine("--save-token uses Windows DPAPI encryption and is only supported on Windows.");
        return;
    }

    Console.Write("GitHub PAT (input hidden): ");
    var token = ReadHidden().Trim();
    if (token.Length == 0)
    {
        Console.WriteLine("No token entered; nothing saved.");
        return;
    }

    SecureTokenStore.SaveToken(token);
    Console.WriteLine("Token saved to the encrypted GitHubMetaLib store.");
}

static string ReadHidden()
{
    if (Console.IsInputRedirected)
    {
        return Console.ReadLine() ?? "";
    }

    var buffer = new System.Text.StringBuilder();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter)
        {
            Console.WriteLine();
            return buffer.ToString();
        }

        if (key.Key == ConsoleKey.Backspace)
        {
            if (buffer.Length > 0)
            {
                buffer.Length--;
            }
        }
        else if (!char.IsControl(key.KeyChar))
        {
            buffer.Append(key.KeyChar);
        }
    }
}

static void PrintHelp()
{
    Console.WriteLine("""
        GitHubMetaConsole - sync GitHub traffic (clones/views) for tracked repositories into the shared database.

        Usage:
          GitHubMetaConsole [options]

        Options:
          -t, --token <pat>   GitHub PAT for this run only (not saved).
              --save-token    Prompt for a PAT (hidden input) and save it to the encrypted store, then exit.
          -h, -?, --help      Show this help and exit.

        PAT lookup order:
          1. --token <pat>
          2. GITHUB_TOKEN environment variable (not saved)
          3. Encrypted GitHubMetaLib store (Windows DPAPI, shared with GitHubMetaWPF)

        Examples:
          GitHubMetaConsole
          GitHubMetaConsole --token ghp_xxx
          GitHubMetaConsole --save-token
          dotnet run --project GitHubMetaConsole -- --help
        """);
}
