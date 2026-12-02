using System.Collections.Concurrent;
using System.Security.Claims;

namespace GitHubMetaBla.Services;

/// <summary>
/// Holds signed-in users' GitHub OAuth tokens in server memory only, keyed by GitHub user id.
/// A server restart clears it, which forces users to sign in again.
/// </summary>
public sealed class GitHubSessionStore
{
    private readonly ConcurrentDictionary<string, string> _tokens = new();

    public void SetToken(string userId, string token) => _tokens[userId] = token;

    public string? GetToken(ClaimsPrincipal? user) =>
        UserId(user) is { } id && _tokens.TryGetValue(id, out var token) ? token : null;

    public void Remove(ClaimsPrincipal? user)
    {
        if (UserId(user) is { } id)
        {
            _tokens.TryRemove(id, out _);
        }
    }

    private static string? UserId(ClaimsPrincipal? user) => user?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
}
