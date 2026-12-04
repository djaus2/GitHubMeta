# Repository owners (`GitHubRepOwner`)

Changes made on 2026-12-04 (GitHubMetaLib 1.9.1). The goal is to future-proof the database, particularly for the Blazor app, where repositories may belong to more than one GitHub user. Users of the three apps see no difference.

## What changed

| Table | Before | After |
|---|---|---|
| `GitHubRepOwner` | *(did not exist)* | New. One row per GitHub login (`Id`, `Login`). Logins are unique and case-insensitive. |
| `Repository` | `[User]` text column holding the login | `Owner` integer column referencing `GitHubRepOwner.Id` |
| `SyncRun` | No owner | New `Owner` column referencing `GitHubRepOwner.Id`: the owner of the repository that run synced |
| `ViewDay`, `CloneDay` | | Unchanged |

```sql
CREATE TABLE GitHubRepOwner (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Login TEXT NOT NULL COLLATE NOCASE,
    UNIQUE(Login)
);

CREATE TABLE Repository (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Owner INTEGER NOT NULL,
    ProjectName TEXT NOT NULL,
    UNIQUE(Owner, ProjectName),
    FOREIGN KEY (Owner) REFERENCES GitHubRepOwner(Id)
);

CREATE TABLE SyncRun (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Owner INTEGER NOT NULL,
    StartedUtc TEXT NOT NULL,
    CompletedUtc TEXT,
    Status TEXT NOT NULL,
    ErrorMessage TEXT,
    FOREIGN KEY (Owner) REFERENCES GitHubRepOwner(Id)
);
```

## How `Owner` is used

All database access is in `GitHubMetaLib/TrafficDataService.cs`, so the Console, WPF and Blazor apps needed no code changes.

- **Adding a repository** (`AddOrGetRepositoryAsync`, startup `startup_repos.json`, WPF Add, Blazor Track): the owner login is looked up in `GitHubRepOwner`, and added if new. Its `Id` is then stored in `Repository.Owner`.
- **Syncing** (`SyncRepositoryAsync`): each new `SyncRun` row records the `Owner` of the repository being synced.
- **Reading** (`GetRepositoriesAsync`, `GetRepositoryConfigsAsync`, `HasTrafficForDateAsync`): queries join `Repository` to `GitHubRepOwner`. They still return the owner as a login string (`RepoConfig.Owner`, and names such as `djaus2/Drafts`), so the public API is unchanged.
- **Case:** `djaus2` and `DJAUS2` are the same owner. Project names are still case-sensitive, so `WalkieTalkie` and `walkietalkie` remain separate repositories.
- **Removing a repository** deletes the repository and its traffic rows. The owner row is kept.

## Automatic migration of existing databases

The first time any app built with GitHubMetaLib 1.9.1 or later opens an older database, `EnsureSchemaAsync` upgrades it once:

1. It detects the old schema by the `[User]` column on `Repository`. If that column is absent, nothing happens.
2. It writes a backup next to the database: `github-traffics.db.pre-owner.<yyyyMMddHHmmss>.bak`. Git ignores these files.
3. In a single transaction it:
   - fills `GitHubRepOwner` from the distinct `[User]` values,
   - rebuilds `Repository` with `Owner`, keeping every repository `Id` so all `CloneDay` rows stay linked,
   - rebuilds `SyncRun` with `Owner`, keeping every `Id`. The owner comes from the repository whose traffic that run wrote, otherwise the first owner.
4. It runs `PRAGMA foreign_key_check`. If that fails, the transaction is rolled back and the database is left unchanged.

On the local database this produced one owner, `djaus2` (Id 1). All 6 repositories and all existing sync runs now reference it, and the traffic totals are unchanged.

To undo the migration, stop the apps and copy the `.pre-owner.*.bak` file back over `github-traffics.db`.

## Compatibility

- **Older builds can't read a migrated database.** That includes apps using GitHubMetaLib 1.9.0 or earlier, whose queries use `Repository.[User]`.
- **Release builds now use 1.9.1.** `Directory.Packages.props` references GitHubMetaLib 1.9.1 from nuget.org, and Debug builds use the local project.
- **A hosted Blazor server has its own database.** It is migrated the same way the first time the new build starts.

## Future use

Owner is currently stored, not used for filtering. It provides the basis for:

- showing or syncing only the signed-in GitHub user's repositories in the Blazor app,
- reporting which owner each sync run was for.

## Other changes the same day

- Work moved from the private Sportronics repository back to `djaus2/GitHubMeta` `main`. The README updates from the `blazor` branch were merged in.
- GitHubMetaLib 1.9.1 was published to NuGet (`GitHubMetaLib/tag.ps1`, tag `v1.9.1`).
