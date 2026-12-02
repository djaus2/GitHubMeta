# GitHubMetaLib

Shared library for GitHubMeta host applications.

- NuGet package: https://www.nuget.org/packages/GitHubMetaLib

## Purpose

`GitHubMetaLib` centralizes reusable functionality used by `GitHubMetaConsole`, `GitHubMetaWPF`, and future apps in this solution.

## Features

- GitHub traffic API integration (views/clones)
- SQLite schema creation and migration
- Traffic sync and query services (`TrafficDataService`)
- Shared models and repository config loading
- Common repo/path helpers (`RepoEnvironment`)
- Secure PAT storage via DPAPI (`SecureTokenStore`)
- Shared user secrets store for apps (`GitHubMetaUserSecrets.Id`; `dotnet user-secrets set ... --project GitHubMetaLib`)

## Database location

- The SQLite database file is stored in the library project folder: `GitHubMetaLib\\github-traffics.db`.

## Token handling

Host apps supply the token initially (for example, via `GITHUB_TOKEN` or appsettings).

`GitHubMetaLib` can persist and load the PAT securely using Windows DPAPI:

- Encrypted store path: `%LocalAppData%/GitHubMetaLib/token.dat`
- Scope: `DataProtectionScope.CurrentUser`

## Quick example

```csharp
using GitHubMetaLib;

var repoRoot = RepoEnvironment.ResolveRepoRoot();
var dbPath = RepoEnvironment.GetDatabasePath(repoRoot);

var token = Environment.GetEnvironmentVariable("GITHUB_TOKEN")
		   ?? SecureTokenStore.LoadToken();

if (string.IsNullOrWhiteSpace(token))
{
	throw new InvalidOperationException("Token required.");
}

SecureTokenStore.SaveToken(token);

var service = new TrafficDataService(dbPath);
await service.EnsureSchemaAsync();

foreach (var repo in await service.GetRepositoryConfigsAsync())
{
	await service.SyncRepositoryAsync(repo, token);
}
```

## NuGet notes

This README is included in the NuGet package as package documentation.
