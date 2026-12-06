using GitHubMetaBla.Components;
using GitHubMetaBla.Services;
using GitHubMetaLib;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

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

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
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
