# Running the three apps

How to run GitHubMetaConsole, GitHubMetaWPF and GitHubMetaBla with the Owner and Admin changes (GitHubMetaLib 1.9.9, a pre-release of 2.0).

**Console and WPF are single-user. Blazor is multi-user.**

## At a glance

| | Console | WPF | Blazor (GitHubMetaBla) |
|---|---|---|---|
| Users | One: you, on your PC | One: you, on your PC | Many: public visitors plus signed-in owners |
| Runs on | Your Windows PC | Your Windows PC | A web server (or your PC for testing) |
| GitHub access | Your PAT | Your PAT | Each user's temporary GitHub sign-in (OAuth) token |
| Sign-in / MFA | None | None | GitHub sign-in, 2FA required |
| Where the credential is kept | `--token`, `GITHUB_TOKEN` or encrypted `token.dat` | `GITHUB_TOKEN` or encrypted `token.dat` | Server memory only, per user session; encrypted on the server for owners who allow background refresh |
| Uses the Owners list (`GitHubRepOwner`)? | Records owners; no checks | Records owners; no checks | Yes: who can sign in, who is Admin, who can sync what |
| Which repos it can sync | Every tracked repo the PAT can push to | Every tracked repo the PAT can push to | Only the signed-in owner's own repos |
| Database | `GitHubMetaLib/github-traffics.db` (shared with WPF) | Same file as Console | Its own (`GitHubMeta:DatabasePath`); shares the local file only when run from the repo |

## Console and WPF: single-user

Both are personal tools. Whoever is logged in to Windows *is* the user, and the PAT decides what GitHub allows.

