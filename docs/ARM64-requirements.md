# ARM64 Requirements for GithHubMeta

## Scope

This document defines ARM64 requirements for the current solution:

- `GitHubMetaConsole` (`net10.0`)
- `GitHubMetaWPF` (`net10.0-windows`)

## Required

- Use a .NET 10 SDK/runtime that supports ARM64 on the target OS.
- Verify all NuGet dependencies used by the apps are ARM64-compatible for the target runtime.
- Validate `Microsoft.Data.Sqlite` runtime behavior on ARM64 (startup, DB open/write/read).
- Build and run smoke tests on ARM64 Windows for both apps.
- For publish/deployment outputs, produce ARM64 artifacts explicitly when needed (for example `win-arm64`).

## Not Required

- No source rewrite for custom native interop is required at this time.
  - Current codebase has no direct P/Invoke (`DllImport`/`LibraryImport`) usage.
- No target framework change is required.
  - Projects already target .NET 10.
- No Aspire integration is required for ARM64 readiness.
- No EF/Core migration or architecture refactor is required specifically for ARM64.

## Recommended Validation Checklist

- `dotnet build` succeeds for the solution on ARM64 environment.
- Console app can authenticate, connect to SQLite, and complete sync path.
- WPF app launches and key UI flows work (load/sync/filter).
- No runtime errors from native SQLite loading.
- If publishing: test published ARM64 binaries on an ARM64 machine.

## Notes

- The primary ARM64 risk in this repository is indirect native dependency compatibility (SQLite native assets), not custom unmanaged interop in application code.
