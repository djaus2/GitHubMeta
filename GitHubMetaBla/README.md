# GitHubMetaBla

Blazor Server web app for GitHub repository traffic, built on `GitHubMetaLib`.

## Pages

- `/` public dashboard: clones/views graphs and daily table from the shared database. No sign-in required. Choose an **Owner** (or all owners), then one of that owner's repositories, or **Totals** to add up all the listed repositories per day (unique counts are summed per repository, so a person visiting two repos counts twice).
- `/admin` signed-in GitHub users: lists your repositories (those you can push to), track/untrack them, and sync their traffic using your GitHub sign-in.
- `/login` "Sign in with GitHub". GitHub handles the login, including MFA. Accounts without two-factor authentication are refused.

## GitHub OAuth App

> ***Nb:** No Azure deloyment see [docs/local-vs-azure-deployment.md](../docs/local-vs-azure-deployment.md)

1. Open <https://github.com/settings/applications/new>.

2. Set **Homepage URL** to `http://localhost:5050` and **Authorization callback URL** to `http://localhost:5050/signin-github` (use your hosted URL when deployed).

3. Create the app, then generate a client secret.

4. Store both values in the GitHubMetaLib user secrets (never in `appsettings.json`). The app loads the library's user secrets store:

```bash
dotnet user-secrets set "GitHub:ClientId" "<client id>" --project GitHubMetaLib
dotnet user-secrets set "GitHub:ClientSecret" "<client secret>" --project GitHubMetaLib
```

>***Ps:*** There is now an Azure implementation of the Blazor app [GuitHubMetaBla](https://githubmetabla.sportronics.com.au/) with a custom omain. See [docs/local-vs-azure-deployment.md](docs/local-vs-azure-deployment.md) for details.

When hosted, use the environment variables `GitHub__ClientId` and `GitHub__ClientSecret`.

## Configuration

- Sign-in is limited to GitHub logins in the database's Owners list (`GitHubRepOwner`). The first owner is the Admin and adds other owners on the Admin page; on an empty database the first person to sign in becomes the Admin. Each owner can only track and sync their own repositories. See [../docs/Owner-and-GitHubRepOwner.md](../docs/Owner-and-GitHubRepOwner.md). A new owner needs GitHub 2FA and must sign in with their own GitHub account (for example in a private window); see [Adding an owner and signing in as them](../docs/Running-the-apps.md#adding-an-owner-and-signing-in-as-them).
- `GitHub:AllowedUsers` optional comma-separated GitHub logins allowed to sign in (in addition to the Owners list). Empty adds no extra restriction.
- `GitHub:LoginEnabled` optional boolean (default `true`). Set to `false` on public/custom-domain slots to hide the sign-in entry points.
- `GitHub:Scopes` OAuth scopes (default `read:user repo`; traffic data needs push access, `read:user` is needed to check two-factor authentication).
- `GitHubMeta:DatabasePath` (default: shared `GitHubMetaLib/github-traffics.db` when run from the repo, else `App_Data/github-traffics.db`).
- `GitHubMeta:StartupReposPath` (default: `startup_repos.json` at the repo root).

The OAuth token is kept in server memory only; after a server restart, users sign in again. The exception is an owner who allows background refresh (below).

## Periodic background refresh

The Admin can turn on **Refresh periodically** in the **Background refresh** section of the Admin page and set the hours between refreshes (1 to 168). It applies to every owner's tracked repos, but only for owners who have allowed it.

- **Owner consent:** each owner chooses **Allow** under **Background refresh** on the Admin page. Their sign-in token is then saved on the server, encrypted with ASP.NET Core Data Protection, in the `OwnerRefreshToken` table. It is renewed each time they sign in, and survives sign-out and server restarts.
- **Undo:** **Stop and delete my saved token** deletes it immediately. Revoking the app at GitHub (Settings > Applications > Authorized OAuth Apps) also stops it; the next refresh finds the token rejected and deletes it. Removing an owner deletes it too.
- **Own repos only:** each saved token is only used to sync that owner's own tracked repos. Owners who haven't allowed it are skipped.
- **Run now:** the Admin can start a refresh straight away; the last run, its result and the next run are shown.
- **Hosting:** the app checks the schedule every minute, so it must stay running. On Azure App Service turn on **Always On** (not available on the Free tier). App Service keeps the Data Protection keys across restarts; elsewhere, keep the keys folder persistent, or saved tokens can't be decrypted and are deleted at the next refresh (owners then sign in and allow again).

The app never uses a PAT (no `GITHUB_TOKEN`, no `token.dat`). Public visitors only see data already in the database, which a signed-in (MFA) user put there with **Sync**. See [PATs and tokens](../docs/PAT-and-tokens.md).

## Run

See [../docs/Running-the-apps.md](../docs/Running-the-apps.md) for local and hosted setup, and how Blazor's multi-user roles compare with the single-user Console and WPF apps.

```bash
dotnet run --project GitHubMetaBla
```
