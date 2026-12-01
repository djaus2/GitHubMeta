# Refactoring: Shared GitHubMetaLib extraction

This document summarizes the refactoring that moved shared cross-app functionality into a reusable C# library.

## Scope

- Introduced a new shared library project: `GitHubMetaLib`.
- Published NuGet package: https://www.nuget.org/packages/GitHubMetaLib
- Moved shared GitHub traffic API access and SQLite database access into the library.
- Moved shared models and common file/environment helpers into the library.
- Updated both host apps (`GitHubMetaConsole`, `GitHubMetaWPF`) to use the shared library.

## Shared library contents

`GitHubMetaLib` now owns these reusable parts:

- `TrafficDataService`
  - schema creation/migration
  - GitHub traffic API calls (views/clones)
  - repository sync logic
  - query methods for rows, totals, and repository lists
- Shared models
  - `RepoConfig`, `ReposConfig`, `TrafficDay`, `DailyTrafficRow`, `TrafficTotals`, and related records
- `ReposConfigLoader`
  - load/save startup repository configuration JSON
- `RepoEnvironment`
  - repository root detection and shared path helpers
- `AppSettingsLoader`
  - reads `GitHub:Token` from host app `appsettings.json`
- `SecureTokenStore`
  - encrypts/decrypts PAT values using DPAPI (`ProtectedData`) with `CurrentUser` scope
  - persists encrypted token at `%LocalAppData%/GitHubMetaLib/token.dat`
  - migrates legacy token data from older WPF/Console locations

## Host app responsibility

Per the refactoring preference, PAT ownership stays with each host app:

- `GitHubMetaConsole/appsettings.json`
- `GitHubMetaWPF/appsettings.json`

The shared library does not store or manage PAT persistence.

## Refactoring updates (today)

- Updated token flow so host apps still provide PAT initially, while persistence is handled by `GitHubMetaLib`.
- Hosts now resolve token in this order:
  1. `GITHUB_TOKEN`
  2. Host `appsettings.json` (`GitHub:Token`)
  3. `SecureTokenStore.LoadToken()`
- On successful resolution/entry, hosts call `SecureTokenStore.SaveToken(...)` to store PAT encrypted.
- Fixed appsettings handling so blank `GitHub:Token` is treated as missing and correctly falls back to encrypted library storage.

## Notes

- Existing startup refresh behavior in WPF remains in place:
  - if today exists for all repos: startup refreshes today only
  - otherwise: startup does a full reload
- Manual refresh still performs full reload.
