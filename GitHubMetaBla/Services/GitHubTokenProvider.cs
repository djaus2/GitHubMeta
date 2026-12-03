using GitHubMetaLib;

namespace GitHubMetaBla.Services;

/// <summary>
/// Optional server-side PAT used only for the unattended startup refresh.
/// Order: GitHub:Token config (GitHubMetaLib user-secrets / env GitHub__Token) → GITHUB_TOKEN → encrypted DPAPI store (Windows). Nothing is saved.
/// </summary>
public sealed class GitHubTokenProvider(IConfiguration configuration)
{
    public TokenResolutionResult Resolve()
    {
        var configToken = configuration["GitHub:Token"]?.Trim();
        if (!string.IsNullOrWhiteSpace(configToken))
        {
            return new TokenResolutionResult(configToken, "Configuration");
        }

        return TrafficDataService.ResolveEnvironmentOrStoreToken();
    }
}
