# Shared Library Workflows (Console + WPF)

This document records the shared workflow changes moved into `GitHubMetaLib`.

## Summary

The following non-trivial cross-app workflows are now centralized in `GitHubMetaLib.TrafficDataService`:

1. Startup bootstrap pipeline
2. Repository sync orchestration
3. Token resolution strategy
4. Startup recent-data refresh policy

This reduces duplicated logic in `GitHubMetaConsole` and `GitHubMetaWPF`.

## 1) Startup bootstrap pipeline

**API:** `InitializeAsync(string startupReposPath)`

Behavior:
- Ensures database schema exists
- Loads current repositories from DB
- If DB has no repositories, loads `startup_repos.json`
- Seeds repository list into DB (owner/name validation + trimming)
- Returns counts in `StartupInitializationResult`

Result model:
- `InitialRepositoryCount`
- `SeededRepositoryCount`
- `FinalRepositoryCount`
- `StartupConfigRepositoryCount`
- `SeedAttempted`

## 2) Repository sync orchestration

**APIs:**
- `SyncAllRepositoriesAsync(string token, bool todayOnly = false, Action<RepoConfig>? onSyncingRepository = null)`
- `SyncRepositoriesAsync(IReadOnlyList<RepoConfig> repositories, string token, bool todayOnly = false, Action<RepoConfig>? onSyncingRepository = null)`

Behavior:
- Normalizes and validates token
- Iterates repositories and calls `SyncRepositoryAsync`
- Aggregates per-repository failures without failing entire batch
- Returns `SyncBatchResult` with success/failure counts and failure list

Result models:
- `SyncBatchResult`
- `SyncFailure`

## 3) Token resolution strategy

**API:** `ResolveEnvironmentOrStoreToken(string environmentVariableName = "GITHUB_TOKEN")`
(`ResolveCommandLineToken(args)` checks `--token`/`-t` first, then the same order.)

Resolution order:
1. Environment variable (`GITHUB_TOKEN` by default)
2. Secure token store (`SecureTokenStore`)

Behavior:
- Returns `TokenResolutionResult` (`Token`, `Source`, `HasToken`)
- Never persists the token; hosts call `SecureTokenStore.SaveToken` / `DeleteToken` on explicit user action

Related:
- `SecureTokenStore.SaveUser` / `LoadUser` / `DeleteUser`: encrypted GitHub username (`user.dat`)
- `GetAuthenticatedUserLoginAsync(string token)`: GitHub login that owns the PAT

## 4) Startup recent-data refresh policy

**API:** `EnsureRecentDataUpToDateAsync(string token, Action<RepoConfig, bool>? onSyncingRepository = null)`

Behavior:
- Validates token (or reports skipped)
- Loads configured repositories (or reports no repos)
- Checks whether all repos already contain today's row (`HasTrafficForDateAsync`)
- Chooses mode:
  - `todayOnly = true` when all repos have today
  - full reload otherwise
- Executes sync and returns `RecentDataRefreshResult`

Result model:
- `RecentDataRefreshResult`

## Notes

- This workflow centralization is intended to support direct project reference and NuGet package consumers consistently.
- README files only call out DB location change; this document holds the detailed workflow refactor notes.

## WPF app

### Manual repository refresh

If a repository appears stale and you want to force a fresh reload:

1. Select the repository in the WPF app.
2. Remove/Delete that repository from the app.
3. Add/select the same repository again.

This forces a fresh load for that repository because it is re-added and then scanned again.

## Build warnings caught and why they were fixed

### CA1416 (platform compatibility) in `GitHubMetaLib`

**What was caught**
- Build warnings in `TrafficDataService` for calls to:
  - `SecureTokenStore.SaveToken(...)`
  - `SecureTokenStore.LoadToken()`
- Warning: `CA1416` (call site reachable on all platforms, but API is Windows-only).

**Why it happened**
- `GitHubMetaLib` targets `net10.0` (cross-platform).
- `SecureTokenStore` uses Windows DPAPI and is marked Windows-only.
- New shared workflows (`ResolveEnvironmentOrStoreToken`, `EnsureRecentDataUpToDateAsync`) called token-store methods from cross-platform entry points.

**Fix applied**
- Added OS guards in `TrafficDataService`:
  - `LoadTokenIfSupported()`
- These wrappers call secure-store APIs only when `OperatingSystem.IsWindows()` is true.

**Reason for fixing (instead of ignoring)**
- Runtime would be fine on Windows, but the library is intended for NuGet reuse.
- Keeping CA1416 unresolved would leave platform-compatibility debt for non-Windows consumers and future CI/static analysis.
