# .NET Version Upgrade Plan

## Overview

**Target**: Upgrade both applications in GithHubMeta.slnx from .NET 8 to .NET 10.
**Scope**: Small solution with 2 SDK-style projects (console + WPF).

## Upgrade Options

| Option | Selected | Why |
|--------|----------|-----|
| Upgrade Strategy | All-at-Once | Two modern SDK-style projects with no project-reference dependency chain are best upgraded in one pass. |

## Tasks

### 01-upgrade-projects: Upgrade both projects to .NET 10 and validate build

Update target frameworks for GitHubMetaConsole and GitHubMetaWPF to .NET 10, then apply only the package updates needed for compatibility with the new target frameworks. Keep changes minimal and focused on migration requirements surfaced by the assessment.

The assessment flags recommended package updates and API compatibility risks (including WPF-heavy API surface in the desktop app). This task includes resolving compile issues introduced by framework/package updates while preserving current runtime behavior.

**Done when**: Both project TFMs are updated to net10.0/net10.0-windows as requested, required package updates are applied, the solution builds successfully with zero errors, and migration changes are documented.
