using System.Text.Json;

namespace GitHubMetaLib;

public static class AppSettingsLoader
{
    public static string? LoadGitHubToken(string appSettingsPath)
    {
        if (!File.Exists(appSettingsPath))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(appSettingsPath);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("GitHub", out var gitHub)
                && gitHub.ValueKind == JsonValueKind.Object
                && gitHub.TryGetProperty("Token", out var token)
                && token.ValueKind == JsonValueKind.String)
            {
                var value = token.GetString()?.Trim();
                return string.IsNullOrWhiteSpace(value) ? null : value;
            }
        }
        catch
        {
            return null;
        }

        return null;
    }
}
