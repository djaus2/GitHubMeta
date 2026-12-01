# ARM64 Requirements for GithHubMeta

## Scope

This document defines ARM64 requirements for the current solution:

- `GitHubMetaConsole` (`net10.0`)
- `GitHubMetaLib` (`net10.0`)
- `GitHubMetaWPF` (`net10.0-windows`)

NuGet package for the shared library: https://www.nuget.org/packages/GitHubMetaLib

## Required

- Use a .NET 10 SDK/runtime that supports ARM64 on the target OS.
- Verify all NuGet dependencies used by the apps are ARM64-compatible for the target runtime.
- Validate `Microsoft.Data.Sqlite` runtime behavior on ARM64 (startup, DB open/write/read).
- Validate `GitHubMetaLib` runtime behavior on ARM64:
  - `TrafficDataService` SQLite operations (schema/migration/sync/query)
  - `SecureTokenStore` DPAPI token encryption/decryption on Windows ARM64 user profile
- Build and run smoke tests on ARM64 Windows for both apps.
- Build and run smoke tests for the shared library consumers (Console + WPF) on ARM64 Windows.
- For publish/deployment outputs, produce ARM64 artifacts explicitly when needed (for example `win-arm64`).

## Not Required

- No source rewrite for custom native interop is required at this time.
  - Current codebase has no direct P/Invoke (`DllImport`/`LibraryImport`) usage.
- No cross-platform token encryption abstraction is required for this library at this time.
  - `SecureTokenStore` is intentionally Windows-only (DPAPI), aligned with current host usage.
- No target framework change is required.
  - Projects already target .NET 10.
- No Aspire integration is required for ARM64 readiness.
- No EF/Core migration or architecture refactor is required specifically for ARM64.

## Recommended Validation Checklist

- `dotnet build` succeeds for the solution on ARM64 environment.
- Console app can authenticate, connect to SQLite, and complete sync path.
- WPF app launches and key UI flows work (load/sync/filter).
- `GitHubMetaLib` token store can persist and retrieve encrypted PAT on ARM64 Windows.
- No runtime errors from native SQLite loading.
- If publishing: test published ARM64 binaries on an ARM64 machine.

## Notes

- Primary ARM64 risks in this repository are:
  - indirect native dependency compatibility (SQLite native assets), and
  - Windows-only DPAPI behavior used by `GitHubMetaLib.SecureTokenStore`.
