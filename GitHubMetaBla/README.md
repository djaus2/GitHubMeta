# GitHubMetaBla

Blazor Server web app for GitHub repository traffic, built on `GitHubMetaLib`.

## Pages

- `/` public dashboard: clones/views graphs and daily table from the shared database. No sign-in required.
- `/admin` signed-in GitHub users: lists your repositories (those you can push to), track/untrack them, and sync their traffic using your GitHub sign-in.
- `/login` "Sign in with GitHub". GitHub handles the login, including MFA. Accounts without two-factor authentication are refused.

## GitHub OAuth App

1. Open <https://github.com/settings/applications/new>.

2. Set **Homepage URL** to `http://localhost:5050` and **Authorization callback URL** to `http://localhost:5050/signin-github` (use your hosted URL when deployed).

3. Create the app, then generate a client secret.

4. Store both values in the GitHubMetaLib user secrets (never in `appsettings.json`). The app loads the library's user secrets store:

```bash
dotnet user-secrets set "GitHub:ClientId" "<client id>" --project GitHubMetaLib
dotnet user-secrets set "GitHub:ClientSecret" "<client secret>" --project GitHubMetaLib
```

When hosted, use the environment variables `GitHub__ClientId` and `GitHub__ClientSecret`.

## Configuration

- `GitHub:AllowedUsers` optional comma-separated GitHub logins allowed to sign in. Empty allows any GitHub account with two-factor authentication.
- `GitHub:Scopes` OAuth scopes (default `read:user repo`; traffic data needs push access, `read:user` is needed to check two-factor authentication).
- `GitHubMeta:DatabasePath` (default: shared `GitHubMetaLib/github-traffics.db` when run from the repo, else `App_Data/github-traffics.db`).
- `GitHubMeta:StartupReposPath` (default: `startup_repos.json` at the repo root).

The OAuth token is kept in server memory only; after a server restart, users sign in again.

The app never uses a PAT (no `GITHUB_TOKEN`, no `token.dat`). Public visitors only see data already in the database, which a signed-in (MFA) user put there with **Sync**. See [PATs and tokens](../docs/PAT-and-tokens.md).

## Run

```bash
dotnet run --project GitHubMetaBla
```
