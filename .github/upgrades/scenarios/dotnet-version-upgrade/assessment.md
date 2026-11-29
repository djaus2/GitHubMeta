# Projects and dependencies analysis

This document provides a comprehensive overview of the projects and their dependencies in the context of upgrading to .NETCoreApp,Version=v10.0.

## Table of Contents

- [Executive Summary](#executive-Summary)
  - [Highlevel Metrics](#highlevel-metrics)
  - [Projects Compatibility](#projects-compatibility)
  - [Package Compatibility](#package-compatibility)
  - [API Compatibility](#api-compatibility)
  - [Binding Redirect Configuration](#binding-redirect-configuration)
- [Aggregate NuGet packages details](#aggregate-nuget-packages-details)
- [Top API Migration Challenges](#top-api-migration-challenges)
  - [Technologies and Features](#technologies-and-features)
  - [Most Frequent API Issues](#most-frequent-api-issues)
- [Projects Relationship Graph](#projects-relationship-graph)
- [Project Details](#project-details)

  - [GitHubMetaConsole\GitHubMetaConsole.csproj](#githubmetaconsolegithubmetaconsolecsproj)
  - [GitHubMetaWPF\GitHubMetaWPF.csproj](#githubmetawpfgithubmetawpfcsproj)


## Executive Summary

### Highlevel Metrics

| Metric | Count | Status |
| :--- | :---: | :--- |
| Total Projects | 2 | All require upgrade |
| Total NuGet Packages | 8 | 2 need upgrade |
| Total Code Files | 8 |  |
| Total Code Files with Incidents | 9 |  |
| Total Lines of Code | 1474 |  |
| Total Number of Issues | 311 |  |
| Estimated LOC to modify | 306+ | at least 20.8% of codebase |

### Projects Compatibility

| Project | Target Framework | Difficulty | Package Issues | API Issues | Binding Issues | Est. LOC Impact | Description |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| [GitHubMetaConsole\GitHubMetaConsole.csproj](#githubmetaconsolegithubmetaconsolecsproj) | net8.0 | 🟢 Low | 2 | 15 | 0 | 15+ | DotNetCoreApp, Sdk Style = True |
| [GitHubMetaWPF\GitHubMetaWPF.csproj](#githubmetawpfgithubmetawpfcsproj) | net8.0-windows | 🟡 Medium | 1 | 291 | 0 | 291+ | Wpf, Sdk Style = True |

### Package Compatibility

| Status | Count | Percentage |
| :--- | :---: | :---: |
| ✅ Compatible | 6 | 75.0% |
| ⚠️ Incompatible | 0 | 0.0% |
| 🔄 Upgrade Recommended | 2 | 25.0% |
| ***Total NuGet Packages*** | ***8*** | ***100%*** |

### API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 271 | High - Require code changes |
| 🟡 Source Incompatible | 20 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 15 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 1832 |  |
| ***Total APIs Analyzed*** | ***2138*** |  |

## Aggregate NuGet packages details

| Package | Current Version | Suggested Version | Projects | Description |
| :--- | :---: | :---: | :--- | :--- |
| Microsoft.Data.Sqlite | 8.0.11 | 10.0.15 | [GitHubMetaConsole.csproj](#githubmetaconsolegithubmetaconsolecsproj)<br/>[GitHubMetaWPF.csproj](#githubmetawpfgithubmetawpfcsproj) | NuGet package upgrade is recommended |
| Microsoft.Data.Sqlite.Core | 8.0.11 |  | [GitHubMetaConsole.csproj](#githubmetaconsolegithubmetaconsolecsproj)<br/>[GitHubMetaWPF.csproj](#githubmetawpfgithubmetawpfcsproj) | ✅Compatible |
| SQLitePCLRaw.bundle_e_sqlite3 | 2.1.6 |  | [GitHubMetaConsole.csproj](#githubmetaconsolegithubmetaconsolecsproj)<br/>[GitHubMetaWPF.csproj](#githubmetawpfgithubmetawpfcsproj) | ✅Compatible |
| SQLitePCLRaw.core | 2.1.6 |  | [GitHubMetaConsole.csproj](#githubmetaconsolegithubmetaconsolecsproj)<br/>[GitHubMetaWPF.csproj](#githubmetawpfgithubmetawpfcsproj) | ✅Compatible |
| SQLitePCLRaw.lib.e_sqlite3 | 2.1.6 |  | [GitHubMetaConsole.csproj](#githubmetaconsolegithubmetaconsolecsproj)<br/>[GitHubMetaWPF.csproj](#githubmetawpfgithubmetawpfcsproj) | ✅Compatible |
| SQLitePCLRaw.provider.e_sqlite3 | 2.1.6 |  | [GitHubMetaConsole.csproj](#githubmetaconsolegithubmetaconsolecsproj)<br/>[GitHubMetaWPF.csproj](#githubmetawpfgithubmetawpfcsproj) | ✅Compatible |
| System.Memory | 4.5.3 |  | [GitHubMetaConsole.csproj](#githubmetaconsolegithubmetaconsolecsproj)<br/>[GitHubMetaWPF.csproj](#githubmetawpfgithubmetawpfcsproj) | ✅Compatible |
| System.Security.Cryptography.ProtectedData | 8.0.0 | 10.0.15 | [GitHubMetaConsole.csproj](#githubmetaconsolegithubmetaconsolecsproj) | NuGet package upgrade is recommended |

## Top API Migration Challenges

### Technologies and Features

| Technology | Issues | Percentage | Migration Path |
| :--- | :---: | :---: | :--- |
| WPF (Windows Presentation Foundation) | 195 | 63.7% | WPF APIs for building Windows desktop applications with XAML-based UI that are available in .NET on Windows. WPF provides rich desktop UI capabilities with data binding and styling. Enable Windows Desktop support: Option 1 (Recommended): Target net9.0-windows; Option 2: Add <UseWindowsDesktop>true</UseWindowsDesktop>. |

### Most Frequent API Issues

| API | Count | Percentage | Category |
| :--- | :---: | :---: | :--- |
| T:System.Windows.Controls.TextBlock | 30 | 9.8% | Binary Incompatible |
| T:System.Windows.Controls.Button | 25 | 8.2% | Binary Incompatible |
| T:System.Windows.Controls.DatePicker | 25 | 8.2% | Binary Incompatible |
| P:System.Windows.Controls.TextBlock.Text | 20 | 6.5% | Binary Incompatible |
| T:System.Windows.RoutedEventHandler | 18 | 5.9% | Binary Incompatible |
| P:System.Windows.UIElement.IsEnabled | 18 | 5.9% | Binary Incompatible |
| T:System.Windows.Controls.ComboBox | 15 | 4.9% | Binary Incompatible |
| P:System.Windows.Controls.DatePicker.SelectedDate | 13 | 4.2% | Binary Incompatible |
| T:System.Windows.Controls.PasswordBox | 9 | 2.9% | Binary Incompatible |
| T:System.Security.Cryptography.DataProtectionScope | 8 | 2.6% | Source Incompatible |
| T:System.Windows.Controls.TextBox | 8 | 2.6% | Binary Incompatible |
| T:System.Uri | 7 | 2.3% | Behavioral Change |
| T:System.Windows.Visibility | 6 | 2.0% | Binary Incompatible |
| P:System.Windows.Controls.ItemsControl.ItemsSource | 6 | 2.0% | Binary Incompatible |
| T:System.Windows.Controls.DataGrid | 5 | 1.6% | Binary Incompatible |
| E:System.Windows.Controls.Primitives.ButtonBase.Click | 5 | 1.6% | Binary Incompatible |
| T:System.Windows.RoutedEventArgs | 5 | 1.6% | Binary Incompatible |
| P:System.Windows.Controls.Primitives.Selector.SelectedItem | 5 | 1.6% | Binary Incompatible |
| P:System.Windows.Controls.PasswordBox.Password | 5 | 1.6% | Binary Incompatible |
| F:System.Security.Cryptography.DataProtectionScope.CurrentUser | 4 | 1.3% | Source Incompatible |
| T:System.Security.Cryptography.ProtectedData | 4 | 1.3% | Source Incompatible |
| T:System.Windows.Controls.SelectionChangedEventArgs | 4 | 1.3% | Binary Incompatible |
| T:System.Windows.Controls.ProgressBar | 4 | 1.3% | Binary Incompatible |
| P:System.Windows.Controls.TextBox.Text | 4 | 1.3% | Binary Incompatible |
| T:System.Windows.MessageBoxResult | 3 | 1.0% | Binary Incompatible |
| M:System.Security.Cryptography.ProtectedData.Unprotect(System.Byte[],System.Byte[],System.Security.Cryptography.DataProtectionScope) | 2 | 0.7% | Source Incompatible |
| M:System.Security.Cryptography.ProtectedData.Protect(System.Byte[],System.Byte[],System.Security.Cryptography.DataProtectionScope) | 2 | 0.7% | Source Incompatible |
| T:System.Text.Json.JsonDocument | 2 | 0.7% | Behavioral Change |
| T:System.Net.Http.HttpContent | 2 | 0.7% | Behavioral Change |
| M:System.Uri.#ctor(System.String) | 2 | 0.7% | Behavioral Change |
| M:System.Uri.#ctor(System.String,System.UriKind) | 2 | 0.7% | Behavioral Change |
| T:System.Windows.Application | 2 | 0.7% | Binary Incompatible |
| E:System.Windows.Controls.DatePicker.SelectedDateChanged | 2 | 0.7% | Binary Incompatible |
| T:System.Windows.Controls.SelectionChangedEventHandler | 2 | 0.7% | Binary Incompatible |
| E:System.Windows.Controls.MenuItem.Click | 2 | 0.7% | Binary Incompatible |
| T:System.Windows.MessageBoxImage | 2 | 0.7% | Binary Incompatible |
| T:System.Windows.MessageBoxButton | 2 | 0.7% | Binary Incompatible |
| P:System.Windows.UIElement.Visibility | 2 | 0.7% | Binary Incompatible |
| P:System.Windows.FrameworkElement.IsLoaded | 2 | 0.7% | Binary Incompatible |
| E:System.Windows.FrameworkElement.Loaded | 2 | 0.7% | Binary Incompatible |
| M:System.Windows.Window.#ctor | 2 | 0.7% | Binary Incompatible |
| M:System.Windows.Application.Run | 1 | 0.3% | Binary Incompatible |
| P:System.Windows.Application.StartupUri | 1 | 0.3% | Binary Incompatible |
| M:System.Windows.Application.#ctor | 1 | 0.3% | Binary Incompatible |
| E:System.Windows.Controls.Primitives.Selector.SelectionChanged | 1 | 0.3% | Binary Incompatible |
| M:System.Windows.Application.LoadComponent(System.Object,System.Uri) | 1 | 0.3% | Binary Incompatible |
| F:System.Windows.MessageBoxResult.Yes | 1 | 0.3% | Binary Incompatible |
| F:System.Windows.MessageBoxImage.Question | 1 | 0.3% | Binary Incompatible |
| F:System.Windows.MessageBoxButton.YesNo | 1 | 0.3% | Binary Incompatible |
| T:System.Windows.MessageBox | 1 | 0.3% | Binary Incompatible |

## Projects Relationship Graph

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart LR
    P1["<b>📦&nbsp;GitHubMetaConsole.csproj</b><br/><small>net8.0</small>"]
    P2["<b>📦&nbsp;GitHubMetaWPF.csproj</b><br/><small>net8.0-windows</small>"]
    click P1 "#githubmetaconsolegithubmetaconsolecsproj"
    click P2 "#githubmetawpfgithubmetawpfcsproj"

```

## Project Details

<a id="githubmetaconsolegithubmetaconsolecsproj"></a>
### GitHubMetaConsole\GitHubMetaConsole.csproj

#### Project Info

- **Current Target Framework:** net8.0
- **Proposed Target Framework:** net10.0
- **SDK-style**: True
- **Project Kind:** DotNetCoreApp
- **Dependencies**: 0
- **Dependants**: 0
- **Number of Files**: 1
- **Number of Files with Incidents**: 2
- **Lines of Code**: 477
- **Estimated LOC to modify**: 15+ (at least 3.1% of the project)

#### Dependency Graph

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart TB
    subgraph current["GitHubMetaConsole.csproj"]
        MAIN["<b>📦&nbsp;GitHubMetaConsole.csproj</b><br/><small>net8.0</small>"]
        click MAIN "#githubmetaconsolegithubmetaconsolecsproj"
    end

```

### API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 10 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 5 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 585 |  |
| ***Total APIs Analyzed*** | ***600*** |  |

<a id="githubmetawpfgithubmetawpfcsproj"></a>
### GitHubMetaWPF\GitHubMetaWPF.csproj

#### Project Info

- **Current Target Framework:** net8.0-windows
- **Proposed Target Framework:** net10.0-windows
- **SDK-style**: True
- **Project Kind:** Wpf
- **Dependencies**: 0
- **Dependants**: 0
- **Number of Files**: 7
- **Number of Files with Incidents**: 7
- **Lines of Code**: 997
- **Estimated LOC to modify**: 291+ (at least 29.2% of the project)

#### Dependency Graph

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart TB
    subgraph current["GitHubMetaWPF.csproj"]
        MAIN["<b>📦&nbsp;GitHubMetaWPF.csproj</b><br/><small>net8.0-windows</small>"]
        click MAIN "#githubmetawpfgithubmetawpfcsproj"
    end

```

### API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 271 | High - Require code changes |
| 🟡 Source Incompatible | 10 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 10 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 1247 |  |
| ***Total APIs Analyzed*** | ***1538*** |  |

#### Project Technologies and Features

| Technology | Issues | Percentage | Migration Path |
| :--- | :---: | :---: | :--- |
| WPF (Windows Presentation Foundation) | 195 | 67.0% | WPF APIs for building Windows desktop applications with XAML-based UI that are available in .NET on Windows. WPF provides rich desktop UI capabilities with data binding and styling. Enable Windows Desktop support: Option 1 (Recommended): Target net9.0-windows; Option 2: Add <UseWindowsDesktop>true</UseWindowsDesktop>. |

