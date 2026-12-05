# GitHubMetaLib

Shared library for GitHubMeta host applications.

- NuGet package: <https://www.nuget.org/packages/GitHubMetaLib>

## Purpose

`GitHubMetaLib` centralizes reusable functionality used by `GitHubMetaConsole`, `GitHubMetaWPF`, `GitHubMetaBla` *(Blazor)* and any future apps in this solution.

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

## Repository owners

Since 1.9.1, owner logins are stored once in a `GitHubRepOwner` table (`Id`, case-insensitive unique `Login`). `Repository.Owner` and `SyncRun.Owner` reference `GitHubRepOwner.Id`. The public API is unchanged: methods still take and return the owner as a login string (`RepoConfig.Owner`). `EnsureSchemaAsync` upgrades older databases (text `Repository.[User]`) once, after writing a `github-traffics.db.pre-owner.<timestamp>.bak` backup. Versions 1.9.0 and earlier cannot read an upgraded database. Since 1.9.9, `GitHubRepOwner.Admin` is set for the first owner only, and the other owners are not Admin. The owner methods are `GetSignInOwnerAsync`, `GetOwnersAsync`, `AddOwnerAsync` and `RemoveOwnerAsync`, which return `RepoOwner(Id, Login, Admin)`. A repository is tracked only once per owner, whatever the case of its name; older duplicates are merged on first open, after a `pre-dedupe` backup. Details: [docs/Owner-and-GitHubRepOwner.md](https://github.com/djaus2/GitHubMeta/blob/main/docs/Owner-and-GitHubRepOwner.md)

## Admin

As indicated, the first user to login *(via GitHub MFA)* is the Admin. The Admin can add/remove other owners, and remove repositories from the database. The Admin can also delete the token and user login from the encrypted store, which will force a re-login.

## Token handling

Host apps resolve the token with `TrafficDataService.ResolveEnvironmentOrStoreToken()` (`GITHUB_TOKEN`, then the encrypted store) and save it only on explicit user action (`SecureTokenStore.SaveToken` / `DeleteToken`). Sync methods never persist the token.

`GitHubMetaLib` can persist and load the PAT securely using Windows DPAPI:

- Encrypted store path: `%LocalAppData%/GitHubMetaLib/token.dat`
- Scope: `DataProtectionScope.CurrentUser`
- `SecureTokenStore.DeleteToken()` also removes legacy copies so they are not migrated back.
- The GitHub username can be stored the same way: `SaveUser` / `LoadUser` / `DeleteUser` (`%LocalAppData%/GitHubMetaLib/user.dat`).
- `TrafficDataService.GetAuthenticatedUserLoginAsync(token)` returns the GitHub login that owns a PAT (`GET /user`).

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
