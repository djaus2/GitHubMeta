# GitHubMetaBla: Local vs Azure Deployment Guide

This guide summarizes how to run and deploy `GitHubMetaBla` locally and on Azure App Service, including the settings that differ.

Related: [Public visitor logging](public-visitor-logging.md)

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
- Optional for public-facing slots: `GitHub__LoginEnabled=false`

Do **not** rely on user secrets in Azure.

## Login toggle + domains behavior

`GitHub__LoginEnabled` is a single app setting value for the running app instance.

- The GitHub sign-in flow should be started from the **Azure published URL** (`*.azurewebsites.net`), not the custom domain URL.
- In this setup, the GitHub OAuth callback/login page mapping is valid for the published Azure host; using the custom domain for sign-in can fail or not complete correctly.

- If one App Service serves both the default Azure URL and a custom domain, both URLs use the same setting value.
- Result: with one deployment, login is either enabled on both hosts or disabled on both hosts.

`GitHub__LoginEnabled` controls whether the **Sign in** button is shown and whether `/signin` is allowed. Set it in App Service environment variables.

To have different login behavior per URL, use one of these approaches:

1. **Deployment slots** with slot-specific settings (Standard/Premium tiers only).
2. **Two separate App Services** (recommended on lower tiers like B1/D1 where slots are unavailable).
3. **Host-based logic in code** (advanced/custom behavior).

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
  - If sign-in was started from custom domain, retry from the Azure published URL.

- Site serves default page only:
  - Deployment did not copy app files; verify publish profile and Kudu content.

---

## 5) Operational recommendations

- Keep `SkipExtraFilesOnServer=false` until deployment flow is stable.
- Use separate OAuth app credentials for local vs hosted environments.
- For multi-slot deployments, mark slot-specific auth settings (`GitHub__ClientId`, `GitHub__ClientSecret`, `GitHub__LoginEnabled`) as **Deployment slot settings**.
- Note: deployment slots are not available on Basic/Shared tiers (for example B1/D1); use separate App Services if you need different per-host settings on those tiers.
- Keep Azure config in App Service settings (not in source-controlled appsettings for secrets).
- For scale-out/high-concurrency future needs, reassess SQLite strategy.
