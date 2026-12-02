using GitHubMetaLib;

namespace GitHubMetaBla.Services;

public sealed record GitHubMetaPaths(string DatabasePath, string StartupReposPath)
{
    public static GitHubMetaPaths Resolve(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var repoRoot = RepoEnvironment.ResolveRepoRoot();
        var inRepo = Directory.Exists(Path.Combine(repoRoot, ".git"));
        var dataDir = Path.Combine(environment.ContentRootPath, "App_Data");

        var dbPath = configuration["GitHubMeta:DatabasePath"];
        if (string.IsNullOrWhiteSpace(dbPath))
        {
            dbPath = inRepo
                ? RepoEnvironment.GetDatabasePath(repoRoot)
                : Path.Combine(dataDir, "github-traffics.db");
        }

        var reposPath = configuration["GitHubMeta:StartupReposPath"];
        if (string.IsNullOrWhiteSpace(reposPath))
        {
            reposPath = inRepo
                ? RepoEnvironment.GetStartupReposPath(repoRoot)
                : Path.Combine(environment.ContentRootPath, "startup_repos.json");
        }

        return new GitHubMetaPaths(Path.GetFullPath(dbPath), Path.GetFullPath(reposPath));
    }
}
