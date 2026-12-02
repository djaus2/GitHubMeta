using GitHubMetaLib;

namespace GitHubMetaBla.Services;

/// <summary>
/// Optional server-side PAT used only for the unattended startup refresh.
/// Order: GitHub:Token config (GitHubMetaLib user-secrets / env GitHub__Token) → GitHubMetaLib resolution (GITHUB_TOKEN, DPAPI store on Windows).
/// </summary>
public sealed class GitHubTokenProvider(IConfiguration configuration, IWebHostEnvironment environment)
{
    public TokenResolutionResult Resolve()
    {
        var configToken = configuration["GitHub:Token"]?.Trim();
        if (!string.IsNullOrWhiteSpace(configToken))
        {
            return new TokenResolutionResult(configToken, "Configuration");
        }

        var appSettingsPath = Path.Combine(environment.ContentRootPath, "appsettings.json");
        return TrafficDataService.ResolveToken(appSettingsPath);
    }
}
