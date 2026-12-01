namespace GitHubMetaLib;

public static class RepoEnvironment
{
    public static string ResolveRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (Directory.Exists(Path.Combine(current.FullName, ".git")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        return Directory.GetCurrentDirectory();
    }

    public static string GetDatabasePath(string repoRoot) => Path.Combine(repoRoot, "GitHubMetaLib", "github-traffics.db");

    public static string GetStartupReposPath(string repoRoot) => Path.Combine(repoRoot, "startup_repos.json");
}
