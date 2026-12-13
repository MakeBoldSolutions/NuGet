#requires -Version 7.0
[CmdletBinding()]
param([string]$PackageDirectory = 'artifacts/packages', [Parameter(Mandatory)][string]$Tag)
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$feed = [IO.Path]::GetFullPath($PackageDirectory, $repoRoot)
[xml]$versionFile = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Version.props') -Raw
$version = $versionFile.Project.PropertyGroup.SuiteVersion
if ($Tag -cne "v$version") { throw "Tag $Tag must match the shared version v$version." }
if (-not $env:NUGET_API_KEY) { throw 'NuGet trusted-publishing login must supply NUGET_API_KEY.' }
& python (Join-Path $PSScriptRoot 'verify-packages.py') $feed --verify-manifest
if ($LASTEXITCODE -ne 0) { throw 'Refusing to publish an invalid package set.' }
$manifest = Get-Content -LiteralPath (Join-Path $feed 'release-manifest.json') -Raw | ConvertFrom-Json
foreach ($package in $manifest.packages) {
    # The catalog orders dependencies first. Retries resume a partially completed immutable release.
    & dotnet nuget push (Join-Path $feed $package.file) --source https://api.nuget.org/v3/index.json --api-key $env:NUGET_API_KEY --skip-duplicate --no-symbols
    if ($LASTEXITCODE -ne 0) { throw "Publishing $($package.id) failed; rerun this tag after resolving the error." }
    & dotnet nuget push (Join-Path $feed $package.symbols) --source https://api.nuget.org/v3/index.json --api-key $env:NUGET_API_KEY --skip-duplicate
    if ($LASTEXITCODE -ne 0) { throw "Publishing symbols for $($package.id) failed." }
}
Write-Host "All seven package pushes completed for $version. Confirm NuGet.org indexing before switching consumers."
