# GitHubMeta

Console, WPF and Blazor apps to collect and view GitHub traffic data stored in SQLite database. There is now an underlying lib project that handles all GitHub intercation that is shared between the 3 and and any future related apps. There is a Nuget version of the lib as well: [GitHubMetaLib](https://www.nuget.org/packages/GitHubMetaLib)

>***Ps:*** There is now an Azure implementation of the Blazor app [GuitHubMetaBla](https://githubmetabla.sportronics.com.au/) with a custom omain. See [docs/local-vs-azure-deployment.md](docs/local-vs-azure-deployment.md) for details.

## Latest

> Blazor app now has an optional refresh timer.

## Run

1. Update `repos.json` with YOUR repositories to monitor.
2. Run console sync app: `dotnet run --project .\\GitHubMetaConsole\\GitHubMetaConsole.csproj`.
3. Run WPF viewer app: `dotnet run --project .\\GitHubMetaWPF\\GitHubMetaWPF.csproj`.
4. Provide a GitHub token with access to repository traffic data.
   - 4.0 *See below for GitHub PAT access.*
      - 4.1 Console app checks, in order: `--token <pat>` command-line argument, `GITHUB_TOKEN` environment variable, then the lib's encrypted DPAPI store (shared with WPF; save once with `GitHubMetaConsole --save-token`, which prompts with hidden input). A command-line or environment PAT is used for that run only and is never stored. No GitHub sign-in/MFA is involved.
      - 4.1a WPF app checks `GITHUB_TOKEN` (used, never stored), then the lib's encrypted store. Type a PAT into the token box and click **Save** to store it encrypted; **Load** fills the box from the encrypted store (ignoring `GITHUB_TOKEN`) if a PAT is saved; **Delete** removes the saved PAT and clears the box. Syncing never saves the PAT. The **GitHub user** box has its own **Save**/**Delete** (also stored encrypted) and shows whether the PAT belongs to that user.
      - 4.1b Blazor app (`GitHubMetaBla`): no PAT. Sign in with GitHub (MFA); the temporary sign-in token is held in server memory only, unless the owner allows periodic background refresh (then it is saved encrypted on the server until they stop it).
      - Full details: [docs/PAT-and-tokens.md](docs/PAT-and-tokens.md)
   - 4.2 With the WPF you can add and remove repositories including associated data.
5. ***Nb:*** Both apps share the same startup json file `startup_repos.json`. The generated database `github-traffics.db` is now stored under `GitHubMetaLib\`.

## Latest

**GitHubMetaLib 2.1.0:** Blazor periodic background refresh. The Admin turns it on and sets the hours between refreshes on the Admin page; it covers the tracked repos of every owner who clicks **Allow** (their sign-in token is then saved encrypted on the server, and **Stop and delete my saved token** removes it). See the [Blazor README](GitHubMetaBla/README.md#periodic-background-refresh).

**GitHubMetaLib 1.9.11 (pre-release of 2.0):** Blazor is multi-user: sign-in is limited to the Owners list, the first owner is the only Admin and adds other owners, and each owner can only sync their own repos. The public dashboard has an **Owner** menu, and both Blazor and WPF have a **Totals** option that adds up all listed repos. See [docs/Running-the-apps.md](docs/Running-the-apps.md)

**Repository owners (GitHubMetaLib 1.9.1):** the database has a new `GitHubRepOwner` table (one row per GitHub login, currently `djaus2`). `Repository.Owner` and `SyncRun.Owner` now reference it instead of storing the login as text. Existing databases are upgraded automatically, with a backup made first, and the apps look and behave the same. `GitHubRepOwner.Admin` marks the first owner as the Admin. Blazor sign-in is limited to owners in that list, only the Admin can add owners, and each owner can only update their own repos. Details: [docs/Owner-and-GitHubRepOwner.md](docs/Owner-and-GitHubRepOwner.md)

**Running the apps:** Console and WPF are single-user (your PAT, your PC). Blazor is multi-user: public visitors see the dashboard, and each listed owner signs in with GitHub MFA and syncs only their own repos. See [docs/Running-the-apps.md](docs/Running-the-apps.md)

Debug version uses local code for the Lib whereas the Release version uses the Nuget package *(both apps)*.

```cs
  <ItemGroup Condition="'$(Configuration)' == 'Debug'">
    <ProjectReference Include="..\GitHubMetaLib\GitHubMetaLib.csproj" />
  </ItemGroup>

  <ItemGroup Condition="'$(Configuration)' == 'Release'">
    <PackageReference Include="GitHubMetaLib" />
  </ItemGroup>
```

## Refactoring architecture

- Shared cross-app functionality is extracted to `GitHubMetaLib`.
  - NuGet package: <https://www.nuget.org/packages/GitHubMetaLib>
- WPF currently demonstrates **optional NuGet consumption** of `GitHubMetaLib`.
  - In `GitHubMetaWPF.csproj`, the local `ProjectReference` is left commented out, and a `PackageReference` to `GitHubMetaLib` is used.
- Central package versioning is managed in `Directory.Packages.props` (CPM), including the `GitHubMetaLib` package version used by WPF.
- `GitHubMetaLib` contains:
  - GitHub traffic API access
  - SQLite schema/data access (`TrafficDataService`)
  - Shared models and configuration loaders
  - Common environment/path helpers
- Token handling:
  - Host apps resolve the PAT from `GITHUB_TOKEN` (never persisted), then `SecureTokenStore` (DPAPI, `CurrentUser`)
  - The PAT is only saved by an explicit user action: WPF **Save** button or `GitHubMetaConsole --save-token`
- `GitHubMetaWPF` uses `GITHUB_TOKEN` or the encrypted store, with **Save**/**Delete** buttons. `GitHubMetaConsole` uses `--token`, `GITHUB_TOKEN` (neither persisted), or the encrypted store.
- The shared library reads host-provided tokens and manages encrypted token storage.

## GitHub PAT access

- Recommended: **classic PAT** with `repo` scope.
- If all monitored repositories are public, `public_repo` may be enough.
- Token user must have at least **push/write** access to each monitored repository to read traffic endpoints.
- Fine-grained tokens may return `403 Resource not accessible by personal access token` for traffic APIs.

![classic.png](Images/classic.png)  
***... Use a Classic PAT***
<br />

![classic2.png](Images/classic2.png)  
***...Set PAT scope to `repo` as is required for traffic API access.***

PowerShell example for Console App:

```PS
$env:GITHUB_TOKEN="ghp_your_classic_pat_here"
dotnet run --project .\GitHubMetaConsole\GitHubMetaConsole.csproj

# or pass it for one run only
dotnet run --project .\GitHubMetaConsole\GitHubMetaConsole.csproj -- --token ghp_your_classic_pat_here

# show command-line options
dotnet run --project .\GitHubMetaConsole\GitHubMetaConsole.csproj -- --help

# or save it once, encrypted (prompts for the PAT)
dotnet run --project .\GitHubMetaConsole\GitHubMetaConsole.csproj -- --save-token
```

Data is stored in `github-traffics.db` using entities:

- This file is now in the shared library project `GitHubMetaLib\github-traffics.db` and is used by both apps.
- GitHubRepOwner (GitHub owner logins, e.g. `djaus2`)
- Repository (`Owner` references GitHubRepOwner, plus `ProjectName`)
- ViewDay (day index table)
- CloneDay (references day index and stores clones + views metrics)
- SyncRun (one row per repository sync; `Owner` references GitHubRepOwner)

Older databases (with a text `User` column on Repository) are upgraded automatically the first time an app opens them; a backup `github-traffics.db.pre-owner.<timestamp>.bak` is written alongside first. Older app builds (anything using GitHubMetaLib 1.9.0 or earlier) cannot read an upgraded database. See [docs/Owner-and-GitHubRepOwner.md](docs/Owner-and-GitHubRepOwner.md).

> Note: There is a sample database `github-traffics_sample.db`.  
When you first run the app it will create `GitHubMetaLib\github-traffics.db` and populate it with the repositories in `startup_repos.json`. The app will then collect traffic data for each repository and store it in the database.

## Date range notes

- Default range is the last **14 days including today** (`today - 13` through `today`).
- Date pickers enforce a valid range at all times (`From <= To`).
  - If `From` is set after `To`, `To` is moved to match `From`.
  - If `To` is set before `From`, `From` is moved to match `To`.
- The daily table is filtered to the selected date range.
- Summary totals (clones/views and uniques) are calculated only for the selected date range.
- On startup, repositories are conditionally refreshed:
  - If **today's row already exists** for all configured repositories, startup performs a **today-only refresh**.
  - If **today is missing** for any repository, startup performs a **full reload**.
- Manual sync/refresh always performs a **full reload**.
- When a new repository is added to the list, it is immediately refreshed to collect traffic data for the last 14 days.
- *Remember: GitHub traffic data is only available for the last 14 days, but earlier data is preserved by this app.*

## WPF dashboard notes

- Dashboard has three display modes:
  - **Clones**: line chart for clones and unique cloners
  - **Views**: line chart for views and unique viewers
  - **Table**: daily rows in a grid
- Hovering over a chart point shows a popup with:
  - Date label
  - Metric value(s)
  - Highlight marker for the nearest point
- The table includes all dates in the selected range (including days with zero values), so the **To** date is always represented.
- Detailed guide: [docs/WPF-dashboard.md](docs/WPF-dashboard.md)

## Deployment notes

- Local vs Azure deployment guide: [docs/local-vs-azure-deployment.md](docs/local-vs-azure-deployment.md)
- Azure publish troubleshooting history: [docs/azure-blazor-publish-troubleshooting.md](docs/azure-blazor-publish-troubleshooting.md)
- Public visitor logging details: [docs/public-visitor-logging.md](docs/public-visitor-logging.md)
