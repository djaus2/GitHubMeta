# 01-upgrade-projects: Upgrade both projects to .NET 10 and validate build

Update target frameworks for GitHubMetaConsole and GitHubMetaWPF to .NET 10, then apply only the package updates needed for compatibility with the new target frameworks. Keep changes minimal and focused on migration requirements surfaced by the assessment.

The assessment flags recommended package updates and API compatibility risks (including WPF-heavy API surface in the desktop app). This task includes resolving compile issues introduced by framework/package updates while preserving current runtime behavior.

## Scope Inventory

- **Projects affected**:
  - `GitHubMetaConsole/GitHubMetaConsole.csproj`
  - `GitHubMetaWPF/GitHubMetaWPF.csproj`
- **Distinct concerns**:
  - Target framework retargeting (`net8.0` → `net10.0`, `net8.0-windows` → `net10.0-windows`)
  - Package compatibility updates for explicit `PackageReference` items
  - Compile validation after retargeting and package changes
- **Dependency/package management mode**:
  - No Central Package Management detected; package versions are declared directly in each `.csproj`

## Assessment Findings

### GitHubMetaConsole

- Proposed TFM: `net10.0`
- Mandatory issues: target framework change required
- Potential issues include 2 package upgrade recommendations and API compatibility advisories centered on `System.Security.Cryptography.ProtectedData` usage in `Program.cs`.
- Recommended package updates:
  - `Microsoft.Data.Sqlite` `8.0.11` → `10.0.15`
  - `System.Security.Cryptography.ProtectedData` `8.0.0` → `10.0.15`

### GitHubMetaWPF

- Proposed TFM: `net10.0-windows`
- Mandatory issues: target framework change required; high count of binary incompatibility incidents reported (largely WPF and generated artifacts).
- Potential issues include 1 package upgrade recommendation and API advisories on `ProtectedData` usage in `TokenStore.cs`.
- Recommended package update:
  - `Microsoft.Data.Sqlite` `8.0.11` → `10.0.15`

## Files Planned for Modification

- `GitHubMetaConsole/GitHubMetaConsole.csproj`
- `GitHubMetaWPF/GitHubMetaWPF.csproj`
- Additional source files only if compile fixes are required after retargeting/build.

## Execution Plan

1. Retarget both projects to .NET 10 (`net10.0` and `net10.0-windows`).
2. Apply only the explicit package version updates recommended for .NET 10 compatibility.
3. Build the solution and resolve any compile regressions introduced by the migration.
4. Record concrete changes and validation outcomes in `progress-details.md`.

**Done when**: Both project TFMs are updated to net10.0/net10.0-windows as requested, required package updates are applied, the solution builds successfully with zero errors, and migration changes are documented.