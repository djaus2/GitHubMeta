using System.Net.Http.Headers;
using System.Text.Json;

namespace GitHubMetaBla.Services;

public sealed record GitHubRepo(string Owner, string Name, bool IsPrivate, DateTime? LastModifiedUtc)
{
    public string FullName => $"{Owner}/{Name}";
}

/// <summary>
/// Lists the signed-in user's repositories that they can push to (GitHub traffic data requires push access).
/// </summary>
public sealed class GitHubRepoClient(IHttpClientFactory httpClientFactory)
{
    private const int PageSize = 100;
    private const int MaxPages = 20;

    public async Task<IReadOnlyList<GitHubRepo>> GetPushableRepositoriesAsync(string token, CancellationToken cancellationToken = default)
    {
        var client = httpClientFactory.CreateClient(GitHubAuth.HttpClientName);
        var repos = new List<GitHubRepo>();

        for (var page = 1; page <= MaxPages; page++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"user/repos?affiliation=owner,collaborator,organization_member&sort=full_name&per_page={PageSize}&page={page}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await client.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();

            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var count = 0;
            foreach (var repo in document.RootElement.EnumerateArray())
            {
                count++;
                if (repo.TryGetProperty("permissions", out var permissions)
                    && permissions.TryGetProperty("push", out var push)
                    && push.ValueKind == JsonValueKind.True)
                {
                    repos.Add(new GitHubRepo(
                        repo.GetProperty("owner").GetProperty("login").GetString() ?? "",
                        repo.GetProperty("name").GetString() ?? "",
                        repo.GetProperty("private").GetBoolean(),
                        LastModified(repo)));
                }
            }

            if (count < PageSize)
            {
                break;
            }
        }

        return repos;
    }

    /// <summary>The GitHub login the token belongs to, or null if GitHub rejects the token (revoked or expired).</summary>
    public async Task<string?> GetLoginAsync(string token, CancellationToken cancellationToken = default)
    {
        var client = httpClientFactory.CreateClient(GitHubAuth.HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, "user");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return document.RootElement.GetProperty("login").GetString();
    }

    private static DateTime? LastModified(JsonElement repo) =>
        repo.TryGetProperty("pushed_at", out var pushed) && pushed.ValueKind == JsonValueKind.String
            ? pushed.GetDateTime().ToUniversalTime()
            : null;
}
