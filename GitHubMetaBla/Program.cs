using GitHubMetaBla.Components;
using GitHubMetaBla.Services;
using GitHubMetaLib;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddUserSecrets(GitHubMetaUserSecrets.Id);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddHttpClient(GitHubAuth.HttpClientName, GitHubAuth.ConfigureClient);
builder.Services.AddSingleton<GitHubSessionStore>();
builder.Services.AddSingleton<GitHubRepoClient>();
builder.Services.AddGitHubAuthentication(builder.Configuration);
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

var paths = GitHubMetaPaths.Resolve(builder.Configuration, builder.Environment);
builder.Services.AddSingleton(paths);
builder.Services.AddSingleton(new TrafficDataService(paths.DatabasePath));
builder.Services.AddSingleton<TrafficSyncCoordinator>();
builder.Services.AddHostedService<StartupRefreshService>();
builder.Services.AddDataProtection().SetApplicationName("GitHubMetaBla");
builder.Services.AddSingleton<RefreshTokenProtector>();
builder.Services.AddSingleton<PeriodicRefreshService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<PeriodicRefreshService>());

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();

app.Use(async (context, next) =>
{
    if (IsPublicHtmlRequest(context))
    {
        var service = context.RequestServices.GetRequiredService<TrafficDataService>();
        var remoteIp = ResolveClientIp(context);
        if (!string.IsNullOrWhiteSpace(remoteIp))
        {
            await service.LogPublicVisitAsync(DateTime.UtcNow, remoteIp, context.Request.Path.Value);
        }
    }

    await next();
});

app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapGet("/signin", (string? returnUrl, GitHubAuthSettings settings) =>
{
    if (!settings.LoginEnabled)
    {
        return Results.LocalRedirect("~/login?error=disabled");
    }

    return settings.IsConfigured
        ? Results.Challenge(new AuthenticationProperties { RedirectUri = GitHubAuth.SafeReturnUrl(returnUrl) }, [GitHubAuth.Scheme])
        : Results.LocalRedirect("~/login");
});

app.MapPost("/logout", async (HttpContext context, GitHubSessionStore sessions) =>
{
    sessions.Remove(context.User);
    await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.LocalRedirect("~/");
});

app.Run();

static bool IsPublicHtmlRequest(HttpContext context)
{
    if (!HttpMethods.IsGet(context.Request.Method))
    {
        return false;
    }

    if (context.User.Identity?.IsAuthenticated == true)
    {
        return false;
    }

    var path = context.Request.Path.Value ?? string.Empty;
    if (path.StartsWith("/_framework", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/_blazor", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/css", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/js", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/favicon", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/signin", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/logout", StringComparison.OrdinalIgnoreCase))
    {
        return false;
    }

    var acceptHeader = context.Request.Headers.Accept.ToString();
    return acceptHeader.Contains("text/html", StringComparison.OrdinalIgnoreCase);
}

static string? ResolveClientIp(HttpContext context)
{
    if (context.Request.Headers.TryGetValue("X-Forwarded-For", out var forwardedFor))
    {
        var first = forwardedFor.ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(first))
        {
            return first;
        }
    }

    return context.Connection.RemoteIpAddress?.ToString();
}
