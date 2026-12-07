# Public Visitor Logging (Blazor)

This document explains the public visitor logging feature in `GitHubMetaBla`.

## What it does

- Logs **unauthenticated public page visits** only.
- Counts each IP address **once per UTC day**.
- Stores data in SQLite table `PublicVisit`.
- Exposes analytics in the **Admin** page (chart + table + totals).

## Architecture image

![Public visitor logging flow](../Images/public-visitor-logging-flow.svg)

![Public logs](../Images/blalogs.png)  
***A sample log graph showing unique public visitors per day.***
> ***Nb*** Only Admin can see this.

## Logging behavior

Logging runs in middleware in `GitHubMetaBla/Program.cs`:

- Only logs `GET` requests.
- Skips authenticated users.
- Skips framework/static/auth paths:
  - `/_framework`, `/_blazor`, `/css`, `/js`, `/favicon`, `/signin`, `/logout`
- Requires `Accept: text/html`.
- Resolves IP from:
  1. `X-Forwarded-For` (first IP)
  2. `HttpContext.Connection.RemoteIpAddress`

When rules match, the app calls:

- `TrafficDataService.LogPublicVisitAsync(DateTime.UtcNow, remoteIp, path)`

## Storage model

Table created in `GitHubMetaLib/TrafficDataService.cs`:

- `VisitDate` (TEXT, yyyy-MM-dd)
- `RemoteIp` (TEXT)
- `FirstSeenUtc` (TEXT, ISO 8601)
- `LastPath` (TEXT, nullable)
- Primary key: `(VisitDate, RemoteIp)`

This enforces one unique record per IP per UTC day.

## Admin analytics

Admin page (`GitHubMetaBla/Components/Pages/Admin.razor`) shows:

- Date range selector + quick presets (7/14/30/90 days)
- `Unique visitor-days` total
- `Distinct IPs in range` total
- Daily chart: **Unique Public Visitors**
- Daily table with counts

Data APIs in `TrafficDataService`:

- `GetPublicVisitorDaysAsync(from, to)`
- `GetPublicVisitorSummaryAsync(from, to)`

## Notes

- This feature does **not** log signed-in owner activity.
- It is intended for trend/volume visibility, not user identity tracking.
- Counts are based on IP and can be affected by NAT/proxies/VPN.

## Related auth/deployment note

- For owner/admin sign-in, start login from the Azure published URL (`*.azurewebsites.net`) rather than the custom domain URL used for public browsing.
- In App Service, `GitHub__LoginEnabled` controls whether the login button is shown and whether `/signin` is enabled.
