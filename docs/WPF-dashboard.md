# WPF Dashboard Guide

This document describes recent dashboard behavior in `GitHubMetaWPF`.

## GitHub token and user

The Configuration panel has two rows:

- **GitHub token** `[Load] [Save] [Delete]`
  - On start the box is filled from `GITHUB_TOKEN` (never stored), else the encrypted store (`%LocalAppData%/GitHubMetaLib/token.dat`).
  - **Load** fills the box from the encrypted store only (ignores `GITHUB_TOKEN`), if a token is saved.
  - **Save** stores the box value encrypted (DPAPI, current Windows user). This is the only way WPF saves a PAT; syncing never does.
  - **Delete** (after confirmation) removes the saved token and clears the box.
- **GitHub user** `[Save] [Delete]`
  - Editable; filled on start from the encrypted `user.dat`, else from the PAT owner (not saved until **Save**).
  - Beside it: **Matches PAT** (green), **PAT belongs to ...** (orange), or a grey note for no/invalid token.
  - The PAT owner is looked up via GitHub `GET /user` when the token changes.

## Totals

The **Repository** menu ends with **Totals (n repositories)**. It adds up every tracked repository per day, for the totals, the graphs and the table. Unique counts are summed per repository, so someone who cloned two repos counts twice. **Remove selected** ignores it.

## Display modes

The dashboard supports three modes:

- **Clones**: line chart for clones and unique cloners
- **Views**: line chart for views and unique viewers
- **Table**: date-based rows in a data grid

![Dashboard mode selector (Clones / Views / Table)](Images/wpf-dashboard-modes.png)

## Date range behavior

- Default range is the last **14 days including today**.
- `From` and `To` pickers enforce a valid range.
- The table includes every date in the selected range, including zero-value days.
- The selected `To` date is always represented in the table.

## Startup refresh policy

At app startup, refresh behavior is conditional:

1. Check whether **today** already exists in the database for each configured repository.
2. If today exists for all repositories, run a **today-only refresh**.
3. If today is missing for any repository, run a **full reload**.

![Startup refresh status in WPF](Images/wpf-startup-refresh-status.png)

## Manual refresh policy

- Manual sync/refresh always performs a **full reload**.

## Chart interaction

- Hover near a data point to show a popup with values.
- Popup content includes the date and metric value(s).
- The nearest point is highlighted for easier reading.

![Chart hover popup and point highlight](Images/wpf-chart-hover-popup.png)

## Screenshot notes

- Expected screenshot files:
  - `Images/wpf-dashboard-modes.png`
  - `Images/wpf-startup-refresh-status.png`
  - `Images/wpf-chart-hover-popup.png`
- Place these files under the repository root `Images/` folder.
- If your screenshots are saved elsewhere or use different names, update the paths above.

## Notes

- GitHub traffic endpoints expose only the recent rolling window.
- This app preserves previously collected data in SQLite over time.
