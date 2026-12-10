# PATs and tokens in GitHubMeta

How each app gets GitHub access, and where (if anywhere) it is stored.

## Summary

| App | GitHub credential | Lookup order | Saved? |
|---|---|---|---|
| GitHubMetaConsole | Personal access token (PAT) | 1. `--token <pat>` / `-t <pat>` 2. `GITHUB_TOKEN` 3. encrypted `token.dat` | Only via `--save-token` |
| GitHubMetaWPF | PAT | 1. `GITHUB_TOKEN` 2. encrypted `token.dat` (or typed into the token box) | Only via the **Save** button |
| GitHubMetaBla (Blazor) | Temporary OAuth token from "Sign in with GitHub" (MFA) | Issued by GitHub at sign-in | Server memory only, unless the owner allows background refresh (then encrypted on the server) |

No app saves a PAT as a side effect. A PAT from the command line, `GITHUB_TOKEN` or a sync is used for that run only.

## Two kinds of token

- **PAT (personal access token):** a long-lived token you create at GitHub > Settings > Developer settings. Use a classic PAT with `repo` scope; fine-grained PATs may get `403` on the traffic API. Traffic data needs push access to each repository. Used by the Console and WPF apps.
- **Temporary sign-in (OAuth) token:** GitHub issues it to the Blazor app after you sign in with GitHub and pass MFA. It works like a PAT for your account (scopes `read:user repo`) but is discarded on sign-out or server restart. It is only saved (encrypted, on the server) if that owner allows background refresh, and they can delete it at any time.

## The encrypted store (`token.dat`)

- Path: `%LOCALAPPDATA%\GitHubMetaLib\token.dat`, encrypted with Windows DPAPI (`CurrentUser`): only your Windows account on that PC can decrypt it. Windows only.
- Shared by the Console and WPF apps: a PAT saved by one is used by the other.
- Written only by an explicit action: `GitHubMetaConsole --save-token` (hidden prompt) or WPF **Save**.
- WPF **Delete** removes it (and old legacy copies so they are not migrated back).
- The WPF **GitHub user** box is stored the same way in `user.dat`; WPF shows whether the PAT belongs to that user.
- Library API: `SecureTokenStore.SaveToken/LoadToken/DeleteToken`, `SaveUser/LoadUser/DeleteUser`, `TrafficDataService.ResolveCommandLineToken(args)`, `ResolveEnvironmentOrStoreToken()`.

## Console

```powershell
GitHubMetaConsole --help                  # options and lookup order
GitHubMetaConsole --token ghp_xxx         # this run only, not saved
$env:GITHUB_TOKEN="ghp_xxx"; GitHubMetaConsole   # this run only, not saved
GitHubMetaConsole --save-token            # prompt (hidden) and save to token.dat
GitHubMetaConsole                         # uses token.dat
```

No GitHub sign-in or MFA.

## WPF

- On start the token box is filled from `GITHUB_TOKEN`, else `token.dat`; neither is saved.
- **Load**: fill the box from `token.dat` only (ignores `GITHUB_TOKEN`), if saved.
- **Save**: save the box to `token.dat`. **Delete**: remove it and clear the box.
- Sync never saves the PAT. No GitHub sign-in or MFA.

## Blazor (GitHubMetaBla)

- Never uses a PAT: it does not read `GITHUB_TOKEN`, `GitHub:Token` or `token.dat`.
- **Sign in with GitHub**: GitHub handles login and MFA; accounts without two-factor authentication are refused, and so are logins not in the Owners list (`GitHubRepOwner`; see [Owner-and-GitHubRepOwner.md](Owner-and-GitHubRepOwner.md)). Optional `GitHub:AllowedUsers` limits who can sign in further.
- The temporary sign-in token is kept in server memory only and is used for the Admin page (list your repos, track/untrack, **Sync**).
- **Background refresh (opt-in):** if the Admin turns on periodic refresh and an owner clicks **Allow**, that owner's sign-in token is saved encrypted (ASP.NET Core Data Protection) so their own tracked repos sync every N hours while they're signed out. **Stop and delete my saved token** removes it at once. See the [Blazor README](../GitHubMetaBla/README.md#periodic-background-refresh).
- **Public visitors** (not signed in) only see data already in the database. The dashboard never calls GitHub, so new data appears only after a signed-in user syncs. (or a background refresh for owners who allowed it).
- The Blazor service is intended to be hosted separately from the Console and WPF apps, with its own database (`GitHubMeta:DatabasePath`, default `App_Data/github-traffics.db` outside the repo). There, only signed-in syncs add data.
- When run from the repo on a dev PC it defaults to the shared `GitHubMetaLib/github-traffics.db`, so local WPF/Console syncs also show on its dashboard.
- The lib's user secrets hold the sign-in app's **Client ID** and **Client Secret**, not a PAT. They only let the app ask GitHub to sign you in; on their own they cannot read repository data.

```bash
dotnet user-secrets set "GitHub:ClientId" "<client id>" --project GitHubMetaLib
dotnet user-secrets set "GitHub:ClientSecret" "<client secret>" --project GitHubMetaLib
```

When hosted, use environment variables `GitHub__ClientId` and `GitHub__ClientSecret` instead.

## Never

- Never put a PAT or client secret in code, `appsettings.json` or any tracked file.
- Never compile a PAT into the library.
