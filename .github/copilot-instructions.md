# Copilot Instructions

## Project Guidelines

- User prefers upgrade documentation artifacts to be mirrored under docs/upgrades/scenarios in addition to the canonical .github/upgrades/scenarios location.
- In markdown documents, always include a blank line after headings (`#` through `######`). This applies to both generated and edited documentation files.
- Extract shared/common functionality, including GitHub API access, database access, and other reusable components, into a reusable C# library named GitHubMetaLib for both current apps and future apps in this series. The library should securely save the PAT (Personal Access Token) in an encrypted format, while host apps will provide the token initially. **Never store or commit PAT values in code or tracked config files.**
- Label documentation for this work as refactoring.
- Do not push changes automatically; user will push later manually and prefers spacing out pushes.
- Use NuGet Trusted Publishing (not API keys) for package publishing.

## Deployment Scripts

- For deployment helper scripts, default the AppName parameter to GitHubMetaBla and make it optional. Default the ResourceGroup parameter to DJsGamePlan2.

## Data Refresh

- At app startup, perform an incremental refresh to reload the last 3 days of traffic data.

## Chart Configuration

- For traffic dashboard charts, remove date-axis labels for now and use 1/5/10/20/50/100/200/500-style vertical tick scales. If max <= 10, use step 1; if max <= 25, use step 5; if max <= 50, use step 10; continue the same 1/5/10 scaling pattern for larger ranges.
- For chart x-axis ticks, show one fewer tick from the origin (e.g., a 14-day range should show 13 ticks away from 0).

## Custom Domain Behavior

- For GitHubMetaBla hosted on custom domain GitHubMetaBla.sportronics.com.au, hide the login button while keeping configurable behavior for other URLs/environments.