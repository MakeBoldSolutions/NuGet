#requires -Version 7.0
[CmdletBinding()]
param([string]$PackageDirectory = 'artifacts/packages', [Parameter(Mandatory)][string]$Tag,
    [ValidateRange(0, 3600)][int]$IndexWaitSeconds = 1200)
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
$commit = & git -c "safe.directory=$($repoRoot.Replace('\','/'))" -C $repoRoot rev-parse HEAD
if ($LASTEXITCODE -ne 0 -or @($manifest.packages | Where-Object { $_.commit -cne $commit }).Count -gt 0) {
    throw 'The verified artifacts must come from the current tagged source commit.'
}
& python -u (Join-Path $PSScriptRoot 'check-publication.py') $feed
if ($LASTEXITCODE -ne 0) { throw 'Existing immutable NuGet.org content differs from this release.' }
foreach ($package in $manifest.packages) {
    # The catalog orders dependencies first. Retries resume a partially completed immutable release.
    & dotnet nuget push (Join-Path $feed $package.file) --source https://api.nuget.org/v3/index.json --api-key $env:NUGET_API_KEY --skip-duplicate --no-symbols
    if ($LASTEXITCODE -ne 0) { throw "Publishing $($package.id) failed; rerun this tag after resolving the error." }
    & dotnet nuget push (Join-Path $feed $package.symbols) --source https://api.nuget.org/v3/index.json --api-key $env:NUGET_API_KEY --skip-duplicate
    if ($LASTEXITCODE -ne 0) { throw "Publishing symbols for $($package.id) failed." }
}
& python -u (Join-Path $PSScriptRoot 'check-publication.py') $feed --require-all --wait-seconds $IndexWaitSeconds
if ($LASTEXITCODE -ne 0) { throw 'Package indexing is incomplete; retain these artifacts and rerun the failed publishing job after indexing completes.' }
Write-Host "All twelve packages are indexed and match the verified release for $version."
