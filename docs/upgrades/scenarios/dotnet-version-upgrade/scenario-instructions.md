# .NET Version Upgrade

## Preferences

- **Flow Mode**: Automatic
- **Target Framework**: net10.0

## Source Control

- **Source Branch**: main
- **Working Branch**: upgrade-dotnet-10
- **Commit Strategy**: After Each Task
- **Branch Sync**: Auto (Merge)

## Upgrade Options

### Strategy

- Upgrade Strategy: All-at-Once

## Strategy

**Selected**: All-at-Once
**Rationale**: Both projects already target modern .NET, are SDK-style, and have no dependency tiers, so an atomic upgrade minimizes overhead.

### Execution Constraints

- Upgrade both projects in one atomic pass without tiered sequencing.
- Apply only required package updates for .NET 10 compatibility to keep diffs minimal.
- Run full solution build after project/package updates and fix all introduced compile issues before completing the task.
- Validate final solution build succeeds with zero errors.

## User Preferences

### Custom Instructions

#### Documentation

- Mirror scenario artifacts to `docs/upgrades/scenarios/{scenarioId}` in addition to canonical `.github/upgrades/scenarios/{scenarioId}`.
- In markdown documents, always include a blank line after headings (`#` through `######`).