- **One PAT:** both apps use the same PAT lookup and the same encrypted store (`%LOCALAPPDATA%\GitHubMetaLib\token.dat`, Windows DPAPI). Only your Windows account can decrypt it. See [PAT-and-tokens.md](PAT-and-tokens.md).
- **No Owner checks:** they don't use `Admin` or the Owners list for permission. Adding a repo (WPF **Add repo...** or `startup_repos.json`) records its owner login in `GitHubRepOwner`, and they sync every tracked repo.
- **Shared database:** both use `GitHubMetaLib/github-traffics.db`. A sync in one shows in the other.
- **Shared locally with Blazor:** if you run Blazor from the repo on the same PC, it uses that file too. Then an owner added by Console/WPF (for example by tracking a collaborator's repo) is also in Blazor's Owners list and could sign in there. A hosted Blazor has its own database, so this doesn't apply.

### Run Console

```powershell
dotnet run --project GitHubMetaConsole -- --help        # options
dotnet run --project GitHubMetaConsole -- --save-token  # save your PAT once (hidden prompt)
dotnet run --project GitHubMetaConsole                  # sync all tracked repos
```

### Run WPF

```powershell
dotnet run --project GitHubMetaWPF
```

On start it loads the PAT and GitHub user, runs a sync, and shows the dashboard. Use **Load**, **Save** and **Delete** for the PAT and the GitHub user. See [WPF-dashboard.md](WPF-dashboard.md).

## Blazor: multi-user

Blazor is meant to be hosted, so it has to tell users apart. It never uses a PAT: each person signs in with their own GitHub account (2FA required), and the token GitHub issues is held in server memory for that session only.

### Who can do what

| Role | How you get it | Can do |
|---|---|---|
| Public visitor | Not signed in | View the dashboard graphs and table for every tracked repo. Pick an **Owner** (or all owners), then a repository or **Totals** (all listed repos added up). Never calls GitHub. |
| Owner | Your GitHub login is in the Owners list, and your account has 2FA | Sign in. On the Admin page: see, track, untrack and **Sync** only repos under your own login. |
| Admin | The first owner (lowest Id). There is exactly one. | Everything an owner can do, plus the **Owners** section: add a GitHub login on request, or remove one. |

- **Not in the list:** sign-in is refused with "not in this site's Owners list", even with 2FA.
- **No 2FA:** sign-in is refused.
- **Own repos only:** nobody, the Admin included, can update another owner's repo data. Each owner syncs their own.
- **Removing an owner:** only allowed if they have no tracked repos or sync history. The Admin can't be removed. An open session lasts until that user signs out or the server restarts.

### Adding an owner and signing in as them

Being in the Owners list is not enough: the owner's GitHub account must also have 2FA turned on, and the browser must be signed in to GitHub as that account.

1. **Admin adds the login:** in **Owners** on the Admin page, add the exact GitHub login (for example `djaus`). Case doesn't matter.
2. **Owner turns on 2FA,** signed in to github.com as that account: **Settings → Password and authentication → Enable two-factor authentication**, choose **Authenticator app** (or a passkey), and save the recovery codes.
3. **Owner signs in with the right GitHub account:** GitHub signs the app in with whichever account the browser is already signed in to, with no account picker. Logging out of the site does not log out of github.com. Either:
   - open a private window (Edge InPrivate: **Ctrl+Shift+N**) and sign in to GitHub as the new owner when the site sends you there, or
   - on github.com use the avatar menu → **Switch account** to make the new owner the active account first.
4. **Optional:** the new owner clicks **Allow** under **Background refresh** if they want periodic refresh of their repos.

**Troubleshooting:**

| Symptom | Cause | Fix |
|---|---|---|
| "your GitHub account does not have two-factor authentication enabled" | That GitHub account has no 2FA | Step 2 |
| GitHub emails a verification code (to the account's primary email) | GitHub only emails codes to accounts **without** 2FA, when signing in from a new device | Step 2. The email goes to the account's primary address; change it under **Settings → Emails** on GitHub. |
| You end up signed in as a different account (for example the Admin's) | The browser's GitHub session is still that account | Step 3 |
| "not in this site's Owners list" | The login isn't in Owners, or GitHub signed in a different account than you expected | Check the login in **Owners**, then step 3 |
| Background refresh result says "saved token no longer works and was deleted" | GitHub rejected the owner's saved token (revoked, or replaced) | That owner signs in again and clicks **Allow** |

### Run Blazor locally (testing)

1. Create a GitHub OAuth App with callback `http://localhost:5050/signin-github`, and store its Client ID and Secret. See [../GitHubMetaBla/README.md](../GitHubMetaBla/README.md):

   ```powershell
   dotnet user-secrets set "GitHub:ClientId" "<client id>" --project GitHubMetaLib
   dotnet user-secrets set "GitHub:ClientSecret" "<client secret>" --project GitHubMetaLib
   ```

2. Run it, or press F5 in Visual Studio:

   ```powershell
   dotnet run --project GitHubMetaBla --urls http://localhost:5050
   ```

3. Open <http://localhost:5050> for the dashboard, then **Sign in with GitHub** for the Admin page.

Run from the repo, it uses the shared `GitHubMetaLib/github-traffics.db`, where `djaus2` is already owner 1 and Admin.

### Host Blazor (separately from Console and WPF)

1. Set `GitHubMeta__DatabasePath` to the server's own database file (default `App_Data/github-traffics.db`).
2. Set `GitHub__ClientId` and `GitHub__ClientSecret` as environment variables, and register the hosted callback URL (`https://<your-site>/signin-github`) in the OAuth App.
3. **Decide who becomes Admin before anyone else can reach the site.** On an empty database:
   - If `startup_repos.json` (or `GitHubMeta__StartupReposPath`) lists repos, the first run seeds them, and the first listed owner becomes owner 1 and Admin.
   - Otherwise, the first person to sign in becomes the Admin. This is a known weakness, so sign in yourself straight after deploying.
4. Sign in as the Admin, track and **Sync** your repos, then add other owners in **Owners** as they ask.
5. Each new owner signs in with their own GitHub account and syncs their own repos. Their data then appears on the public dashboard.

Data updates when an owner clicks **Sync**. To refresh automatically, the Admin turns on **Refresh periodically** (hours between refreshes) in the **Background refresh** section of the Admin page, and each owner who wants it clicks **Allow** in the same section. On Azure App Service, also turn on **Always On**. See the [Blazor README](../GitHubMetaBla/README.md#periodic-background-refresh).

## Release builds

Debug builds use the local GitHubMetaLib project. Release builds use the NuGet package, GitHubMetaLib 2.1.0 or later.

See also: [Owner-and-GitHubRepOwner.md](Owner-and-GitHubRepOwner.md), [PAT-and-tokens.md](PAT-and-tokens.md).
