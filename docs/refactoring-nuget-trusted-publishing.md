# Refactoring: NuGet Trusted Publishing for GitHubMeatLib

This workflow publishes `GitHubMeatLib` to NuGet.org using Trusted Publishing (OIDC), without storing a NuGet API key in GitHub secrets.

## Workflow file

- `.github/workflows/publish-githubmeatlib.yml`

## Trigger modes

- Manual run (`workflow_dispatch`)
- Tag push matching `githubmeatlib-v*`

## Required NuGet.org setup

In NuGet.org Trusted Publishing settings for package `GitHubMeatLib`, configure publisher to trust:

- Repository: `djaus2/GithHubMeta`
- Workflow file: `.github/workflows/publish-githubmeatlib.yml`
- (Optional but recommended) branch/tag constraints matching your release process

## Notes

- The workflow grants `id-token: write` permission, required for OIDC token exchange.
- No `NUGET_API_KEY` secret is required for trusted publishing.
- The package is packed from `GitHubMetaLib/GitHubMetaLib.csproj`.
