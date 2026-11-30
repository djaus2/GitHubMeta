<#
.SYNOPSIS
    Tags the current commit with the GitHubMetaLib version and pushes the tag,
    which triggers the NuGet publish workflow.
.EXAMPLE
    .\Publish-GitHubMetaLib.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
Write-host $PSScriptRoot
$csproj = Join-Path $PSScriptRoot './GitHubMetaLib.csproj'
$version = (Select-Xml -Path $csproj -XPath '//Version').Node.InnerText | Select-Object -First 1
if (-not $version) { throw "No <Version> found in $csproj" }
$tag = "v$($version.Trim())"
Write-Host "GitHubMetaLib version: $version -> tag $tag"

if (git status --porcelain) { throw 'Working tree has uncommitted changes. Commit or stash them first.' }

git fetch origin --tags --quiet
if ($LASTEXITCODE) { throw 'git fetch failed.' }

if (git tag --list $tag) {
    throw "Tag $tag already exists. Bump <Version> in $csproj first."
}

$branch = git rev-parse --abbrev-ref HEAD
$ahead = git rev-list --count "origin/$branch..HEAD" 2>$null
if ($LASTEXITCODE -or [int]$ahead -gt 0) {
    Write-Host "Pushing $branch..."
    git push origin $branch
    if ($LASTEXITCODE) { throw "git push of $branch failed." }
}

git tag $tag
if ($LASTEXITCODE) { throw "git tag $tag failed." }
git push origin $tag
if ($LASTEXITCODE) { throw "git push of $tag failed." }

Write-Host "Pushed $tag. Watch the run at https://github.com/djaus2/GitHubMeta/actions"