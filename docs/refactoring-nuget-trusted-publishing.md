# Refactoring: NuGet Trusted Publishing for GitHubMetaLib

This workflow publishes `GitHubMetaLib` to NuGet.org using Trusted Publishing (OIDC), without storing a NuGet API key in GitHub secrets.

Published package: https://www.nuget.org/packages/GitHubMetaLib

## Workflow file

- `.github/workflows/publish-githubmetalib.yml`

## Trigger modes

- Manual run (`workflow_dispatch`)
- Tag push matching `githubmetalib-v*`

## Required NuGet.org setup

In NuGet.org Trusted Publishing settings for package `GitHubMetaLib`, configure publisher to trust:

- Repository: `djaus2/GithHubMeta`
- Workflow file: `.github/workflows/publish-githubmetalib.yml`
- (Optional but recommended) branch/tag constraints matching your release process

## Notes

- The workflow grants `id-token: write` permission, required for OIDC token exchange.
- No `NUGET_API_KEY` secret is required for trusted publishing.
- The package is packed from `GitHubMetaLib/GitHubMetaLib.csproj`.
