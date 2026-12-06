# GitHubMetaBla: Local vs Azure Deployment Guide

This guide summarizes how to run and deploy `GitHubMetaBla` locally and on Azure App Service, including the settings that differ.

## 1) Local development

## Build/reference mode

`GitHubMetaBla.csproj` is set up to prefer local library source when available:

- If `..\GitHubMetaLib\GitHubMetaLib.csproj` exists: uses `ProjectReference`.
- Otherwise: falls back to NuGet `PackageReference`.

This supports source-level debugging during local development.

## OAuth configuration (local)

Use user secrets in development:

```powershell
dotnet user-secrets set "GitHub:ClientId" "<client-id>" --project .\GitHubMetaLib\GitHubMetaLib.csproj
dotnet user-secrets set "GitHub:ClientSecret" "<client-secret>" --project .\GitHubMetaLib\GitHubMetaLib.csproj
```

Typical local callback URL:

- `http://localhost:5050/signin-github` (or your configured local port)

## SQLite database path (local)

By default, local runs use the configured path logic in `GitHubMetaPaths`.

If running in-repo, DB typically resolves to:

- `GitHubMetaLib\github-traffics.db`

---

## 2) Azure App Service deployment

## Publish profile

Current successful deployment behavior used:

- `GitHubMetaBla/Properties/PublishProfiles/GitHubMetaBla - Web Deploy.pubxml`
- `<SkipExtraFilesOnServer>false</SkipExtraFilesOnServer>`

This helps avoid stale content and ensures clean server replacement during troubleshooting/stabilization.

## OAuth configuration (Azure)

Set these in App Service **Configuration / Environment variables**:

- `GitHub__ClientId`
- `GitHub__ClientSecret`

Do **not** rely on user secrets in Azure.

## OAuth callback URL (Azure)

GitHub OAuth app callback must exactly match hosted URL:

- `https://<your-app>.azurewebsites.net/signin-github`

Common failure: `redirect_uri is not associated with this application` means callback mismatch.

## SQLite database path (Azure)

Set App Service environment variable:

- `GitHubMeta__DatabasePath`

For **Windows App Service** (current setup), use:

- `D:\home\data\github-traffics.db`

For **Linux App Service**, use:

- `/home/data/github-traffics.db`

---

## 3) Verification checklist

After publish, verify deployment in Kudu:

- `C:\home\site\wwwroot` contains:
  - `GitHubMetaBla.dll`
  - `GitHubMetaLib.dll`
  - `Microsoft.Data.Sqlite.dll`
  - `SQLitePCLRaw.*`
  - `web.config`

If `wwwroot` only has `hostingstart.html`, app content was not deployed.

---

## 4) Troubleshooting quick map

- `CS0246` types from `GitHubMetaLib` during publish:
  - Check reference condition/fallback in `GitHubMetaBla.csproj`.
  - Rebuild then republish.

- App says GitHub sign-in is not configured:
  - Missing/incorrect `GitHub__ClientId` / `GitHub__ClientSecret` in Azure settings.

- GitHub OAuth redirect error:
  - Callback URL mismatch in GitHub OAuth app.

- Site serves default page only:
  - Deployment did not copy app files; verify publish profile and Kudu content.

---

## 5) Operational recommendations

- Keep `SkipExtraFilesOnServer=false` until deployment flow is stable.
- Use separate OAuth app credentials for local vs hosted environments.
- Keep Azure config in App Service settings (not in source-controlled appsettings for secrets).
- For scale-out/high-concurrency future needs, reassess SQLite strategy.
