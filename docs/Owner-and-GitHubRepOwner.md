# Repository owners (`GitHubRepOwner`)

Changes made on 2026-12-04 (GitHubMetaLib 1.9.1). The goal is to future-proof the database, particularly for the Blazor app, where repositories may belong to more than one GitHub user. Users of the three apps see no difference.

## What changed

| Table | Before | After |
|---|---|---|
| `GitHubRepOwner` | *(did not exist)* | New. One row per GitHub login (`Id`, `Login`, `Admin`). Logins are unique and case-insensitive. |
| `Repository` | `[User]` text column holding the login | `Owner` integer column referencing `GitHubRepOwner.Id` |
| `SyncRun` | No owner | New `Owner` column referencing `GitHubRepOwner.Id`: the owner of the repository that run synced |
| `ViewDay`, `CloneDay` | | Unchanged |

```sql
CREATE TABLE GitHubRepOwner (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Login TEXT NOT NULL COLLATE NOCASE,
    Admin INTEGER NOT NULL DEFAULT 0,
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
- **Case:** `djaus2` and `DJAUS2` are the same owner. Project names are case-insensitive too, so each repository is tracked only once per owner: adding `walkietalkie` when `WalkieTalkie` is tracked returns the existing repository. On first open, older databases have such duplicates merged into the lowest Id, which keeps its traffic and gains any days only the duplicate had. A `github-traffics.db.pre-dedupe.<timestamp>.bak` backup is written first, then a case-insensitive unique index stops new duplicates.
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

## Admin and sign-in (Blazor)

Added in GitHubMetaLib 1.9.9 (a pre-release of 2.0): the `Admin` column (0 or 1) on `GitHubRepOwner`.

- **One Admin:** at startup, `EnsureSchemaAsync` adds the column to older databases if it is missing. It then sets `Admin = 1` on the first owner (lowest `Id`, `djaus2` here) and `Admin = 0` on every other owner.
- **Owners only:** Blazor sign-in (GitHub MFA) is accepted only for logins already in `GitHubRepOwner`, Admin or not. Anyone else gets "not in this site's Owners list". `GitHub:AllowedUsers`, if set, still applies too.
- **First user:** if `GitHubRepOwner` is empty, the first person to sign in is added as owner 1 and becomes the Admin. This is a known weakness for a newly hosted site; seeding the database (for example from `startup_repos.json`) avoids it.
- **Admin adds owners:** only the Admin sees the **Owners** section on the Admin page, to add a GitHub login on request or remove one. An owner can only be removed if it has no tracked repositories or sync history. The Admin can't be removed.
- **Own repos only:** every signed-in owner, Admin included, sees and can track, untrack and sync only repositories under their own login. Tracking therefore never adds anyone else to the Owners list.
- **Library API:** `GetSignInOwnerAsync(login)`, `GetOwnersAsync()`, `AddOwnerAsync(login)` and `RemoveOwnerAsync(id)`, using the `RepoOwner(Id, Login, Admin)` record.
- **Existing sessions:** removing an owner doesn't end a session they already have open. It takes effect at their next sign-in.
- **Signing in as a new owner:** the owner's GitHub account must have 2FA turned on, and the browser must be signed in to GitHub as that account (use a private window or GitHub's **Switch account**). Otherwise sign-in is refused, or GitHub signs in the account it already has. See [Adding an owner and signing in as them](Running-the-apps.md#adding-an-owner-and-signing-in-as-them).

## Other changes the same day

- Work moved from the private Sportronics repository back to `djaus2/GitHubMeta` `main`. The README updates from the `blazor` branch were merged in.
- GitHubMetaLib 1.9.1 was published to NuGet (`GitHubMetaLib/tag.ps1`, tag `v1.9.1`).
