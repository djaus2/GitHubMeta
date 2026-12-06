# Azure App Service Publish Troubleshooting (GitHubMetaBla + GitHubMetaLib)

## Context

Blazor app (`GitHubMetaBla`) was being published to Azure App Service from Visual Studio (Web Deploy). Publish appeared to run, but Azure showed default placeholder content and the app did not start as expected.

## Symptoms observed

- Azure site showed default `hostingstart.html` behavior.
- Kudu `C:\home\site\wwwroot` initially contained only `hostingstart.html`.
- Publish output in Visual Studio showed build/publish inconsistencies at times.
- Compile-time errors appeared during publish attempts such as `CS0246` for `GitHubMetaLib` types (`TrafficDataService`, `RepoConfig`, etc.).

## Root causes

1. **Publish profile deployment behavior**
   - `SkipExtraFilesOnServer` was set to `true` in the publish profile.
   - This can leave stale server content and make troubleshooting harder when deployment state is inconsistent.

2. **Reference resolution sensitivity during publish**
   - `GitHubMetaBla` needed a reliable fallback between local lib source and NuGet package reference.
   - Conditioning only on build configuration (`Debug`/`Release`) can fail in some publish flows if configuration naming/behavior differs.

3. **Azure runtime path assumptions**
   - App Service target is Windows in this case, so Linux-style DB paths (`/home/...`) are incorrect for this host.

## What fixed it

### 1) Make publish deployment fully replace server content

In:

`GitHubMetaBla/Properties/PublishProfiles/GitHubMetaBla - Web Deploy.pubxml`

set:

```xml
<SkipExtraFilesOnServer>false</SkipExtraFilesOnServer>
```

This forced a cleaner deployment outcome and removed stale-content ambiguity.

### 2) Use robust project/package fallback for `GitHubMetaLib`

In `GitHubMetaBla.csproj`, use existence-based conditions:

- If local `..\GitHubMetaLib\GitHubMetaLib.csproj` exists => use `ProjectReference`.
- Otherwise => use `PackageReference`.

This makes local dev/publish more resilient.

### 3) Set correct SQLite path for Windows App Service

In Azure App Service configuration:

- `GitHubMeta__DatabasePath = D:\home\data\github-traffics.db`

(Use `/home/...` only on Linux App Service.)

## Verification steps that confirmed success

1. Publish succeeded.
2. Kudu showed deployed app content in `C:\home\site\wwwroot`, including:
   - `GitHubMetaBla.dll`
   - `GitHubMetaLib.dll`
   - `Microsoft.Data.Sqlite.dll`
   - `SQLitePCLRaw.*`
   - `web.config`
3. Site started correctly.
4. New clean SQLite DB behavior was observed as expected.

## Cleanup / hardening after recovery

1. **Decide deploy mode going forward**
   - Keep `SkipExtraFilesOnServer=false` while stabilizing deployments.
   - Later, if desired, switch back to `true` for incremental deploy speed.

2. **Keep reference strategy intentional**
   - Existence-based fallback is reliable for local source vs NuGet usage.
   - Document this for contributors.

3. **Record environment-specific DB path**
   - Windows App Service: `D:\home\data\github-traffics.db`
   - Linux App Service: `/home/data/github-traffics.db`

4. **Post-deploy smoke check (recommended)**
   - Kudu file check (`wwwroot` contains app + lib dlls)
   - App startup check
   - Basic data load/sync check

## Quick checklist for future incidents

- [ ] Confirm publish profile target is correct App Service.
- [ ] Confirm `SkipExtraFilesOnServer` behavior matches troubleshooting needs.
- [ ] Confirm `GitHubMetaLib` reference resolves (project or package).
- [ ] Confirm App Service OS and matching DB path setting.
- [ ] Confirm deployed files in Kudu `wwwroot`.
- [ ] Confirm app starts and reads/writes SQLite DB.
