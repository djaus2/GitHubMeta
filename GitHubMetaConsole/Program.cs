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

var useDeviceAuth = args.Any(a => string.Equals(a, "--device-auth", StringComparison.OrdinalIgnoreCase));

string? token;
string tokenSource;

if (useDeviceAuth)
{
    var clientId = ResolveOAuthClientId(args);
    if (string.IsNullOrWhiteSpace(clientId))
    {
        Console.Write("Enter GitHub OAuth Client ID for device login: ");
        clientId = Console.ReadLine()?.Trim();
    }

    if (string.IsNullOrWhiteSpace(clientId))
    {
        Console.WriteLine("GitHub OAuth Client ID is required for --device-auth.");
        return;
    }

    token = await GitHubDeviceFlowAuthenticator.AuthenticateAsync(clientId);
    tokenSource = "DeviceAuth";
}
else
{
    var tokenResolution = TrafficDataService.ResolveCommandLineToken(args);
    if (!tokenResolution.HasToken)
    {
        Console.WriteLine("GitHub token is required. Use one of (in order):");
        Console.WriteLine("  --token <pat>");
        Console.WriteLine("  GITHUB_TOKEN environment variable");
        Console.WriteLine("  Encrypted store (save once with: GitHubMetaConsole --save-token)");
        Console.WriteLine("  --device-auth (interactive GitHub login with MFA)");
        Console.WriteLine("Run with --help for details.");
        return;
    }

    token = tokenResolution.Token!;
    tokenSource = tokenResolution.Source;
}

if (string.IsNullOrWhiteSpace(token))
{
    Console.WriteLine("Failed to get a GitHub access token.");
    return;
}

Console.WriteLine($"Using GitHub token from {tokenSource}.");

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
              --device-auth   Interactive GitHub OAuth device login (supports MFA in browser).
              --client-id <id> GitHub OAuth app client ID for --device-auth.
              --save-token    Prompt for a PAT (hidden input) and save it to the encrypted store, then exit.
          -h, -?, --help      Show this help and exit.

        PAT lookup order:
          1. --token <pat>
          2. GITHUB_TOKEN environment variable (not saved)
          3. Encrypted GitHubMetaLib store (Windows DPAPI, shared with GitHubMetaWPF)

        Examples:
          GitHubMetaConsole
          GitHubMetaConsole --token ghp_xxx
          GitHubMetaConsole --device-auth --client-id Iv1_xxx
          GitHubMetaConsole --save-token
          dotnet run --project GitHubMetaConsole -- --help
        """);
}

static string? ResolveOAuthClientId(IReadOnlyList<string> args)
{
    for (var i = 0; i < args.Count; i++)
    {
        var arg = args[i];
        if (arg.StartsWith("--client-id=", StringComparison.OrdinalIgnoreCase))
        {
            return arg["--client-id=".Length..].Trim();
        }

        if (string.Equals(arg, "--client-id", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
        {
            return args[i + 1].Trim();
        }
    }

    return Environment.GetEnvironmentVariable("GITHUB_OAUTH_CLIENT_ID")?.Trim()
           ?? Environment.GetEnvironmentVariable("GITHUB_CLIENT_ID")?.Trim();
}
