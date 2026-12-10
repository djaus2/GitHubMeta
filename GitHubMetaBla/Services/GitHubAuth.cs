using GitHubMetaLib;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OAuth;

namespace GitHubMetaBla.Services;

public sealed class GitHubAuthSettings
{
    public const string DefaultScopes = "read:user repo";

    public string ClientId { get; init; } = "";

    public string ClientSecret { get; init; } = "";

    public string Scopes { get; init; } = DefaultScopes;

    public bool LoginEnabled { get; init; } = true;

    public IReadOnlySet<string> AllowedUsers { get; init; } = new HashSet<string>();

    public bool IsConfigured => ClientId.Length > 0 && ClientSecret.Length > 0;

    public static GitHubAuthSettings From(IConfiguration configuration) => new()
    {
        ClientId = configuration["GitHub:ClientId"]?.Trim() ?? "",
        ClientSecret = configuration["GitHub:ClientSecret"]?.Trim() ?? "",
        Scopes = string.IsNullOrWhiteSpace(configuration["GitHub:Scopes"]) ? DefaultScopes : configuration["GitHub:Scopes"]!,
        LoginEnabled = !bool.TryParse(configuration["GitHub:LoginEnabled"], out var loginEnabled) || loginEnabled,
        AllowedUsers = (configuration["GitHub:AllowedUsers"] ?? "")
            .Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase)
    };
}

public sealed class GitHubSignInException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>
/// GitHub OAuth sign-in. GitHub performs the login (including MFA); only accounts with two-factor
/// authentication enabled, that are in the Owners list (GitHubRepOwner), and (optionally) listed in GitHub:AllowedUsers are accepted.
/// The first sign-in to an empty database becomes the first owner (Admin). Admin owners get the Admin role.
/// The OAuth token stays in server memory (<see cref="GitHubSessionStore"/>); the cookie holds only identity claims.
/// </summary>
public static class GitHubAuth
{
    public const string Scheme = "GitHub";
    public const string HttpClientName = "GitHub";
    public const string CallbackPath = "/signin-github";
    public const string AdminRole = "Admin";

    public static void ConfigureClient(HttpClient client)
    {
        client.BaseAddress = new Uri("https://api.github.com/");
        client.DefaultRequestHeaders.UserAgent.ParseAdd("GitHubMetaBla");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
    }

    public static string SafeReturnUrl(string? url) =>
        !string.IsNullOrEmpty(url) && url.StartsWith('/') && !url.StartsWith("//") && !url.StartsWith("/\\")
            ? url
            : "/admin";

    public static IServiceCollection AddGitHubAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = GitHubAuthSettings.From(configuration);
        services.AddSingleton(settings);

        var auth = services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.LoginPath = "/login";
                options.AccessDeniedPath = "/login";
                options.Cookie.Name = "GitHubMetaBla.Auth";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.ExpireTimeSpan = TimeSpan.FromHours(8);
                options.SlidingExpiration = true;
                options.Events.OnValidatePrincipal = async context =>
                {
                    var store = context.HttpContext.RequestServices.GetRequiredService<GitHubSessionStore>();
                    if (store.GetToken(context.Principal) is null)
                    {
                        context.RejectPrincipal();
                        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    }
                };
            });

        if (settings.IsConfigured)
        {
            auth.AddOAuth(Scheme, options =>
            {
                options.ClientId = settings.ClientId;
                options.ClientSecret = settings.ClientSecret;
                options.CallbackPath = CallbackPath;
                options.AuthorizationEndpoint = "https://github.com/login/oauth/authorize";
                options.TokenEndpoint = "https://github.com/login/oauth/access_token";
                options.UserInformationEndpoint = "https://api.github.com/user";
                foreach (var scope in settings.Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    options.Scope.Add(scope);
                }

                options.Events.OnCreatingTicket = context => OnCreatingTicketAsync(context, settings);
                options.Events.OnRemoteFailure = context =>
                {
                    var code = (context.Failure as GitHubSignInException ?? context.Failure?.InnerException as GitHubSignInException)?.Code ?? "failed";
                    context.Response.Redirect($"/login?error={code}");
                    context.HandleResponse();
                    return Task.CompletedTask;
                };
            });
        }

        return services;
    }

    private static async Task OnCreatingTicketAsync(OAuthCreatingTicketContext context, GitHubAuthSettings settings)
    {
        var client = context.HttpContext.RequestServices.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, "user");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.AccessToken);
        using var response = await client.SendAsync(request, context.HttpContext.RequestAborted);
        response.EnsureSuccessStatusCode();

        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(context.HttpContext.RequestAborted));
        var user = document.RootElement;
        var login = user.GetProperty("login").GetString() ?? "";
        var id = user.GetProperty("id").GetInt64().ToString();

        if (!user.TryGetProperty("two_factor_authentication", out var twoFactor) || twoFactor.ValueKind != JsonValueKind.True)
        {
            throw new GitHubSignInException("mfa", $"GitHub account {login} does not have two-factor authentication enabled.");
        }

        if (settings.AllowedUsers.Count > 0 && !settings.AllowedUsers.Contains(login))
        {
            throw new GitHubSignInException("notallowed", $"GitHub account {login} is not in GitHub:AllowedUsers.");
        }

        var data = context.HttpContext.RequestServices.GetRequiredService<TrafficDataService>();
        var owner = await data.GetSignInOwnerAsync(login)
            ?? throw new GitHubSignInException("notowner", $"GitHub account {login} is not in the Owners list.");

        var identity = context.Identity!;
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, id));
        identity.AddClaim(new Claim(ClaimTypes.Name, login));
        if (owner.Admin)
        {
            identity.AddClaim(new Claim(ClaimTypes.Role, AdminRole));
        }

        context.HttpContext.RequestServices.GetRequiredService<GitHubSessionStore>().SetToken(id, context.AccessToken!);

        // GitHub keeps only the latest tokens per user and app, so renew a saved background-refresh token on each sign-in.
        if ((await data.GetOwnerRefreshTokensAsync()).Any(t => string.Equals(t.Login, login, StringComparison.OrdinalIgnoreCase)))
        {
            var protector = context.HttpContext.RequestServices.GetRequiredService<RefreshTokenProtector>();
            await data.SaveOwnerRefreshTokenAsync(login, protector.Protect(context.AccessToken!));
        }
    }
}
