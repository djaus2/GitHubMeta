using System.Text.Json;
using System.Text.Json.Serialization;

namespace GitHubMetaLib;

public static class GitHubDeviceFlowAuthenticator
{
    public static async Task<string?> AuthenticateAsync(string clientId, CancellationToken cancellationToken = default)
    {
        using var authClient = new HttpClient
        {
            BaseAddress = new Uri("https://github.com/")
        };

        authClient.DefaultRequestHeaders.Add("User-Agent", "GitHubMetaConsole");
        authClient.DefaultRequestHeaders.Add("Accept", "application/json");

        using var startContent = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["scope"] = "repo"
        });

        using var startResponse = await authClient.PostAsync("login/device/code", startContent, cancellationToken);
        var startBody = await startResponse.Content.ReadAsStringAsync(cancellationToken);

        if (!startResponse.IsSuccessStatusCode)
        {
            Console.WriteLine($"Failed to start GitHub device login: {(int)startResponse.StatusCode} {startBody}");
            return null;
        }

        var start = JsonSerializer.Deserialize<DeviceCodeResponse>(startBody, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (start is null || string.IsNullOrWhiteSpace(start.DeviceCode) || string.IsNullOrWhiteSpace(start.UserCode))
        {
            Console.WriteLine("GitHub device login initialization returned invalid response.");
            return null;
        }

        Console.WriteLine("Interactive GitHub login required.");
        Console.WriteLine($"Open: {start.VerificationUri}");
        Console.WriteLine($"Enter code: {start.UserCode}");
        Console.WriteLine("Complete sign-in (including MFA if prompted), then return here.");

        var expiresAt = DateTimeOffset.UtcNow.AddSeconds(start.ExpiresIn);
        var intervalSeconds = Math.Max(1, start.Interval);

        while (DateTimeOffset.UtcNow < expiresAt)
        {
            await Task.Delay(TimeSpan.FromSeconds(intervalSeconds), cancellationToken);

            using var pollContent = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = clientId,
                ["device_code"] = start.DeviceCode,
                ["grant_type"] = "urn:ietf:params:oauth:grant-type:device_code"
            });

            using var pollResponse = await authClient.PostAsync("login/oauth/access_token", pollContent, cancellationToken);
            var pollBody = await pollResponse.Content.ReadAsStringAsync(cancellationToken);

            if (!pollResponse.IsSuccessStatusCode)
            {
                Console.WriteLine($"GitHub device login polling failed: {(int)pollResponse.StatusCode} {pollBody}");
                return null;
            }

            var token = JsonSerializer.Deserialize<DeviceTokenResponse>(pollBody, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (!string.IsNullOrWhiteSpace(token?.AccessToken))
            {
                Console.WriteLine("GitHub authentication successful.");
                return token.AccessToken;
            }

            switch (token?.Error)
            {
                case "authorization_pending":
                    continue;
                case "slow_down":
                    intervalSeconds += 5;
                    continue;
                case "expired_token":
                    Console.WriteLine("Device login code expired. Start login again.");
                    return null;
                case "access_denied":
                    Console.WriteLine("GitHub device login was denied.");
                    return null;
                default:
                    Console.WriteLine($"GitHub device login failed: {token?.Error ?? "unknown_error"} {token?.ErrorDescription ?? string.Empty}".Trim());
                    return null;
            }
        }

        Console.WriteLine("Device login timed out.");
        return null;
    }

    private sealed record DeviceCodeResponse(
        [property: JsonPropertyName("device_code")] string DeviceCode,
        [property: JsonPropertyName("user_code")] string UserCode,
        [property: JsonPropertyName("verification_uri")] string VerificationUri,
        [property: JsonPropertyName("expires_in")] int ExpiresIn,
        [property: JsonPropertyName("interval")] int Interval);

    private sealed record DeviceTokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("token_type")] string? TokenType,
        [property: JsonPropertyName("scope")] string? Scope,
        [property: JsonPropertyName("error")] string? Error,
        [property: JsonPropertyName("error_description")] string? ErrorDescription);
}
